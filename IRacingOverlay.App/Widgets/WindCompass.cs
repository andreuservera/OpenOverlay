using System.Collections.Concurrent;
using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace IRacingOverlay.App.Widgets;

/// <summary>
/// Wind dial drawn from the driver's seat: a top-down car sits in the middle with its nose always
/// up, the ring turns with the car's heading, broken by its N/E/S/W letters, and the arrow comes in
/// from the side the wind blows from and stops just short of the car, so it shows where the wind hits
/// it. The arrow is what the dial is for, so it keeps its size and goes over any letter in its
/// way. Both angles animate the short way round.
/// </summary>
public sealed class WindCompass : FrameworkElement
{
    private static readonly Duration Turn = new(TimeSpan.FromMilliseconds(350));
    private static readonly IEasingFunction Ease = CreateEase();
    private static readonly (string Letter, double Bearing)[] Cardinals = [("N", 0), ("E", 90), ("S", 180), ("W", 270)];
    private static readonly ConcurrentDictionary<(string, double, Brush, FontFamily), FormattedText> LetterCache = new();

    // The car's length, as a share of the dial.
    private const double CarLength = 0.32;

    // A dark edge around the arrow, so it stands clear of a letter it covers.
    private static readonly Pen ArrowEdge = CreateArrowEdge();

    // Half the height of a capital in Barlow, in ems.
    private const double HalfCap = 0.35;

    public static readonly DependencyProperty WindAngleProperty = Register(nameof(WindAngle), 0.0);
    public static readonly DependencyProperty CompassAngleProperty = Register(nameof(CompassAngle), 0.0);
    public static readonly DependencyProperty RingBrushProperty = Register<Brush>(nameof(RingBrush), Brushes.DimGray);
    public static readonly DependencyProperty LetterBrushProperty = Register<Brush>(nameof(LetterBrush), Brushes.Gray);
    public static readonly DependencyProperty NorthBrushProperty = Register<Brush>(nameof(NorthBrush), Brushes.OrangeRed);
    public static readonly DependencyProperty ArrowBrushProperty = Register<Brush>(nameof(ArrowBrush), Brushes.DeepSkyBlue);
    public static readonly DependencyProperty CarBrushProperty = Register<Brush>(nameof(CarBrush), Brushes.LightGray);

    private double? _windTarget;
    private double? _compassTarget;
    private (double Size, Geometry Arcs)? _arcs;

    /// <summary>Where the wind comes from, degrees clockwise from the car's nose (animated).</summary>
    public double WindAngle { get => (double)GetValue(WindAngleProperty); set => SetValue(WindAngleProperty, value); }

    /// <summary>Where north sits, degrees clockwise from the car's nose (animated).</summary>
    public double CompassAngle { get => (double)GetValue(CompassAngleProperty); set => SetValue(CompassAngleProperty, value); }

    public Brush RingBrush { get => (Brush)GetValue(RingBrushProperty); set => SetValue(RingBrushProperty, value); }

    public Brush LetterBrush { get => (Brush)GetValue(LetterBrushProperty); set => SetValue(LetterBrushProperty, value); }

    public Brush NorthBrush { get => (Brush)GetValue(NorthBrushProperty); set => SetValue(NorthBrushProperty, value); }

    public Brush ArrowBrush { get => (Brush)GetValue(ArrowBrushProperty); set => SetValue(ArrowBrushProperty, value); }

    public Brush CarBrush { get => (Brush)GetValue(CarBrushProperty); set => SetValue(CarBrushProperty, value); }

    /// <summary>Points the dial. Null wind hides the arrow; null heading hides the compass letters.
    /// An animated turn redraws at most <paramref name="frameRate"/> times a second.</summary>
    public void Point(double? windFromRelativeDeg, double? headingDeg, bool animate, int frameRate = 60)
    {
        _windTarget = Aim(WindAngleProperty, _windTarget, windFromRelativeDeg, animate, frameRate);
        _compassTarget = Aim(CompassAngleProperty, _compassTarget, headingDeg is { } heading ? -heading : null, animate, frameRate);
        InvalidateVisual();
    }

    private double? Aim(DependencyProperty property, double? current, double? target, bool animate, int frameRate)
    {
        if (target is not { } goal)
        {
            return null;
        }

        if (!animate || current is not { } from)
        {
            BeginAnimation(property, null);
            SetValue(property, goal);
            return goal;
        }

        var shortest = ((((goal - from) % 360) + 540) % 360) - 180;
        if (Math.Abs(shortest) < 0.5)
        {
            return from;
        }

        var to = from + shortest;
        var turn = new DoubleAnimation(to, Turn) { EasingFunction = Ease };
        Timeline.SetDesiredFrameRate(turn, frameRate);
        BeginAnimation(property, turn);
        return to;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 0)
        {
            return;
        }

        // The letters sit on the ring, so it is drawn in by as much as they stand out from it.
        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        var fontSize = Math.Max(8, size * 0.16);
        var radius = (size / 2) - (fontSize * HalfCap) - 0.5;
        var ring = new Pen(RingBrush, Math.Max(1.5, size * 0.03));

        if (_compassTarget is null)
        {
            dc.DrawEllipse(null, ring, center, radius, radius);
        }
        else
        {
            DrawCompass(dc, center, radius, fontSize, ring);
        }

        var length = size * CarLength;
        dc.PushTransform(new MatrixTransform(length, 0, 0, length, center.X, center.Y));
        dc.DrawGeometry(LetterBrush, null, TopDownCar.Wheels);
        dc.DrawGeometry(CarBrush, null, TopDownCar.Body);
        dc.Pop();

        if (_windTarget is not null)
        {
            DrawWind(dc, center, size);
        }
    }

    private void DrawCompass(DrawingContext dc, Point center, double radius, double fontSize, Pen ring)
    {
        if (_arcs?.Size != radius)
        {
            _arcs = (radius, CreateArcs(radius, fontSize));
        }

        dc.PushTransform(new TranslateTransform(center.X, center.Y));
        dc.PushTransform(new RotateTransform(CompassAngle));
        dc.DrawGeometry(null, ring, _arcs.Value.Arcs);
        dc.Pop();
        dc.Pop();

        var family = TextElement.GetFontFamily(this);
        foreach (var (letter, bearing) in Cardinals)
        {
            var brush = letter == "N" ? NorthBrush : LetterBrush;
            var text = LetterCache.GetOrAdd((letter, fontSize, brush, family), key => new FormattedText(
                key.Item1, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(key.Item4, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                key.Item2, key.Item3, VisualTreeHelper.GetDpi(this).PixelsPerDip));
            var at = OnCircle(center, radius, CompassAngle + bearing);
            dc.DrawText(text, new Point(at.X - (text.Width / 2), at.Y - text.Baseline + (fontSize * HalfCap)));
        }
    }

    /// <summary>The ring around the origin, open at each cardinal point for its letter.</summary>
    private static Geometry CreateArcs(double radius, double fontSize)
    {
        var gap = ((fontSize * 0.5) + 2) / radius * 180 / Math.PI;
        var arcs = new StreamGeometry();
        using (var g = arcs.Open())
        {
            foreach (var (_, bearing) in Cardinals)
            {
                g.BeginFigure(OnCircle(default, radius, bearing + gap), isFilled: false, isClosed: false);
                g.ArcTo(OnCircle(default, radius, bearing + 90 - gap), new Size(radius, radius), 0, isLargeArc: false, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: false);
            }
        }

        arcs.Freeze();
        return arcs;
    }

    private void DrawWind(DrawingContext dc, Point center, double size)
    {
        var from = WindAngle;

        // One broad dart: its notched base on the ring on the upwind side, its tip stopping
        // short of the car's outline there, so it lands on the part of the car the wind hits.
        var tipReach = CarReach(from, size) + (size * 0.03);
        var baseReach = (size * 0.46) - 1;
        var length = baseReach - tipReach;
        var half = Math.Min(length * 0.5, size * 0.11);
        var tip = OnCircle(center, tipReach, from);
        var notch = OnCircle(center, baseReach - (length * 0.28), from);
        var back = OnCircle(center, baseReach, from);

        var (sin, cos) = Math.SinCos(from * Math.PI / 180);
        var dart = new StreamGeometry();
        using (var g = dart.Open())
        {
            g.BeginFigure(tip, true, true);
            g.LineTo(new Point(back.X + (cos * half), back.Y + (sin * half)), true, true);
            g.LineTo(notch, true, true);
            g.LineTo(new Point(back.X - (cos * half), back.Y - (sin * half)), true, true);
        }

        dc.DrawGeometry(null, ArrowEdge, dart);
        dc.DrawGeometry(ArrowBrush, null, dart);
    }

    /// <summary>Distance from the centre to the car's bounding box along a bearing.</summary>
    private static double CarReach(double degrees, double size)
    {
        var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);
        var length = size * CarLength;
        var acrossSide = Math.Abs(sin) > 1e-6 ? (TopDownCar.HalfWidth * length) / Math.Abs(sin) : double.MaxValue;
        var acrossEnd = Math.Abs(cos) > 1e-6 ? (0.5 * length) / Math.Abs(cos) : double.MaxValue;
        return Math.Min(acrossSide, acrossEnd);
    }

    /// <summary>A point on a circle, angle in degrees clockwise from straight up.</summary>
    private static Point OnCircle(Point center, double radius, double degrees)
    {
        var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);
        return new Point(center.X + (sin * radius), center.Y - (cos * radius));
    }

    private static Pen CreateArrowEdge()
    {
        var pen = new Pen(new SolidColorBrush(Color.FromRgb(0x0E, 0x11, 0x16)), 3) { LineJoin = PenLineJoin.Round };
        pen.Freeze();
        return pen;
    }

    private static IEasingFunction CreateEase()
    {
        var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };
        ease.Freeze();
        return ease;
    }

    private static DependencyProperty Register<T>(string name, T defaultValue) =>
        DependencyProperty.Register(name, typeof(T), typeof(WindCompass),
            new FrameworkPropertyMetadata(defaultValue, FrameworkPropertyMetadataOptions.AffectsRender));
}
