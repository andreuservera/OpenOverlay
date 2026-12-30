using System.Windows;
using System.Windows.Media;
using IRacingOverlay.App.Overlay;
using IRacingOverlay.App.ViewModels;

namespace IRacingOverlay.App.Widgets;

/// <summary>
/// The radar drawn straight into a DrawingContext: the player's car in the middle pointing up, other
/// cars ahead above and behind below at their real gap, cars alongside to the side iRacing names.
/// How far along they are is exact; how far to the side iRacing doesn't say. Faint rings every ten
/// metres give the distance.
/// </summary>
public sealed class RadarView : FrameworkElement
{
    // The cars a little wider than life, so they read at a glance.
    private const double CarWidening = 1.2;

    // How far to the side a car alongside is drawn, and a second one level with the first. The first
    // keeps its place when a second comes, so nothing jumps sideways.
    private const double LaneOffset = 26;
    private const double OuterLaneOffset = 43;

    private const double RingMeters = 10;

    // A car fades in over the last metres of the range instead of popping up at its edge.
    private const double FadeInMeters = 4;

    // Joins the body to its rear wing: at this size the gap between them reads as an underline.
    private static readonly Rect Tail = new(-0.2, 0.3, 0.4, 0.14);

    private static readonly Brush PlayerFill = StatePalette.TextPrimary;
    private static readonly Brush Wheels = StatePalette.TextMuted;
    private static readonly Pen Ring = FrozenPen(Color.FromArgb(0x2E, 0xB4, 0xBC, 0xC8), 1);

    private readonly Dictionary<string, Brush> _fills = new();
    private RadarState _state = RadarState.Empty;

    public RadarView()
    {
        ClipToBounds = true;
    }

    public void Update(RadarState state)
    {
        _state = state;
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize) => new(110, 180);

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 0 || h <= 0)
        {
            return;
        }

        var cx = Math.Round(w / 2);
        var cy = Math.Round(h / 2);
        var perMetre = h / (2 * RadarBuilder.RangeMeters);
        var carLength = RadarBuilder.CarLengthMeters * perMetre;

        for (var metres = RingMeters; metres <= RadarBuilder.RangeMeters; metres += RingMeters)
        {
            var radius = (metres * perMetre) - 0.5;
            dc.DrawEllipse(null, Ring, new Point(cx, cy), radius, radius);
        }

        Car(dc, new Point(cx, cy), carLength, PlayerFill);
        for (var i = 0; i < _state.Cars.Count; i++)
        {
            var car = _state.Cars[i];
            var at = new Point(cx + Offset(i), cy - (car.GapMeters * perMetre));
            // Cars further off fade, so the eye goes to the near ones.
            var distance = Math.Abs(car.GapMeters);
            var near = 1 - Math.Clamp(distance / RadarBuilder.RangeMeters, 0, 1);
            var arriving = Math.Clamp((RadarBuilder.RangeMeters - distance) / FadeInMeters, 0, 1);
            dc.PushOpacity(car.Alongside ? 1 : (0.45 + (0.55 * near)) * arriving);
            Car(dc, at, carLength, Fill(car.ClassColor));
            dc.Pop();
        }
    }

    /// <summary>How far to the side of the player a car goes. Two on one side come nearest first: if
    /// they overlap lengthways they are three wide, so the second goes outside the first.</summary>
    private double Offset(int index)
    {
        var car = _state.Cars[index];
        if (car.Lane == RadarLane.Centre)
        {
            return 0;
        }

        var outside = _state.Cars.Take(index).Any(other =>
            other.Lane == car.Lane && Math.Abs(other.GapMeters - car.GapMeters) < RadarBuilder.CarLengthMeters);
        var offset = outside ? OuterLaneOffset : LaneOffset;
        return car.Lane == RadarLane.Left ? -offset : offset;
    }

    private static void Car(DrawingContext dc, Point centre, double length, Brush fill)
    {
        dc.PushTransform(new MatrixTransform(length * CarWidening, 0, 0, length, centre.X, centre.Y));
        dc.DrawGeometry(Wheels, null, TopDownCar.Wheels);
        dc.DrawGeometry(fill, null, TopDownCar.Body);
        dc.DrawRectangle(fill, null, Tail);
        dc.Pop();
    }

    private Brush Fill(string color)
    {
        if (!_fills.TryGetValue(color, out var brush))
        {
            brush = ColorConverter.ConvertFromString(color) is Color c ? Frozen(c) : StatePalette.TextSecondary;
            _fills[color] = brush;
        }

        return brush;
    }

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Pen FrozenPen(Color color, double thickness)
    {
        var pen = new Pen(Frozen(color), thickness);
        pen.Freeze();
        return pen;
    }
}
