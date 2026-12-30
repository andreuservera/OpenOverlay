using System.Globalization;
using IRacingOverlay.App.Diagnostics;

namespace IRacingOverlay.App;

public enum UpdateState
{
    NotStarted,
    NotInstalled,
    Checking,
    UpToDate,
    Deferred,
    Downloading,
    Ready,
    Failed,
}

/// <summary>How long <see cref="UpdateService"/> waits for what.</summary>
internal sealed record UpdateTiming(TimeSpan StartupDelay, TimeSpan RecheckInterval, TimeSpan DeferPoll, IReadOnlyList<TimeSpan> RetryDelays)
{
    public static UpdateTiming Default { get; } = new(
        StartupDelay: TimeSpan.FromSeconds(20),
        RecheckInterval: TimeSpan.FromHours(4),
        DeferPoll: TimeSpan.FromSeconds(10),
        RetryDelays: [TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(30), TimeSpan.FromHours(2)]);
}

/// <summary>
/// Checks GitHub Releases in the background, at start and every few hours, and downloads a newer
/// version. It never installs one by itself: the control panel asks first, and
/// <see cref="TryInstallOnExit"/> runs on the user's say-so. Waits until iRacing is closed before
/// downloading: a large download competing with the sim's netcode is the last thing a driver needs.
/// Failures retry with growing delays and are logged; the app works the same whether or not
/// updating does.
/// </summary>
internal sealed class UpdateService : IDisposable
{
    private static readonly TimeSpan CheckTimeout = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(15);

    private readonly Func<bool> _sessionLive;
    private readonly Func<IUpdateBackend> _createBackend;
    private readonly UpdateTiming _timing;
    private readonly CancellationTokenSource _cts = new();
    private readonly SemaphoreSlim _checkRequested = new(0);
    private Task? _task;
    private volatile IUpdateBackend? _backend;
    private volatile Status _status = new(UpdateState.NotStarted, null, "update.notChecked", []);
    private volatile string? _lastErrorRef;
    private int _failures;

    /// <param name="sessionLive">True while iRacing is in a session. Called from a background thread.</param>
    public UpdateService(Func<bool> sessionLive, Func<IUpdateBackend>? createBackend = null, UpdateTiming? timing = null)
    {
        _sessionLive = sessionLive;
        _createBackend = createBackend ?? (() => new VelopackBackend());
        _timing = timing ?? UpdateTiming.Default;
    }

    /// <summary>The state changed. Raised on a background thread.</summary>
    public event Action? Changed;

    public UpdateState State => _status.State;

    /// <summary>The downloaded version waiting for the user, in <see cref="UpdateState.Ready"/> only.</summary>
    public string? ReadyVersion => _status.ReadyVersion;

    /// <summary>What the updater is doing, in English: health and diagnostics read this.</summary>
    public string Detail => _status.Text((key, args) => string.Format(CultureInfo.InvariantCulture, Loc.English(key), args));

    /// <summary><see cref="Detail"/> in the current language, for the control panel.</summary>
    public string DisplayDetail => _status.Text(Loc.F);

    public int Failures => Volatile.Read(ref _failures);

    public string? LastErrorRef => _lastErrorRef;

    public void Start() => _task ??= Task.Run(() => RunAsync(_cts.Token));

    /// <summary>Checks now instead of at the next scheduled time. Does nothing while a check or a
    /// download is already under way. Called from the UI thread.</summary>
    public void RequestCheck()
    {
        if (State is not (UpdateState.Checking or UpdateState.Deferred or UpdateState.Downloading) && _checkRequested.CurrentCount == 0)
        {
            _checkRequested.Release();
        }
    }

    /// <summary>Has the downloaded version installed and the app reopened once this process exits;
    /// the caller then exits. False when that could not be arranged, and the app should stay open.</summary>
    public bool TryInstallOnExit()
    {
        try
        {
            if (_backend?.InstallOnExit() == true)
            {
                AppLog.Info("Updates", "Installing the update once the app has closed");
                return true;
            }

            _lastErrorRef = AppLog.Warn("Updates", "No downloaded update to install")?.Ref ?? _lastErrorRef;
        }
        catch (Exception e)
        {
            _lastErrorRef = AppLog.Error("Updates", "The update could not be started", e)?.Ref ?? _lastErrorRef;
        }

        Interlocked.Increment(ref _failures);
        Set(UpdateState.Failed, "update.installFailed");
        return false;
    }

    public void Dispose()
    {
        _cts.Cancel();
        try
        {
            _task?.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException)
        {
            // RunAsync handles its own failures; nothing may escape shutdown.
        }
    }

    private async Task RunAsync(CancellationToken token)
    {
        try
        {
            await _checkRequested.WaitAsync(_timing.StartupDelay, token);
            var backend = _createBackend();
            _backend = backend;
            if (!backend.IsInstalled)
            {
                Set(UpdateState.NotInstalled, "update.devBuild");
                return;
            }

            var failedInARow = 0;
            while (true)
            {
                var wait = _timing.RecheckInterval;
                try
                {
                    await CheckAndDownloadAsync(backend, token);
                    failedInARow = 0;
                }
                catch (Exception e) when (!token.IsCancellationRequested)
                {
                    Interlocked.Increment(ref _failures);
                    _lastErrorRef = AppLog.Warn("Updates", "Update check failed; will retry", e)?.Ref ?? _lastErrorRef;
                    var retriesSoon = failedInARow < _timing.RetryDelays.Count;
                    if (retriesSoon)
                    {
                        wait = _timing.RetryDelays[failedInARow++];
                    }

                    // What failed, in the exception's words, is in the log entry the ref points to; the
                    // status line says only what it means and what happens next.
                    if (backend.DownloadedVersion is { } downloaded)
                    {
                        SetReady(downloaded);
                    }
                    else if (retriesSoon)
                    {
                        Set(UpdateState.Failed, "update.failedRetry", wait.TotalMinutes);
                    }
                    else
                    {
                        Set(UpdateState.Failed, "update.failedLater");
                    }
                }

                if (await _checkRequested.WaitAsync(wait, token))
                {
                    failedInARow = 0;
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Shutting down.
        }
        catch (Exception e)
        {
            Interlocked.Increment(ref _failures);
            _lastErrorRef = AppLog.Error("Updates", "Update service stopped", e)?.Ref ?? _lastErrorRef;
            Set(UpdateState.Failed, "update.stopped");
        }
    }

    private async Task CheckAndDownloadAsync(IUpdateBackend backend, CancellationToken token)
    {
        // A version already waiting for the user stays on offer while a newer one is looked for.
        if (State != UpdateState.Ready)
        {
            Set(UpdateState.Checking, "update.checking");
        }

        var version = await backend.CheckAsync().WaitAsync(CheckTimeout, token);
        if (version is null)
        {
            Set(UpdateState.UpToDate, "update.upToDate", AppInfo.Version);
            AppLog.Info("Updates", "Up to date");
            return;
        }

        // Downloaded earlier: in a previous run, or before the last check.
        if (version == backend.DownloadedVersion)
        {
            SetReady(version);
            return;
        }

        if (_sessionLive())
        {
            AppLog.Info("Updates", "Update download deferred until iRacing is closed", Version(version));
            Set(UpdateState.Deferred, "update.deferred", version);
            do
            {
                await Task.Delay(_timing.DeferPoll, token);
            }
            while (_sessionLive());
        }

        Set(UpdateState.Downloading, "update.downloading", version);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(DownloadTimeout);
        await backend.DownloadAsync(timeout.Token);
        AppLog.Info("Updates", "Update downloaded; waiting for the user to install it", Version(version));
        SetReady(version);
    }

    private void SetReady(string version) => Set(new Status(UpdateState.Ready, version, "update.ready", [version]));

    private void Set(UpdateState state, string detailKey, params object?[] args) => Set(new Status(state, null, detailKey, args));

    private void Set(Status status)
    {
        _status = status;
        Changed?.Invoke();
    }

    /// <summary>One snapshot of the updater: replaced whole, so no reader sees half a change.</summary>
    private sealed record Status(UpdateState State, string? ReadyVersion, string Key, object?[] Args)
    {
        public string Text(Func<string, object?[], string> format) => format(Key, Args);
    }

    private static Dictionary<string, string> Version(string version) => new() { ["version"] = version };
}
