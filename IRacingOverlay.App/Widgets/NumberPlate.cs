using System.Windows;
using System.Windows.Media;
using IRacingOverlay.App.ViewModels;

namespace IRacingOverlay.App.Widgets;

/// <summary>
/// What sits behind a driver-table row's position and car number: a filled plate cut in two on the
/// slant, "8 / 7", with the car's class colour as the line between the halves. Two greys on every
/// row but yours, which is amber and white. The line is all that says a car's class, so it stays
/// when only one of the two figures is shown: after the position, or before the number.
/// Only the shapes: the figures are the row's own text, on top.
/// </summary>
public sealed class NumberPlate : FrameworkElement
{
    // How far every slanted edge leans over the plate's height.
    private const double Lean = 7;
    // The class line, and the dark gap on each side of it that keeps it apart from the fills: a
    // class can be amber or white too, like the two halves of your own plate.
    private const double LineWidth = 5;
    private const double Gap = 1;
    private const double LineRoom = (LineWidth / 2) + Gap;
    // Where the line crosses mid-height, from the start of the column it is in.
    private const double AfterPosition = 29;
    private const double BeforeNumber = 2;
    // What the plate leaves free at the end of its columns, before the next one.
    private const double TrailingRoom = 7.5;

    private static readonly Brush PositionFill = Frozen("#262C36");
    private static readonly Brush NumberFill = Frozen("#3A424E");
    private static readonly Brush PlayerPositionFill = Frozen("#FFD24D");
    private static readonly Brush PlayerNumberFill = Frozen("#F2F4F7");
    private static readonly Brush GapFill = Frozen("#0A0C0F");

    public static readonly DependencyProperty IsPlayerProperty = DependencyProperty.Register(
        nameof(IsPlayer), typeof(bool), typeof(NumberPlate),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ClassBrushProperty = DependencyProperty.Register(
        nameof(ClassBrush), typeof(Brush), typeof(NumberPlate),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ColumnsProperty = DependencyProperty.Register(
        nameof(Columns), typeof(DriverTableColumnLayout), typeof(NumberPlate),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public bool IsPlayer
    {
        get => (bool)GetValue(IsPlayerProperty);
        set => SetValue(IsPlayerProperty, value);
    }

    /// <summary>The class line's colour; null in a single-class session, where the halves are only cut.</summary>
    public Brush? ClassBrush
    {
        get => (Brush?)GetValue(ClassBrushProperty);
        set => SetValue(ClassBrushProperty, value);
    }

    /// <summary>The table's columns, which say what the plate holds and where it starts.</summary>
    public DriverTableColumnLayout? Columns
    {
        get => (DriverTableColumnLayout?)GetValue(ColumnsProperty);
        set => SetValue(ColumnsProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (Columns is not { } columns || columns.Plate == NumberPlateKind.None || ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }

        // Out over the row's inset (or the previous column's trailing room) on the left.
        var left = -columns.PlateLead;
        var right = ActualWidth - TrailingRoom;
        var room = ClassBrush is null ? Gap : LineRoom;
        var positionFill = IsPlayer ? PlayerPositionFill : PositionFill;
        var numberFill = IsPlayer ? PlayerNumberFill : NumberFill;
        switch (columns.Plate)
        {
            case NumberPlateKind.PositionAndNumber:
                dc.DrawGeometry(GapFill, null, Slanted(left, right, straightLeft: true));
                dc.DrawGeometry(positionFill, null, Slanted(left, AfterPosition - room, straightLeft: true));
                dc.DrawGeometry(numberFill, null, Slanted(AfterPosition + room, right));
                DrawClassLine(AfterPosition);
                break;
            case NumberPlateKind.Position:
                dc.DrawGeometry(positionFill, null, Slanted(left, AfterPosition - LineRoom, straightLeft: true));
                DrawClassLine(AfterPosition);
                break;
            case NumberPlateKind.Number when ClassBrush is null:
                dc.DrawGeometry(numberFill, null, Slanted(left, right, straightLeft: true));
                break;
            case NumberPlateKind.Number:
                DrawClassLine(BeforeNumber);
                dc.DrawGeometry(numberFill, null, Slanted(BeforeNumber + LineRoom, right));
                break;
        }

        void DrawClassLine(double x)
        {
            if (ClassBrush is not null)
            {
                dc.DrawGeometry(ClassBrush, null, Slanted(x - (LineWidth / 2), x + (LineWidth / 2)));
            }
        }
    }

    // A full-height band between two mid-height positions, its edges on the lean.
    private StreamGeometry Slanted(double left, double right, bool straightLeft = false)
    {
        var height = ActualHeight;
        var shape = new StreamGeometry();
        using (var context = shape.Open())
        {
            context.BeginFigure(new Point(straightLeft ? left : left + (Lean / 2), 0), isFilled: true, isClosed: true);
            context.LineTo(new Point(right + (Lean / 2), 0), isStroked: false, isSmoothJoin: false);
            context.LineTo(new Point(right - (Lean / 2), height), isStroked: false, isSmoothJoin: false);
            context.LineTo(new Point(straightLeft ? left : left - (Lean / 2), height), isStroked: false, isSmoothJoin: false);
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
