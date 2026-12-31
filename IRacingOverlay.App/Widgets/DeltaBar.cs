using System.Windows;
using System.Windows.Media;
using IRacingOverlay.App.Overlay;
using IRacingOverlay.App.Widgets.Cockpit;

namespace IRacingOverlay.App.Widgets;

/// <summary>
/// The Delta's bar: a mark in the centre for dead even, and two slanted stretches to each side of it.
/// It fills in green to the right while ahead of the reference lap, and in red to the left while
/// behind. How much time fills a side is the widget's own setting
/// (<see cref="ViewModels.DeltaOptions.BarLimitSeconds"/>).
/// </summary>
public sealed class DeltaBar : FrameworkElement
{
    private const int StretchesPerSide = 2;
    private const double StretchGap = 2;
    private const double MarkWidth = 2;
    // Between the mark and the first stretch of each side.
    private const double MarkGap = 2;
    // As the cockpit's lamps: a third of the height.
    private const double LeanRatio = 1.0 / 3;

    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(double), typeof(DeltaBar),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>From -1, the left side full (behind), to 1, the right side full (ahead).</summary>
    public double Fill
    {
        get => (double)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var lean = ActualHeight * LeanRatio;
        var width = ActualWidth - lean;
        var side = (width - MarkWidth) / 2 - MarkGap;
        if (side <= 0 || ActualHeight <= 0)
        {
            return;
        }

        var fill = Math.Clamp(Fill, -1, 1);
        var reach = Math.Abs(fill) * side;
        var stretch = (side - ((StretchesPerSide - 1) * StretchGap)) / StretchesPerSide;
        for (var i = 0; i < StretchesPerSide; i++)
        {
            // Measured outwards from the mark, the same on both sides.
            var start = i * (stretch + StretchGap);
            var end = start + stretch;
            Right(StatePalette.TrackEmpty, start, end);
            Left(StatePalette.TrackEmpty, start, end);
            if (fill > 0)
            {
                Right(StatePalette.Positive, start, Math.Min(end, reach));
            }
            else if (fill < 0)
            {
                Left(StatePalette.Negative, start, Math.Min(end, reach));
            }
        }

        Band(side + MarkGap, side + MarkGap + MarkWidth, StatePalette.TextSecondary);

        void Right(Brush brush, double from, double to) => Band(width - side + from, width - side + to, brush);
        void Left(Brush brush, double from, double to) => Band(side - to, side - from, brush);

        // A full-height band between two points of the bar, measured along its foot.
        void Band(double from, double to, Brush brush)
        {
            if (to > from)
            {
                dc.DrawGeometry(brush, null, CockpitDashboard.Slanted(new Rect(from, 0, to - from + lean, ActualHeight), lean));
            }
        }
    }
}
