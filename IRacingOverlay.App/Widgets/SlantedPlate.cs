using System.Windows;
using System.Windows.Media;
using IRacingOverlay.App.Overlay;
using IRacingOverlay.App.Widgets.Cockpit;

namespace IRacingOverlay.App.Widgets;

/// <summary>
/// A plate for part of a panel, cut on the slant with a line along each cut: the cockpit's gear plate.
/// A side that isn't cut is the panel's own edge, and follows its corners. Grey at rest, when its fill is background and fades
/// with the widget's opacity setting, leaving the line as a divider; lit, it takes the warning colour
/// and stays.
/// </summary>
public sealed class SlantedPlate : FrameworkElement
{
    // How far the cut leans, as a share of the plate's height.
    private const double LeanRatio = 0.25;
    private const double LineWidth = 3;
    private const double LineGap = 1.5;

    private static readonly Brush Fill = Frozen("#262C36");
    private static readonly Brush Line = Frozen("#3A424E");
    internal static readonly Color LineColor = ((SolidColorBrush)Line).Color;
    // The warning colour deep into the panel's own, rather than a tint over it: it keeps its figure
    // readable with the background faded out over a bright track.
    private static readonly Brush LitFill = Frozen("#E63C2D1B");

    public static readonly DependencyProperty IsLitProperty = DependencyProperty.Register(
        nameof(IsLit), typeof(bool), typeof(SlantedPlate),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TintProperty = DependencyProperty.Register(
        nameof(Tint), typeof(Brush), typeof(SlantedPlate),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LineBrushProperty = DependencyProperty.Register(
        nameof(LineBrush), typeof(Brush), typeof(SlantedPlate),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CutsLeftProperty = DependencyProperty.Register(
        nameof(CutsLeft), typeof(bool), typeof(SlantedPlate),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CutsRightProperty = DependencyProperty.Register(
        nameof(CutsRight), typeof(bool), typeof(SlantedPlate),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FollowsPlateProperty = DependencyProperty.Register(
        nameof(FollowsPlate), typeof(bool), typeof(SlantedPlate),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty RoundsTopProperty = DependencyProperty.Register(
        nameof(RoundsTop), typeof(bool), typeof(SlantedPlate),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PanelBackgroundProperty = DependencyProperty.Register(
        nameof(PanelBackground), typeof(Brush), typeof(SlantedPlate),
        new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PanelCornerRadiusProperty = DependencyProperty.Register(
        nameof(PanelCornerRadius), typeof(CornerRadius), typeof(SlantedPlate),
        new FrameworkPropertyMetadata(new CornerRadius(8), FrameworkPropertyMetadataOptions.AffectsRender));

    public SlantedPlate()
    {
        IsHitTestVisible = false;
        SetResourceReference(PanelBackgroundProperty, "Theme.PanelBackground");
        SetResourceReference(PanelCornerRadiusProperty, "Theme.PanelCornerRadius");
    }

    public bool IsLit
    {
        get => (bool)GetValue(IsLitProperty);
        set => SetValue(IsLitProperty, value);
    }

    /// <summary>A colour of the panel's own over the plate, as strong as its alpha. Unlike the grey
    /// it isn't background, so it doesn't fade with it.</summary>
    public Brush? Tint
    {
        get => (Brush?)GetValue(TintProperty);
        set => SetValue(TintProperty, value);
    }

    /// <summary>The line's colour, when it isn't the resting grey or the warning one.</summary>
    public Brush? LineBrush
    {
        get => (Brush?)GetValue(LineBrushProperty);
        set => SetValue(LineBrushProperty, value);
    }

    public bool CutsLeft
    {
        get => (bool)GetValue(CutsLeftProperty);
        set => SetValue(CutsLeftProperty, value);
    }

    public bool CutsRight
    {
        get => (bool)GetValue(CutsRightProperty);
        set => SetValue(CutsRightProperty, value);
    }

    /// <summary>Another plate ends right where this one starts: its line serves for both.</summary>
    public bool FollowsPlate
    {
        get => (bool)GetValue(FollowsPlateProperty);
        set => SetValue(FollowsPlateProperty, value);
    }

    /// <summary>The plate reaches the panel's top edge too, so it follows those corners as well.</summary>
    public bool RoundsTop
    {
        get => (bool)GetValue(RoundsTopProperty);
        set => SetValue(RoundsTopProperty, value);
    }

    /// <summary>The panel's brush; its opacity is how far the background has been faded.</summary>
    public Brush PanelBackground
    {
        get => (Brush)GetValue(PanelBackgroundProperty);
        set => SetValue(PanelBackgroundProperty, value);
    }

    public CornerRadius PanelCornerRadius
    {
        get => (CornerRadius)GetValue(PanelCornerRadiusProperty);
        set => SetValue(PanelCornerRadiusProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var (width, height) = (ActualWidth, ActualHeight);
        var lean = height * LeanRatio;
        if (width <= 2 * (lean + LineWidth + LineGap) || height <= 0)
        {
            return;
        }

        var line = LineBrush ?? (IsLit ? StatePalette.Warning : Line);
        dc.PushOpacity(IsLit ? 1 : PanelBackground?.Opacity ?? 1);
        var shape = Shape(width, height, lean);
        dc.DrawGeometry(IsLit ? LitFill : Fill, null, shape);
        dc.Pop();
        if (Tint is { } tint)
        {
            dc.DrawGeometry(tint, null, shape);
        }

        if (CutsLeft && !FollowsPlate)
        {
            dc.DrawGeometry(line, null, CockpitDashboard.Slanted(new Rect(0, 0, lean + LineWidth, height), lean));
        }

        if (CutsRight)
        {
            dc.DrawGeometry(line, null, CockpitDashboard.Slanted(new Rect(width - lean - LineWidth, 0, lean + LineWidth, height), lean));
        }
    }

    // What the cuts leave, clockwise from the top left. After another plate it starts out of its own
    // bounds, along that plate's line.
    private Geometry Shape(double width, double height, double lean)
    {
        var leftFoot = !CutsLeft ? 0 : FollowsPlate ? LineGap - lean : LineWidth + LineGap;
        var rightFoot = CutsRight ? width - lean - LineWidth - LineGap : width;
        var limit = height / 2;
        var corners = PanelCornerRadius;
        var topLeft = CutsLeft || !RoundsTop ? 0 : Math.Clamp(corners.TopLeft - 1, 0, limit);
        var topRight = CutsRight || !RoundsTop ? 0 : Math.Clamp(corners.TopRight - 1, 0, limit);
        var bottomRight = CutsRight ? 0 : Math.Clamp(corners.BottomRight - 1, 0, limit);
        var bottomLeft = CutsLeft ? 0 : Math.Clamp(corners.BottomLeft - 1, 0, limit);
        var leftTop = CutsLeft ? leftFoot + lean : 0;
        var rightTop = CutsRight ? rightFoot + lean : width;

        var shape = new StreamGeometry();
        using (var context = shape.Open())
        {
            context.BeginFigure(new Point(leftTop + topLeft, 0), isFilled: true, isClosed: true);
            Line(rightTop - topRight, 0);
            Corner(rightTop, topRight, topRight);
            Line(rightFoot, height - bottomRight);
            Corner(rightFoot - bottomRight, height, bottomRight);
            Line(leftFoot + bottomLeft, height);
            Corner(leftFoot, height - bottomLeft, bottomLeft);
            Line(leftTop, topLeft);
            Corner(leftTop + topLeft, 0, topLeft);

            void Line(double x, double y) => context.LineTo(new Point(x, y), isStroked: false, isSmoothJoin: false);

            void Corner(double x, double y, double radius)
            {
                if (radius > 0)
                {
                    context.ArcTo(new Point(x, y), new Size(radius, radius), 0, isLargeArc: false, SweepDirection.Clockwise, isStroked: false, isSmoothJoin: false);
                }
            }
        }

        shape.Freeze();
        return shape;
    }

    private static Brush Frozen(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
