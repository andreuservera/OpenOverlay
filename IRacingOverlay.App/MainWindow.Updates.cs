using System.Windows;
using IRacingOverlay.App.ControlPanel;
using IRacingOverlay.App.Diagnostics;

namespace IRacingOverlay.App;

/// <summary>Asking to install a downloaded update, and restarting into it.</summary>
public partial class MainWindow
{
    private UpdatePromptWindow? _updatePrompt;
    private bool _updatePromptAsked; // opened from the button, not by itself
    private string? _offeredVersion;

    /// <summary>Shows where the updater stands and offers a version that is ready. Once a second and
    /// whenever the updater moves on, since the offer also waits on iRacing and on open dialogs.</summary>
    private void RefreshUpdates()
    {
        _vm.SetUpdateState(_updates.State, _updates.ReadyVersion, _updates.DisplayDetail);

        if (_connection.IsConnected)
        {
            // iRacing came up with the question unanswered: it goes, and comes back afterwards.
            if (_updatePrompt is not null && !_updatePromptAsked)
            {
                _updatePrompt.Close();
                _offeredVersion = null;
            }

            return;
        }

        if (_updates.ReadyVersion is { } version && version != _offeredVersion
            && !_exiting && !_vm.IsSetupOpen && !_vm.IsLayoutEditorOpen)
        {
            ShowUpdatePrompt(version, asked: false);
        }
    }

    private void OnUpdateRequested()
    {
        if (_updates.ReadyVersion is { } version)
        {
            ShowUpdatePrompt(version, asked: true);
        }
        else
        {
            _updates.RequestCheck();
        }
    }

    /// <summary>Over the control panel, or on its own in the middle of the screen while the panel is
    /// in the tray. Unasked, it never takes the focus from another app.</summary>
    private void ShowUpdatePrompt(string version, bool asked)
    {
        _updatePrompt?.Close();
        _offeredVersion = version;
        _updatePromptAsked = asked;

        var prompt = new UpdatePromptWindow(version, BuildInfo.Version) { ShowActivated = asked || IsActive };
        if (IsVisible && WindowState != WindowState.Minimized)
        {
            prompt.Owner = this;
        }
        else
        {
            prompt.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            prompt.ShowInTaskbar = true;
        }

        prompt.InstallRequested += InstallUpdate;
        prompt.Closed += (_, _) =>
        {
            if (ReferenceEquals(_updatePrompt, prompt))
            {
                _updatePrompt = null;
            }
        };
        _updatePrompt = prompt;
        prompt.Show();
        AppLog.Info("Updates", "Update offered", new Dictionary<string, string> { ["version"] = version });
    }

    /// <summary>Closes the app the usual way; the updater then replaces it and opens it again.</summary>
    private void InstallUpdate()
    {
        // The layout editor may hold unsaved changes. Asked before the updater starts waiting for
        // the exit, or backing out here would leave it waiting.
        if (!_vm.CloseLayoutEditor())
        {
            return;
        }

        if (_updates.TryInstallOnExit())
        {
            ExitApplication();
        }
        else
        {
            // Help says what went wrong, next to its update button.
            RestoreFromTray();
            _vm.ShowWhatsNew();
        }
    }
}
