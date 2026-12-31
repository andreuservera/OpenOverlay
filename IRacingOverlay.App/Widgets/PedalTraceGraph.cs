using System.Windows;
using System.Windows.Media;
using IRacingOverlay.App.ViewModels;

namespace IRacingOverlay.App.Widgets;

/// <summary>
/// The throttle/brake trace, drawn straight into the visual: one geometry per line and no child
/// shapes, so a new frame costs a single re-render instead of a layout pass over polylines. The
/// brake line changes colour only where ABS was intervening. A released pedal draws no line: at zero
/// there is only the guide, so the brake doesn't underline every straight in red.
/// </summary>
public sealed class PedalTraceGraph : FrameworkElement
{
    private const double Thickness = 2;
    // The least-used pedal is the thinnest line, and ABS the one that stands out.
    private const double ClutchThickness = 1.5;
    private const double AbsThickness = 2.5;
    // Keeps the lines whole at 0 and 100 %, where half of them would fall outside the plot.
    private const double Inset = 4;
    private const int GuideSteps = 4;

    public static readonly DependencyProperty ThrottleBrushProperty = Register(nameof(ThrottleBrush), Brushes.LimeGreen);
    public static readonly DependencyProperty BrakeBrushProperty = Register(nameof(BrakeBrush), Brushes.Red);
    public static readonly DependencyProperty AbsBrushProperty = Register(nameof(AbsBrush), Brushes.Gold);
    public static readonly DependencyProperty ClutchBrushProperty = Register(nameof(ClutchBrush), Brushes.DeepSkyBlue);
    public static readonly DependencyProperty GuideBrushProperty = Register(nameof(GuideBrush), Brushes.DimGray);

    private PedalTraceState _state = PedalTraceState.Empty;

    public Brush ThrottleBrush { get => (Brush)GetValue(ThrottleBrushProperty); set => SetValue(ThrottleBrushProperty, value); }

    public Brush BrakeBrush { get => (Brush)GetValue(BrakeBrushProperty); set => SetValue(BrakeBrushProperty, value); }

    public Brush AbsBrush { get => (Brush)GetValue(AbsBrushProperty); set => SetValue(AbsBrushProperty, value); }

    public Brush ClutchBrush { get => (Brush)GetValue(ClutchBrushProperty); set => SetValue(ClutchBrushProperty, value); }

    /// <summary>The hairlines at every quarter of the travel, 0 and 100 % included.</summary>
    public Brush GuideBrush { get => (Brush)GetValue(GuideBrushProperty); set => SetValue(GuideBrushProperty, value); }

    public void SetTrace(PedalTraceState state)
    {
        if (ReferenceEquals(state, _state))
        {
            return;
        }

        _state = state;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        var state = _state;
        if (width <= 0 || height <= 2 * Inset)
        {
            return;
        }

        for (var i = 0; i <= GuideSteps; i++)
        {
            dc.DrawRectangle(GuideBrush, null, new Rect(0, Math.Round(Level((double)i / GuideSteps, height)) - 0.5, width, 1));
        }

        if (state.Positions.Count < 2)
        {
            return;
        }

        dc.PushClip(new RectangleGeometry(new Rect(0, 0, width, height)));
        var last = state.Positions.Count - 1;
        // Clutch goes underneath: it's the least-used pedal, and throttle/brake must stay on top.
        if (state.ClutchHistory.Any(v => v > 0))
        {
            dc.DrawGeometry(null, Pen(ClutchBrush, ClutchThickness), Line(state.ClutchHistory, state.Positions, 0, last, width, height));
        }

        dc.DrawGeometry(null, Pen(ThrottleBrush, Thickness), Line(state.ThrottleHistory, state.Positions, 0, last, width, height));

        // One run per stretch of constant ABS state; each run starts on the previous run's last
        // sample so the line stays joined, and the join takes the new colour.
        var brake = state.BrakeHistory;
        var abs = state.AbsHistory;
        var runStart = 0;
        while (runStart < brake.Count)
        {
            var active = runStart < abs.Count && abs[runStart];
            var runEnd = runStart;
            while (runEnd + 1 < brake.Count && (runEnd + 1 < abs.Count && abs[runEnd + 1]) == active)
            {
                runEnd++;
            }

            var from = runStart > 0 ? runStart - 1 : runStart;
            if (runEnd > from)
            {
                dc.DrawGeometry(null, active ? Pen(AbsBrush, AbsThickness) : Pen(BrakeBrush, Thickness), Line(brake, state.Positions, from, runEnd, width, height));
            }

            runStart = runEnd + 1;
        }

        dc.Pop();
    }

    private static Geometry Line(IReadOnlyList<double> values, IReadOnlyList<double> positions, int from, int to, double width, double height)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(Point(values, positions, from, width, height), false, false);
            for (var i = from + 1; i <= to; i++)
            {
                context.LineTo(Point(values, positions, i, width, height), isStroked: values[i] > 0 || values[i - 1] > 0, isSmoothJoin: false);
            }
        }

        geometry.Freeze();
        return geometry;
    }

    private static Point Point(IReadOnlyList<double> values, IReadOnlyList<double> positions, int i, double width, double height) =>
        new(width * positions[i], Level(values[i], height));

    private static double Level(double value, double height) =>
        Inset + ((height - (2 * Inset)) * (1 - Math.Clamp(value, 0, 1)));

    private static Pen Pen(Brush brush, double thickness) => new(brush, thickness) { LineJoin = PenLineJoin.Round };

    private static DependencyProperty Register(string name, Brush defaultValue) =>
        DependencyProperty.Register(name, typeof(Brush), typeof(PedalTraceGraph),
            new FrameworkPropertyMetadata(defaultValue, FrameworkPropertyMetadataOptions.AffectsRender));
}
