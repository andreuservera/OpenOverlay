using System.Windows;
using System.Windows.Media;
using IRacingOverlay.App.ViewModels;

namespace IRacingOverlay.App.Widgets;

/// <summary>
/// What sits behind a driver-table row's pit state: two boxes side by side, the state's and the
/// time's, in the one orange of everything pits. The state's says which it is without reading: filled
/// for PIT, an outline for OUT, tinted for the lap of a stop already made. The time's looks the same
/// in all three. Only the shapes: the words are the row's own text, on top.
/// </summary>
public sealed class PitPlate : FrameworkElement
{
    // Between the two boxes.
    private const double Gap = 1.5;
    private const double OutlineWidth = 1.2;
    // The flags' own, which sit right beside it.
    private const double Radius = PenaltyFlagTag.ClothRadius;

    private static readonly Brush Orange = Frozen("#F5A524");
    private static readonly Brush Tint = Frozen("#2EF5A524");
    // Behind OUT, so its outline keeps its contrast with the panel faded over a bright track.
    private static readonly Brush Hollow = Frozen("#B3000000");
    private static readonly Pen Outline = FrozenPen(Orange, OutlineWidth);

    public static readonly DependencyProperty PhaseProperty = DependencyProperty.Register(
        nameof(Phase), typeof(PitPhase), typeof(PitPlate),
        new FrameworkPropertyMetadata(PitPhase.None, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty HasTimeProperty = DependencyProperty.Register(
        nameof(HasTime), typeof(bool), typeof(PitPlate),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StateWidthProperty = DependencyProperty.Register(
        nameof(StateWidth), typeof(double), typeof(PitPlate),
        new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsRender));

    public PitPhase Phase
    {
        get => (PitPhase)GetValue(PhaseProperty);
        set => SetValue(PhaseProperty, value);
    }

    /// <summary>Whether the time's box is drawn, in what the state's leaves.</summary>
    public bool HasTime
    {
        get => (bool)GetValue(HasTimeProperty);
        set => SetValue(HasTimeProperty, value);
    }

    /// <summary>The state's box; the whole plate when not set.</summary>
    public double StateWidth
    {
        get => (double)GetValue(StateWidthProperty);
        set => SetValue(StateWidthProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (Phase == PitPhase.None || ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }

        var end = double.IsNaN(StateWidth) ? ActualWidth : Math.Min(StateWidth, ActualWidth);
        var state = new Rect(0, 0, end, ActualHeight);
        switch (Phase)
        {
            case PitPhase.InLane:
                dc.DrawRoundedRectangle(Orange, null, state, Radius, Radius);
                break;
            case PitPhase.OutLap:
                state.Inflate(-OutlineWidth / 2, -OutlineWidth / 2);
                dc.DrawRoundedRectangle(Hollow, Outline, state, Radius, Radius);
                break;
            default:
                dc.DrawRoundedRectangle(Tint, null, state, Radius, Radius);
                break;
        }

        if (HasTime && ActualWidth > end + Gap)
        {
            dc.DrawRoundedRectangle(Tint, null, new Rect(end + Gap, 0, ActualWidth - end - Gap, ActualHeight), Radius, Radius);
        }
    }

    private static Brush Frozen(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    private static Pen FrozenPen(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness);
        pen.Freeze();
        return pen;
    }
}
