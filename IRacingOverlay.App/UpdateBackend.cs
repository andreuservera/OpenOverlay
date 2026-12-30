using Velopack;
using Velopack.Sources;

namespace IRacingOverlay.App;

/// <summary>What <see cref="UpdateService"/> needs from the installer, so its schedule can be tested
/// without one.</summary>
internal interface IUpdateBackend
{
    /// <summary>False for a loose build, which has nothing to update.</summary>
    bool IsInstalled { get; }

    /// <summary>A newer version already on disk, ready to install.</summary>
    string? DownloadedVersion { get; }

    /// <summary>The newest release's version, or null when this copy is up to date.</summary>
    Task<string?> CheckAsync();

    /// <summary>Downloads the version the last check found.</summary>
    Task DownloadAsync(CancellationToken token);

    /// <summary>Has the downloaded version installed, and the app opened again, once this process
    /// exits. False when there is nothing on disk to install.</summary>
    bool InstallOnExit();
}

/// <summary>Updates from GitHub Releases, through Velopack.</summary>
internal sealed class VelopackBackend : IUpdateBackend
{
    private readonly UpdateManager _manager = new(new GithubSource(App.GitHubRepoUrl, accessToken: null, prerelease: false));
    private UpdateInfo? _found;

    public bool IsInstalled => _manager.IsInstalled;

    public string? DownloadedVersion => _manager.UpdatePendingRestart?.Version.ToString();

    public async Task<string?> CheckAsync()
    {
        _found = await _manager.CheckForUpdatesAsync();
        return _found?.TargetFullRelease.Version.ToString();
    }

    public Task DownloadAsync(CancellationToken token) =>
        _found is { } found ? _manager.DownloadUpdatesAsync(found, null, token) : Task.CompletedTask;

    public bool InstallOnExit()
    {
        if (_manager.UpdatePendingRestart is not { } downloaded)
        {
            return false;
        }

        // Not ApplyUpdatesAndRestart: that one ends the process on the spot, and this app has widgets,
        // hotkeys and a tray icon to put away first. The updater waits up to 60 s for the exit.
        _manager.WaitExitThenApplyUpdates(downloaded, silent: false, restart: true);
        return true;
    }
}
