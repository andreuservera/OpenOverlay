using System.Windows;
using System.Windows.Media;
using IRacingOverlay.App.ViewModels;

namespace IRacingOverlay.App.Widgets;

/// <summary>
/// The chequered flag on a driver-table row whose car has finished: a cloth of four rows of
/// squares, in the same size, rounding and white edge as the penalty flag tag, so the row's
/// tags read as one family. Colours come from the flag catalog, like the Flags widget's own icon.
/// </summary>
public sealed class ChequeredFlagTag : FrameworkElement
{
    private static readonly Brush Light = Frozen(FlagCatalog.Get(FlagKind.Checkered).Background);
    private static readonly Brush Dark = Frozen(FlagCatalog.Get(FlagKind.Checkered).Foreground);
    private const int Rows = 4;

    public ChequeredFlagTag()
    {
        SnapsToDevicePixels = true;
    }

    protected override Size MeasureOverride(Size availableSize) => new(PenaltyFlagTag.ClothWidth, PenaltyFlagTag.ClothHeight);

    protected override void OnRender(DrawingContext dc)
    {
        var area = new Rect(0, 0, PenaltyFlagTag.ClothWidth, PenaltyFlagTag.ClothHeight);
        // Square squares: as many columns as fit at the rows' height.
        var columns = Math.Max(1, (int)Math.Round(area.Width / (area.Height / Rows)));
        var cellWidth = area.Width / columns;
        var cellHeight = area.Height / Rows;

        dc.PushClip(new RectangleGeometry(area, PenaltyFlagTag.ClothRadius, PenaltyFlagTag.ClothRadius));
        dc.DrawRectangle(Light, null, area);
        for (var row = 0; row < Rows; row++)
        {
            for (var column = (row % 2); column < columns; column += 2)
            {
                dc.DrawRectangle(Dark, null, new Rect(column * cellWidth, row * cellHeight, cellWidth, cellHeight));
            }
        }

        dc.Pop();
        PenaltyFlagTag.DrawEdge(dc, area);
    }

    private static Brush Frozen(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
