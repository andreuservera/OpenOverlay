using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using IRacingOverlay.App.Overlay;
using IRacingOverlay.App.ViewModels;

namespace IRacingOverlay.App.Widgets;

public partial class DeltaPanel : UserControl
{
    public static readonly DependencyProperty OptionsProperty = DependencyProperty.Register(
        nameof(Options), typeof(DeltaOptions), typeof(DeltaPanel),
        new PropertyMetadata(new DeltaOptions(), (d, e) => ((DeltaPanel)d).OnOptionsChanged(e)));

    // At full strength; the wash's opacity is what follows the bar.
    private static readonly Brush AheadWash = Wash(StatePalette.PositiveColor);
    private static readonly Brush BehindWash = Wash(StatePalette.NegativeColor);

    private DeltaState _state = DeltaState.Empty;

    public DeltaPanel()
    {
        InitializeComponent();
    }

    public DeltaOptions Options
    {
        get => (DeltaOptions)GetValue(OptionsProperty);
        set => SetValue(OptionsProperty, value);
    }

    public void UpdateState(DeltaState state)
    {
        _state = state;
        LabelText.Text = state.ReferenceLabel;
        DeltaText.Text = state.Display;
        DeltaText.Foreground = state.Standing switch
        {
            < 0 => StatePalette.Positive,
            > 0 => StatePalette.Negative,
            _ => StatePalette.TextPrimary, // dead even, or no data at all
        };
        ShowAmount();
    }

    // How much of the limit the delta is, on the bar and in the strength of the background's colour.
    private void ShowAmount()
    {
        var fill = _state.BarFill(Options.BarLimitSeconds);
        Bar.Fill = fill;
        StateWash.Background = fill > 0 ? AheadWash : BehindWash;
        StateWash.Opacity = Math.Abs(fill);
    }

    // Rising from the foot, so the caption at the top stays on the dark background.
    private static Brush Wash(Color color)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 0.35),
                new GradientStop(Color.FromArgb(0x33, color.R, color.G, color.B), 1),
            },
        };
        brush.Freeze();
        return brush;
    }

    private void OnOptionsChanged(DependencyPropertyChangedEventArgs e)
    {
        // Weak, so a thrown-away preview panel isn't kept alive by the long-lived shared options.
        if (e.OldValue is DeltaOptions old)
        {
            PropertyChangedEventManager.RemoveHandler(old, OnOptionChanged, string.Empty);
        }

        if (e.NewValue is DeltaOptions current)
        {
            PropertyChangedEventManager.AddHandler(current, OnOptionChanged, string.Empty);
        }

        ShowAmount();
    }

    private void OnOptionChanged(object? sender, PropertyChangedEventArgs e) => ShowAmount();
}
