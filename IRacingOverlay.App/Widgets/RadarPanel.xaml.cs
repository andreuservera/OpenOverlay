using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using IRacingOverlay.App.ViewModels;

namespace IRacingOverlay.App.Widgets;

/// <summary>
/// The radar in its frame. With <see cref="RadarOptions.HideWhenClear"/> on it fades out once no car
/// is within range and back in when one is. It only turns transparent and keeps its size, so the
/// window never moves or resizes.
/// </summary>
public partial class RadarPanel : UserControl
{
    private static readonly TimeSpan FadeIn = TimeSpan.FromMilliseconds(120);
    private static readonly TimeSpan FadeOut = TimeSpan.FromMilliseconds(300);

    // Stays up this long after the last car leaves, so one right at the edge of the range doesn't
    // make it blink.
    private static readonly TimeSpan Hold = TimeSpan.FromSeconds(2);

    private RadarOptions _options = new();
    private bool _hasCars;
    private bool _keepVisible;
    private bool _shown = true;

    public RadarPanel()
    {
        InitializeComponent();
    }

    /// <summary>Set once, before the panel is on screen.</summary>
    public RadarOptions Options
    {
        get => _options;
        set
        {
            // Weak, so a thrown-away panel isn't kept alive by the long-lived shared options.
            PropertyChangedEventManager.RemoveHandler(_options, OnOptionChanged, string.Empty);
            _options = value;
            PropertyChangedEventManager.AddHandler(_options, OnOptionChanged, string.Empty);
            Refresh(TimeSpan.Zero);
        }
    }

    /// <summary>On while the widget is being placed, so there is something to grab.</summary>
    public bool KeepVisible
    {
        get => _keepVisible;
        set
        {
            _keepVisible = value;
            Refresh(TimeSpan.Zero);
        }
    }

    public void UpdateState(RadarState state)
    {
        View.Update(state);
        _hasCars = state.Cars.Count > 0;
        Refresh(Hold);
    }

    private void OnOptionChanged(object? sender, PropertyChangedEventArgs e) => Refresh(TimeSpan.Zero);

    /// <summary>Starts a fade if the radar should be shown and isn't, or the other way round.</summary>
    /// <param name="hold">How long to wait before fading out.</param>
    private void Refresh(TimeSpan hold)
    {
        var show = _keepVisible || _hasCars || !_options.HideWhenClear;
        if (show == _shown)
        {
            return;
        }

        _shown = show;
        var fade = new DoubleAnimationUsingKeyFrames();
        // First to full, from wherever an interrupted fade left it, then out after the hold.
        if (show || hold > TimeSpan.Zero)
        {
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, FadeIn));
        }

        if (!show)
        {
            if (hold > TimeSpan.Zero)
            {
                fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, hold));
            }

            fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, hold + FadeOut));
        }

        Timeline.SetDesiredFrameRate(fade, 30);
        Frame.BeginAnimation(OpacityProperty, fade);
    }
}
