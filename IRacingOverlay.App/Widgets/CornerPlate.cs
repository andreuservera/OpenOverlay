using System.Windows;
using System.Windows.Media;
using IRacingOverlay.App.Overlay;
using IRacingOverlay.App.Widgets.Cockpit;

namespace IRacingOverlay.App.Widgets;

/// <summary>
/// A plate filling a panel's bottom-right corner, its left side cut on the slant with a line along
/// the cut: the cockpit's gear plate, mirrored. Grey at rest, when it is background and fades with
/// the widget's opacity setting; lit, it takes the warning colour and stays.
/// </summary>
public sealed class CornerPlate : FrameworkElement
{
    private const double Lean = 12;
    private const double LineWidth = 3;
    private const double LineGap = 1.5;

    private static readonly Brush Fill = Frozen("#262C36");
    private static readonly Brush Line = Frozen("#3A424E");
    // The warning colour deep into the panel's own, rather than a tint over it: it keeps its figure
    // readable with the background faded out over a bright track.
    private static readonly Brush LitFill = Frozen("#E63C2D1B");

    public static readonly DependencyProperty IsLitProperty = DependencyProperty.Register(
        nameof(IsLit), typeof(bool), typeof(CornerPlate),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PanelBackgroundProperty = DependencyProperty.Register(
        nameof(PanelBackground), typeof(Brush), typeof(CornerPlate),
        new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PanelCornerRadiusProperty = DependencyProperty.Register(
        nameof(PanelCornerRadius), typeof(CornerRadius), typeof(CornerPlate),
        new FrameworkPropertyMetadata(new CornerRadius(8), FrameworkPropertyMetadataOptions.AffectsRender));

    public CornerPlate()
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
        if (width <= Lean + LineWidth + LineGap || height <= 0)
        {
            return;
        }

        dc.PushOpacity(IsLit ? 1 : PanelBackground?.Opacity ?? 1);
        dc.DrawGeometry(IsLit ? LitFill : Fill, null, Shape(LineWidth + LineGap, width, height));
        dc.DrawGeometry(IsLit ? StatePalette.Warning : Line, null, CockpitDashboard.Slanted(new Rect(0, 0, Lean + LineWidth, height), Lean));
        dc.Pop();
    }

    // Everything right of the cut, its last corner following the inside of the panel's edge.
    private Geometry Shape(double left, double width, double height)
    {
        var radius = Math.Clamp(PanelCornerRadius.BottomRight - 1, 0, height);
        var shape = new StreamGeometry();
        using (var context = shape.Open())
        {
            context.BeginFigure(new Point(left + Lean, 0), isFilled: true, isClosed: true);
            context.LineTo(new Point(width, 0), isStroked: false, isSmoothJoin: false);
            context.LineTo(new Point(width, height - radius), isStroked: false, isSmoothJoin: false);
            context.ArcTo(new Point(width - radius, height), new Size(radius, radius), 0, isLargeArc: false, SweepDirection.Clockwise, isStroked: false, isSmoothJoin: false);
            context.LineTo(new Point(left, height), isStroked: false, isSmoothJoin: false);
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
