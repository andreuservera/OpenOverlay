using System.Windows.Input;
using IRacingOverlay.App.Diagnostics;

namespace IRacingOverlay.App.ControlPanel;

/// <summary>
/// The update button in the Help page's header, with how the last check ended beside it. It checks
/// for a newer version and, once one is downloaded, offers it. The work is <see cref="UpdateService"/>'s
/// and the asking is MainWindow's; this only says where it stands.
/// </summary>
public sealed partial class ControlPanelViewModel
{
    private UpdateState _updateState;
    private string? _readyVersion;
    private RelayCommand? _update;

    /// <summary>The button was pressed: offer the downloaded version, or look for one.</summary>
    public event Action? UpdateRequested;

    public ICommand UpdateCommand => _update ??= new RelayCommand(() =>
    {
        AppLog.Activity("Updates", IsUpdateReady ? "Update button clicked" : "Check for updates clicked");
        UpdateRequested?.Invoke();
    });

    public UpdateState CurrentUpdateState => _updateState;

    public bool IsUpdateReady => _readyVersion is not null;

    /// <summary>False while a check or a download is under way, or waiting for iRacing to close.</summary>
    public bool CanUpdate => _updateState is not (UpdateState.Checking or UpdateState.Downloading or UpdateState.Deferred);

    public string UpdateButtonText => _updateState switch
    {
        UpdateState.Ready => Loc.F("update.updateTo", _readyVersion),
        UpdateState.Checking => Loc.T("update.checkingShort"),
        UpdateState.Downloading => Loc.T("update.downloadingShort"),
        _ => Loc.T("update.check"),
    };

    /// <summary>The outcome beside the button; empty while the button itself says what is going on.</summary>
    public string UpdateResult => _updateState switch
    {
        UpdateState.NotStarted or UpdateState.Checking or UpdateState.Downloading => "",
        UpdateState.Ready => Loc.T("update.newVersion"),
        _ => _updateStatus,
    };

    /// <summary>The updater's latest state, pushed by MainWindow.</summary>
    public void SetUpdateState(UpdateState state, string? readyVersion, string status)
    {
        if (_updateState == state && _readyVersion == readyVersion && _updateStatus == status)
        {
            return;
        }

        _updateState = state;
        _readyVersion = readyVersion;
        UpdateStatus = status;
        OnPropertyChanged(nameof(CurrentUpdateState));
        OnPropertyChanged(nameof(IsUpdateReady));
        OnPropertyChanged(nameof(CanUpdate));
        OnPropertyChanged(nameof(UpdateButtonText));
        OnPropertyChanged(nameof(UpdateResult));
    }
}
