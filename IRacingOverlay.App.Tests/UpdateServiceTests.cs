using System.Collections.Concurrent;

namespace IRacingOverlay.App.Tests;

/// <summary>When the updater checks, downloads and offers, against a stand-in for Velopack.</summary>
public sealed class UpdateServiceTests
{
    private static readonly TimeSpan Never = TimeSpan.FromHours(1);
    private static readonly TimeSpan Soon = TimeSpan.FromMilliseconds(10);
    private static readonly UpdateTiming OneCheck = new(TimeSpan.Zero, Never, Soon, [Never]);

    [Fact]
    public async Task NewerRelease_IsDownloadedAndOffered_ButNotInstalled()
    {
        var backend = new FakeBackend { Latest = "2.0.0" };
        using var updates = Start(backend, OneCheck);

        await Until(() => updates.State == UpdateState.Ready);

        Assert.Equal("2.0.0", updates.ReadyVersion);
        Assert.Equal(0, backend.Installs);
        Assert.True(updates.TryInstallOnExit());
        Assert.Equal(1, backend.Installs);
    }

    [Fact]
    public async Task LooseBuild_NeverChecks()
    {
        var backend = new FakeBackend { IsInstalled = false, Latest = "2.0.0" };
        using var updates = Start(backend, OneCheck);

        await Until(() => updates.State == UpdateState.NotInstalled);

        Assert.Equal(0, backend.Checks);
    }

    [Fact]
    public async Task ReleasePublishedWhileRunning_IsFoundByALaterCheck()
    {
        var backend = new FakeBackend();
        using var updates = Start(backend, OneCheck with { RecheckInterval = Soon });
        await Until(() => updates.State == UpdateState.UpToDate);

        backend.Latest = "2.0.0";

        await Until(() => updates.ReadyVersion == "2.0.0");
    }

    [Fact]
    public async Task RequestCheck_DoesNotWaitForTheSchedule()
    {
        var backend = new FakeBackend();
        using var updates = Start(backend, OneCheck with { StartupDelay = Never });
        Assert.Equal(0, backend.Checks);

        updates.RequestCheck();
        await Until(() => updates.State == UpdateState.UpToDate);

        backend.Latest = "2.0.0";
        updates.RequestCheck();
        await Until(() => updates.State == UpdateState.Ready);
        Assert.Equal(2, backend.Checks);
    }

    [Fact]
    public async Task WithIRacingRunning_TheDownloadWaitsForItToClose()
    {
        var live = true;
        var backend = new FakeBackend { Latest = "2.0.0" };
        using var updates = Start(backend, OneCheck, () => Volatile.Read(ref live));
        await Until(() => updates.State == UpdateState.Deferred);
        Assert.Equal(0, backend.Downloads);

        Volatile.Write(ref live, false);

        await Until(() => updates.State == UpdateState.Ready);
        Assert.Equal(1, backend.Downloads);
    }

    [Fact]
    public async Task VersionDownloadedInAnEarlierRun_IsOfferedWithoutDownloadingAgain()
    {
        var backend = new FakeBackend { Latest = "2.0.0", DownloadedVersion = "2.0.0" };
        using var updates = Start(backend, OneCheck, () => true);

        await Until(() => updates.State == UpdateState.Ready);

        Assert.Equal(0, backend.Downloads);
    }

    [Fact]
    public async Task VersionDownloadedInAnEarlierRun_IsOfferedEvenOffline()
    {
        var backend = new FakeBackend { Offline = true, DownloadedVersion = "2.0.0" };
        using var updates = Start(backend, OneCheck);

        await Until(() => updates.ReadyVersion == "2.0.0");
    }

    [Fact]
    public async Task RecheckWithAVersionOnOffer_KeepsItOnOffer()
    {
        var backend = new FakeBackend { Latest = "2.0.0" };
        using var updates = new UpdateService(() => false, () => backend, OneCheck with { RecheckInterval = Soon });
        var states = new ConcurrentQueue<UpdateState>();
        updates.Changed += () => states.Enqueue(updates.State);
        updates.Start();

        await Until(() => backend.Checks >= 4);

        Assert.All(states.SkipWhile(state => state != UpdateState.Ready), state => Assert.Equal(UpdateState.Ready, state));
        Assert.Equal(1, backend.Downloads);
    }

    [Fact]
    public async Task AfterTheLastQuickRetry_ItGoesOnCheckingAtTheUsualInterval()
    {
        var backend = new FakeBackend { Offline = true };
        using var updates = Start(backend, new UpdateTiming(TimeSpan.Zero, Soon, Soon, [Soon]));
        await Until(() => updates.Failures >= 4);

        backend.Offline = false;

        await Until(() => updates.State == UpdateState.UpToDate);
    }

    [Fact]
    public async Task InstallThatCannotStart_SaysSo_AndTheAppStaysOpen()
    {
        var backend = new FakeBackend { Latest = "2.0.0" };
        using var updates = Start(backend, OneCheck);
        await Until(() => updates.State == UpdateState.Ready);

        backend.DownloadedVersion = null; // gone from disk: a cleaner, an antivirus

        Assert.False(updates.TryInstallOnExit());
        Assert.Equal(UpdateState.Failed, updates.State);
        Assert.Null(updates.ReadyVersion);
    }

    private static UpdateService Start(FakeBackend backend, UpdateTiming timing, Func<bool>? sessionLive = null)
    {
        var updates = new UpdateService(sessionLive ?? (() => false), () => backend, timing);
        updates.Start();
        return updates;
    }

    private static async Task Until(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "Timed out");
            await Task.Delay(5);
        }
    }

    private sealed class FakeBackend : IUpdateBackend
    {
        private volatile string? _latest;
        private volatile string? _downloaded;
        private volatile bool _offline;
        private int _checks;

        public bool IsInstalled { get; init; } = true;

        public string? Latest { get => _latest; set => _latest = value; }

        public string? DownloadedVersion { get => _downloaded; set => _downloaded = value; }

        public bool Offline { get => _offline; set => _offline = value; }

        public int Checks => Volatile.Read(ref _checks);

        public int Downloads { get; private set; }

        public int Installs { get; private set; }

        public Task<string?> CheckAsync()
        {
            Interlocked.Increment(ref _checks);
            return Offline ? Task.FromException<string?>(new HttpRequestException("offline")) : Task.FromResult(Latest);
        }

        public Task DownloadAsync(CancellationToken token)
        {
            Downloads++;
            DownloadedVersion = Latest;
            return Task.CompletedTask;
        }

        public bool InstallOnExit()
        {
            if (DownloadedVersion is null)
            {
                return false;
            }

            Installs++;
            return true;
        }
    }
}
