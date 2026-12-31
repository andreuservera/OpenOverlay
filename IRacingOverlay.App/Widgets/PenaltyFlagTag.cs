using System.Windows;
using System.Windows.Media;
using IRacingOverlay.App.ViewModels;

namespace IRacingOverlay.App.Widgets;

/// <summary>
/// The penalty flag on a driver-table row: one flag cloth, or two overlapped, the one in front whole
/// and the other showing its left side behind it. Black is plain black, the meatball has its orange
/// disc, the furled black its white cross. Colours come from the flag catalog, so a tag always
/// matches the Flags widget's own icon. It sizes itself, so a pair is only as wide as it needs.
/// </summary>
public sealed class PenaltyFlagTag : FrameworkElement
{
    private static readonly Brush Cloth = Frozen(FlagCatalog.Get(FlagKind.Black).Background);
    private static readonly Brush Disc = Frozen(FlagCatalog.Get(FlagKind.Meatball).Foreground);
    private static readonly Brush CrossInk = Frozen(FlagCatalog.Get(FlagKind.Furled).Foreground);
    // The edge is what shows a black cloth on a dark row. Heavier on the plain black flag, which has
    // no mark of its own to be seen by.
    private const double EdgeWidth = 1.4;
    private const double PlainEdgeWidth = 1.7;
    private static readonly Pen Edge = FrozenPen(CrossInk, EdgeWidth);
    private static readonly Pen PlainEdge = FrozenPen(CrossInk, PlainEdgeWidth);
    private static readonly Pen Cross = FrozenPen(CrossInk, 1.7);
    // Shared with the chequered flag, so every flag on a row is the same size.
    internal const double ClothWidth = 24;
    internal const double ClothHeight = 16;
    internal const double ClothRadius = 2;
    // How much of the back flag of a pair shows beside the front one.
    private const double Peek = 10;

    public static readonly DependencyProperty PrimaryProperty = DependencyProperty.Register(
        nameof(Primary), typeof(PenaltyFlag), typeof(PenaltyFlagTag),
        new FrameworkPropertyMetadata(PenaltyFlag.None, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SecondaryProperty = DependencyProperty.Register(
        nameof(Secondary), typeof(PenaltyFlag), typeof(PenaltyFlagTag),
        new FrameworkPropertyMetadata(PenaltyFlag.None, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public PenaltyFlag Primary
    {
        get => (PenaltyFlag)GetValue(PrimaryProperty);
        set => SetValue(PrimaryProperty, value);
    }

    public PenaltyFlag Secondary
    {
        get => (PenaltyFlag)GetValue(SecondaryProperty);
        set => SetValue(SecondaryProperty, value);
    }

    public PenaltyFlagTag()
    {
        SnapsToDevicePixels = true;
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new(Secondary == PenaltyFlag.None ? ClothWidth : ClothWidth + Peek, ClothHeight);

    protected override void OnRender(DrawingContext dc)
    {
        if (Primary == PenaltyFlag.None)
        {
            return;
        }

        var cloth = new Rect(0, 0, ClothWidth, ClothHeight);
        if (Secondary == PenaltyFlag.None)
        {
            DrawCloth(dc, Primary, cloth);
            return;
        }

        var (front, back) = Stacking(Primary, Secondary);
        DrawCloth(dc, back, cloth);
        cloth.Offset(Peek, 0);
        DrawCloth(dc, front, cloth);
    }

    /// <summary>Which of a pair goes in front. The more serious one (the first) does, unless it is
    /// the plain black flag: that has no mark to lose, so a meatball's disc or a furled cross takes
    /// the front instead of being hidden behind it.</summary>
    internal static (PenaltyFlag Front, PenaltyFlag Back) Stacking(PenaltyFlag primary, PenaltyFlag secondary) =>
        primary == PenaltyFlag.Black && secondary != PenaltyFlag.Black ? (secondary, primary) : (primary, secondary);

    /// <summary>One flag cloth: black with its mark, rounded a touch, edged in white.</summary>
    private static void DrawCloth(DrawingContext dc, PenaltyFlag flag, Rect area)
    {
        dc.PushClip(new RectangleGeometry(area, ClothRadius, ClothRadius));
        dc.DrawRectangle(Cloth, null, area);
        DrawFlag(dc, flag, area);
        dc.Pop();
        DrawEdge(dc, flag == PenaltyFlag.Black ? PlainEdge : Edge, area);
    }

    /// <summary>The white edge every flag on a row wears, drawn inside its cloth.</summary>
    internal static void DrawEdge(DrawingContext dc, Rect area) => DrawEdge(dc, Edge, area);

    private static void DrawEdge(DrawingContext dc, Pen pen, Rect area)
    {
        area.Inflate(-pen.Thickness / 2, -pen.Thickness / 2);
        dc.DrawRoundedRectangle(null, pen, area, ClothRadius, ClothRadius);
    }

    private static void DrawFlag(DrawingContext dc, PenaltyFlag flag, Rect area)
    {
        switch (flag)
        {
            case PenaltyFlag.Meatball:
                var radius = area.Height * 0.29;
                dc.DrawEllipse(Disc, null, new Point(area.X + (area.Width / 2), area.Y + (area.Height / 2)), radius, radius);
                break;
            case PenaltyFlag.Furled:
                dc.DrawLine(Cross, area.TopLeft, area.BottomRight);
                dc.DrawLine(Cross, area.TopRight, area.BottomLeft);
                break;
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
