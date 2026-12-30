using System.Windows;
using System.Windows.Media;
using IRacingOverlay.App.Overlay;
using IRacingOverlay.App.Widgets.Cockpit;

namespace IRacingOverlay.App.Widgets;

/// <summary>
/// The Fuel Calculator's tank: four slanted quarters, like the cockpit's shift lights, filled in
/// green up to the level. A mark in the warning colour stands where the fuel needed to the finish
/// would reach and, when the level falls short of it, the stretch between the two is tinted: that is
/// what is missing.
/// </summary>
public sealed class FuelTankBar : FrameworkElement
{
    private const int Quarters = 4;
    private const double QuarterGap = 2;
    private const double MarkWidth = 2.5;
    // Keeps the mark apart from the green when the level is past it.
    private const double MarkGap = 1.5;
    // As the cockpit's lamps: a third of the height.
    private const double LeanRatio = 1.0 / 3;

    private static readonly Brush ShortfallFill = Tinted(StatePalette.Warning, 0x4D);

    public static readonly DependencyProperty LevelProperty = DependencyProperty.Register(
        nameof(Level), typeof(double), typeof(FuelTankBar),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty NeededProperty = DependencyProperty.Register(
        nameof(Needed), typeof(double), typeof(FuelTankBar),
        new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Fuel aboard, as a fraction of the tank.</summary>
    public double Level
    {
        get => (double)GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    /// <summary>Fuel needed to the finish, as a fraction of the tank. NaN, or more than a tank: no mark.</summary>
    public double Needed
    {
        get => (double)GetValue(NeededProperty);
        set => SetValue(NeededProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var lean = ActualHeight * LeanRatio;
        var width = ActualWidth - lean;
        if (width <= 0 || ActualHeight <= 0)
        {
            return;
        }

        var level = Math.Clamp(Level, 0, 1) * width;
        double? needed = Needed is > 0 and <= 1 ? Needed * width : null;

        var quarter = (width - ((Quarters - 1) * QuarterGap)) / Quarters;
        for (var i = 0; i < Quarters; i++)
        {
            var start = i * (quarter + QuarterGap);
            var end = start + quarter;
            Band(dc, StatePalette.TrackEmpty, start, end, lean);
            Band(dc, StatePalette.Positive, start, Math.Min(end, level), lean);
            if (needed is { } reach)
            {
                Band(dc, ShortfallFill, Math.Max(start, level), Math.Min(end, reach), lean);
            }
        }

        if (needed is { } at)
        {
            var left = Math.Clamp(at - (MarkWidth / 2), 0, width - MarkWidth);
            Band(dc, StatePalette.TextOnAccent, Math.Max(0, left - MarkGap), Math.Min(width, left + MarkWidth + MarkGap), lean);
            Band(dc, StatePalette.Warning, left, left + MarkWidth, lean);
        }
    }

    // A full-height band between two points of the bar, measured along its foot.
    private void Band(DrawingContext dc, Brush fill, double start, double end, double lean)
    {
        if (end > start)
        {
            dc.DrawGeometry(fill, null, CockpitDashboard.Slanted(new Rect(start, 0, end - start + lean, ActualHeight), lean));
        }
    }

    private static Brush Tinted(Brush brush, byte alpha)
    {
        var color = ((SolidColorBrush)brush).Color;
        var tinted = new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
        tinted.Freeze();
        return tinted;
    }
}
