using System.Windows;
using System.Windows.Input;
using IRacingOverlay.App.About;
using IRacingOverlay.App.Diagnostics;

namespace IRacingOverlay.App.ControlPanel;

/// <summary>Asks whether to install a downloaded update now. Only reports the answer; the owner
/// does the installing.</summary>
public partial class UpdatePromptWindow : Window
{
    private readonly string _version;

    public UpdatePromptWindow(string version, string installedVersion)
    {
        InitializeComponent();
        _version = version;
        Heading.Text = Loc.F("updated.title", version);
        Installed.Text = Loc.F("updatePrompt.installed", installedVersion);
    }

    public event Action? InstallRequested;

    private void OnInstall(object sender, RoutedEventArgs e)
    {
        AppLog.Activity("Updates", "Update prompt: update and restart");
        Close();
        InstallRequested?.Invoke();
    }

    private void OnLater(object sender, RoutedEventArgs e)
    {
        AppLog.Activity("Updates", "Update prompt: later");
        Close();
    }

    private void OnWhatsNew(object sender, RoutedEventArgs e) =>
        ProjectLinks.Open(ReleaseVersion.ParseOrNull(_version) is { } version ? ProjectLinks.Release(version) : ProjectLinks.Releases);

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }
}
