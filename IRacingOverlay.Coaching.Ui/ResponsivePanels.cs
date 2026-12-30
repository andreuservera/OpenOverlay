using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace IRacingOverlay.Coaching.Ui;

/// <summary>
/// The tiles in one row, or in rows of two when one row would leave them too narrow for their value.
/// </summary>
public sealed class TilePanel : Panel
{
    /// <summary>The narrowest a tile may get before the row is split.</summary>
    private const double MinTile = 160;

    private int _columns = 1;

    protected override Size MeasureOverride(Size availableSize)
    {
        var count = InternalChildren.Count;
        if (count == 0)
        {
            return default;
        }

        var width = double.IsInfinity(availableSize.Width) ? count * MinTile : availableSize.Width;
        _columns = width / count >= MinTile ? count : Math.Min(2, count);
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(new Size(width / _columns, double.PositiveInfinity));
        }

        var height = 0.0;
        for (var first = 0; first < count; first += _columns)
        {
            height += RowHeight(first);
        }

        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var tile = finalSize.Width / _columns;
        var y = 0.0;
        for (var first = 0; first < InternalChildren.Count; first += _columns)
        {
            var height = RowHeight(first);
            for (var i = first; i < Math.Min(first + _columns, InternalChildren.Count); i++)
            {
                InternalChildren[i].Arrange(new Rect((i - first) * tile, y, tile, height));
            }

            y += height;
        }

        return finalSize;
    }

    private double RowHeight(int first)
    {
        var height = 0.0;
        for (var i = first; i < Math.Min(first + _columns, InternalChildren.Count); i++)
        {
            height = Math.Max(height, InternalChildren[i].DesiredSize.Height);
        }

        return height;
    }
}

/// <summary>Two blocks side by side, or the second under the first when the page is narrow.</summary>
public sealed class SideBySidePanel : Panel
{
    private const double Gap = 24;

    /// <summary>The narrowest the panel may be with its blocks still side by side.</summary>
    private const double MinWidthForTwo = 600;

    private bool _stacked;

    /// <summary>The first block's share of the width; the second takes the rest.</summary>
    public double FirstShare { get; set; } = 0.5;

    protected override Size MeasureOverride(Size availableSize)
    {
        if (InternalChildren.Count != 2)
        {
            return default;
        }

        var width = double.IsInfinity(availableSize.Width) ? MinWidthForTwo : availableSize.Width;
        _stacked = width < MinWidthForTwo;
        var (first, second) = Widths(width);
        InternalChildren[0].Measure(new Size(first, double.PositiveInfinity));
        InternalChildren[1].Measure(new Size(second, double.PositiveInfinity));
        var (a, b) = (InternalChildren[0].DesiredSize.Height, InternalChildren[1].DesiredSize.Height);
        return new Size(width, _stacked ? a + StackGap(b) + b : Math.Max(a, b));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (InternalChildren.Count != 2)
        {
            return finalSize;
        }

        var (first, second) = Widths(finalSize.Width);
        var (a, b) = (InternalChildren[0].DesiredSize.Height, InternalChildren[1].DesiredSize.Height);
        InternalChildren[0].Arrange(new Rect(0, 0, first, a));
        InternalChildren[1].Arrange(_stacked ? new Rect(0, a + StackGap(b), second, b) : new Rect(first + Gap, 0, second, b));
        return finalSize;
    }

    private (double First, double Second) Widths(double width) => _stacked
        ? (width, width)
        : ((width - Gap) * FirstShare, (width - Gap) * (1 - FirstShare));

    private static double StackGap(double second) => second > 0 ? 14 : 0;
}

/// <summary>
/// A table row (or its headings): columns of a set width and, last, a note in words that takes
/// what is left. When what is left is too little to read, the note goes on a line of its own under
/// the numbers, which then share the row; the note's heading is dropped with it. Every row of a
/// table works its columns out from the same width, so they line up without a shared size group.
/// </summary>
public sealed class TableRowPanel : Panel
{
    /// <summary>The narrowest the note may get beside the numbers.</summary>
    private const double MinNote = 120;

    private double[] _columns = [];
    private bool _flexible;
    private bool _stacked;

    /// <summary>
    /// The columns' widths but the note's, e.g. "150*,94,78". A star on the first one lets it grow:
    /// it and the note share the spare width, one part to two.
    /// </summary>
    public string Columns
    {
        get => string.Join(",", _columns.Select(c => c.ToString(CultureInfo.InvariantCulture)));
        set
        {
            var parts = value.Split(',');
            _flexible = parts[0].EndsWith('*');
            _columns = [.. parts.Select(p => double.Parse(p.TrimEnd('*'), CultureInfo.InvariantCulture))];
        }
    }

    /// <summary>True for the headings, whose last one has no place once the note is under the row.</summary>
    public bool IsHeading { get; set; }

    /// <summary>A column left out when the note is under the row (one that only repeats another), or -1.</summary>
    public int Spare { get; set; } = -1;

    private UIElement? Note => InternalChildren.Count > _columns.Length ? InternalChildren[_columns.Length] : null;

    protected override Size MeasureOverride(Size availableSize)
    {
        var total = _columns.Sum();
        var width = double.IsInfinity(availableSize.Width) ? total + MinNote : availableSize.Width;
        _stacked = width - total < MinNote;
        var widths = Widths(width);
        var row = 0.0;
        for (var i = 0; i < Math.Min(_columns.Length, InternalChildren.Count); i++)
        {
            InternalChildren[i].Measure(new Size(widths[i], double.PositiveInfinity));
            row = Math.Max(row, widths[i] > 0 ? InternalChildren[i].DesiredSize.Height : 0);
        }

        if (Note is not { } note)
        {
            return new Size(width, row);
        }

        note.Measure(new Size(NoteWidth(width, widths), double.PositiveInfinity));
        return new Size(width, _stacked ? row + NoteHeight(note) : Math.Max(row, note.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var widths = Widths(finalSize.Width);
        var note = Note;
        var row = _stacked && note != null ? Math.Max(0, finalSize.Height - NoteHeight(note)) : finalSize.Height;
        var x = 0.0;
        for (var i = 0; i < Math.Min(_columns.Length, InternalChildren.Count); i++)
        {
            InternalChildren[i].Arrange(new Rect(x, 0, widths[i], widths[i] > 0 ? row : 0));
            x += widths[i];
        }

        note?.Arrange(_stacked
            ? new Rect(0, row, NoteWidth(finalSize.Width, widths), NoteHeight(note))
            : new Rect(x, 0, NoteWidth(finalSize.Width, widths), finalSize.Height));
        return finalSize;
    }

    private double NoteWidth(double width, double[] widths) =>
        !_stacked ? Math.Max(0, width - widths.Sum()) : IsHeading ? 0 : width;

    private double NoteHeight(UIElement note) =>
        IsHeading || note is TextBlock { Text.Length: 0 } ? 0 : note.DesiredSize.Height;

    private double[] Widths(double width)
    {
        var widths = (double[])_columns.Clone();
        if (_stacked && Spare >= 0)
        {
            widths[Spare] = 0;
        }

        var total = widths.Sum();
        if (_stacked && total > width)
        {
            return [.. widths.Select(w => w * width / total)];
        }

        if (_flexible)
        {
            var spare = width - (total - widths[0]);
            widths[0] = Math.Max(widths[0], _stacked ? spare : spare / 3);
        }

        return widths;
    }
}
