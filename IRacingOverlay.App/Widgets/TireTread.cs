using System.Globalization;
using System.Windows;
using System.Windows.Media;
using IRacingOverlay.App.Overlay;
using IRacingOverlay.App.ViewModels;

namespace IRacingOverlay.App.Widgets;

/// <summary>
/// One corner of the Tires widget: the tread seen flat, cut in its three zones (left, centre, right)
/// by slanted grooves that lean the other way on the right-hand side, so the four of them point the
/// way the car goes. Each zone fills from the bottom with the tread it has left, in the wear's
/// colour, under a bright line at the level. The figures are the widget, so they get the room: the
/// tread left, in percent, over the fill, and the temperature under the zone.
/// A healthy zone's figure is white; it takes the colour once the tread is getting thin.
/// </summary>
public sealed class TireTread : FrameworkElement
{
    private const double ZoneWidth = 30;
    private const double Groove = 2;
    private const double TreadWidth = (3 * ZoneWidth) + (2 * Groove);
    private const double TreadHeight = 48;
    private const double Shoulder = 7;
    // How far a groove leans over the tread's height.
    private const double Lean = 7;
    private const double LevelLine = 2;

    private const double WearSize = 22;
    private const double TempSize = 18;
    // The degree sign's size, as a share of its figure's.
    private const double DegreeShare = 0.66;

    // What a figure can take up: "100", or a theme's wider font, comes down in size to fit, and the
    // other two of its row with it.
    private const double WearRoom = 27;
    private const double TempRoom = 31;
    private const double TempCenter = TreadHeight + 13;
    private const double TempHeight = 23;

    // Half the height of a figure in Barlow, in ems.
    private const double HalfCap = 0.35;

    private static readonly Brush Rubber = Frozen(Color.FromRgb(0x26, 0x2D, 0x37));
    private static readonly Geometry[] LeftZones = CreateZones(Lean);
    private static readonly Geometry[] RightZones = CreateZones(-Lean);

    public static readonly DependencyProperty CornerProperty = DependencyProperty.Register(
        nameof(Corner), typeof(TireCornerInfo), typeof(TireTread),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsRightSideProperty = DependencyProperty.Register(
        nameof(IsRightSide), typeof(bool), typeof(TireTread),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FigureFontProperty = DependencyProperty.Register(
        nameof(FigureFont), typeof(FontFamily), typeof(TireTread),
        new FrameworkPropertyMetadata(new FontFamily("Segoe UI"), FrameworkPropertyMetadataOptions.AffectsRender));

    public TireTread() => SetResourceReference(FigureFontProperty, "Theme.NumericFontFamily");

    public TireCornerInfo? Corner
    {
        get => (TireCornerInfo?)GetValue(CornerProperty);
        set => SetValue(CornerProperty, value);
    }

    public bool IsRightSide
    {
        get => (bool)GetValue(IsRightSideProperty);
        set => SetValue(IsRightSideProperty, value);
    }

    public FontFamily FigureFont
    {
        get => (FontFamily)GetValue(FigureFontProperty);
        set => SetValue(FigureFontProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) => new(TreadWidth, TreadHeight + TempHeight);

    protected override void OnRender(DrawingContext dc)
    {
        if (Corner is not { } tire)
        {
            return;
        }

        string[] wear = [tire.WearLeftDisplay, tire.WearMiddleDisplay, tire.WearRightDisplay];
        string[] temps = [tire.TempLeftDisplay, tire.TempMiddleDisplay, tire.TempRightDisplay];
        var wearSize = WearSize * Math.Min(1, WearRoom / wear.Max(text => Text(text, WearSize, FontWeights.Bold, Brushes.White).Width));
        var tempSize = TempSize * Math.Min(1, TempRoom / temps.Max(text => new Reading(this, text, TempSize).Width));
        Zone(dc, 0, wear[0], wearSize, tire.WearLeftColor, tire.WearLeftFill, new Reading(this, temps[0], tempSize));
        Zone(dc, 1, wear[1], wearSize, tire.WearMiddleColor, tire.WearMiddleFill, new Reading(this, temps[1], tempSize));
        Zone(dc, 2, wear[2], wearSize, tire.WearRightColor, tire.WearRightFill, new Reading(this, temps[2], tempSize));
    }

    private void Zone(DrawingContext dc, int index, string wear, double wearSize, string wearColor, double fill, Reading temp)
    {
        var shape = (IsRightSide ? RightZones : LeftZones)[index];
        var color = (Color)ColorConverter.ConvertFromString(wearColor);
        var healthy = color == StatePalette.PositiveColor;
        var x = (index * (ZoneWidth + Groove)) + (ZoneWidth / 2);
        var figure = Text(wear, wearSize, FontWeights.Bold, healthy ? StatePalette.TextPrimary : Frozen(color));
        dc.DrawGeometry(Rubber, null, shape);
        if (fill > 0)
        {
            var top = TreadHeight * (1 - fill);
            dc.PushClip(shape);
            // Under a figure of its own colour the fill has to stay further back than under a white one.
            dc.DrawRectangle(Frozen(Color.FromArgb(healthy ? (byte)0x66 : (byte)0x4D, color.R, color.G, color.B)), null, new Rect(0, top, TreadWidth, TreadHeight - top));
            // No line where it would cross the figure: it strikes out one of its own colour.
            if (Math.Abs(top + (LevelLine / 2) - (TreadHeight / 2)) > (wearSize * HalfCap) + LevelLine)
            {
                dc.DrawRectangle(Frozen(color), null, new Rect(0, top, TreadWidth, Math.Min(LevelLine, TreadHeight - top)));
            }

            dc.Pop();
        }

        Draw(dc, figure, x - (figure.Width / 2), TreadHeight / 2, wearSize);
        temp.Draw(dc, x);
    }

    private FormattedText Text(string text, double size, FontWeight weight, Brush brush) => new(
        text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
        new Typeface(FigureFont, FontStyles.Normal, weight, FontStretches.Normal),
        size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    /// <summary>Draws a figure from its left edge, centred in height on <paramref name="middle"/>.</summary>
    private static void Draw(DrawingContext dc, FormattedText text, double left, double middle, double size) =>
        dc.DrawText(text, new Point(left, middle + (size * HalfCap) - text.Baseline));

    /// <summary>A temperature: its degree sign is smaller and muted, hung from the top of the figures,
    /// so three of them stay apart in the width of a tire.</summary>
    private sealed class Reading
    {
        private readonly double _size;
        private readonly FormattedText _figure;
        private readonly FormattedText? _degree;

        public Reading(TireTread owner, string text, double size)
        {
            _size = size;
            var degrees = text.EndsWith('°');
            _figure = owner.Text(degrees ? text[..^1] : text, size, FontWeights.SemiBold, StatePalette.TextPrimary);
            _degree = degrees ? owner.Text("°", size * DegreeShare, FontWeights.Medium, StatePalette.TextMuted) : null;
        }

        public double Width => _figure.Width + (_degree?.Width ?? 0);

        public void Draw(DrawingContext dc, double center)
        {
            var left = center - (Width / 2);
            TireTread.Draw(dc, _figure, left, TempCenter, _size);
            if (_degree is not null)
            {
                var size = _size * DegreeShare;
                TireTread.Draw(dc, _degree, left + _figure.Width, TempCenter - ((_size - size) * HalfCap), size);
            }
        }
    }

    // The tread's outline, rounded at the shoulders, cut by the two grooves.
    private static Geometry[] CreateZones(double lean)
    {
        var tread = new RectangleGeometry(new Rect(0, 0, TreadWidth, TreadHeight), Shoulder, Shoulder);
        return Enumerable.Range(0, 3).Select(index =>
        {
            // The outer sides are the tread's own: out past it by more than the lean.
            var left = index == 0 ? -20 : index * (ZoneWidth + Groove);
            var right = index == 2 ? TreadWidth + 20 : (index * (ZoneWidth + Groove)) + ZoneWidth;
            var band = new StreamGeometry();
            using (var context = band.Open())
            {
                context.BeginFigure(new Point(left + (lean / 2), 0), isFilled: true, isClosed: true);
                context.LineTo(new Point(right + (lean / 2), 0), isStroked: false, isSmoothJoin: false);
                context.LineTo(new Point(right - (lean / 2), TreadHeight), isStroked: false, isSmoothJoin: false);
                context.LineTo(new Point(left - (lean / 2), TreadHeight), isStroked: false, isSmoothJoin: false);
            }

            var zone = Geometry.Combine(tread, band, GeometryCombineMode.Intersect, null);
            zone.Freeze();
            return (Geometry)zone;
        }).ToArray();
    }

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
