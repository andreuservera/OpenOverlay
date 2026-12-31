using System.Windows;
using System.Windows.Media;
using IRacingOverlay.App.Overlay;
using IRacingOverlay.App.Widgets.Cockpit;

namespace IRacingOverlay.App.Widgets;

/// <summary>
/// How far the next penalty is. A slanted bar cut in one stretch per penalty: with a single limit it
/// is one piece; in an endurance race the drive-throughs served are small full blocks on the left,
/// the stretch being run takes the width, and those to come wait on the right, the disqualification
/// last and in dark red. Passing a penalty fills its stretch, which then folds away as the next opens.
/// </summary>
public sealed class IncidentStageBar : FrameworkElement
{
    private const double LeanRatio = 1.0 / 3;
    private const double Gap = 2;
    private const double BlockWidth = 5;
    // Any more and the stretch being run would be too short to read.
    private const int MaxStages = 8;
    private const int ServedKept = 3;

    private static readonly Color Empty = Color.FromRgb(0x2B, 0x32, 0x3D);
    private static readonly Color EmptyDisqualification = Color.FromRgb(0x6B, 0x2A, 0x2A);
    private static readonly Color Served = IncidentHeat.ColorOf(StatePalette.TextMuted);

    public static readonly DependencyProperty PositionProperty = Property(nameof(Position), 0.0);
    public static readonly DependencyProperty FocusedStageProperty = Property(nameof(FocusedStage), 0.0);
    public static readonly DependencyProperty StageCountProperty = Property(nameof(StageCount), 1);
    public static readonly DependencyProperty EndsInDisqualificationProperty = Property(nameof(EndsInDisqualification), false);
    public static readonly DependencyProperty FillColorProperty = Property(nameof(FillColor), Colors.White);

    /// <summary>The stretches filled: 2.4 is two and four tenths of the third.</summary>
    public double Position
    {
        get => (double)GetValue(PositionProperty);
        set => SetValue(PositionProperty, value);
    }

    /// <summary>The stretch that takes the width. In between two, one folds as the other opens.</summary>
    public double FocusedStage
    {
        get => (double)GetValue(FocusedStageProperty);
        set => SetValue(FocusedStageProperty, value);
    }

    public int StageCount
    {
        get => (int)GetValue(StageCountProperty);
        set => SetValue(StageCountProperty, value);
    }

    public bool EndsInDisqualification
    {
        get => (bool)GetValue(EndsInDisqualificationProperty);
        set => SetValue(EndsInDisqualificationProperty, value);
    }

    public Color FillColor
    {
        get => (Color)GetValue(FillColorProperty);
        set => SetValue(FillColorProperty, value);
    }

    /// <summary>The stretches drawn, when there are more than fit: the last few served and what is ahead.</summary>
    internal static (int First, int Count) Window(int stages, int focused)
    {
        var count = Math.Min(stages, MaxStages);
        return (Math.Clamp(focused - ServedKept, 0, stages - count), count);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var lean = ActualHeight * LeanRatio;
        var (first, count) = Window(Math.Max(1, StageCount), (int)FocusedStage);
        var open = ActualWidth - lean - ((count - 1) * (BlockWidth + Gap));
        if (open <= 0 || ActualHeight <= 0)
        {
            return;
        }

        var x = 0.0;
        for (var i = first; i < first + count; i++)
        {
            var focus = Math.Max(0, 1 - Math.Abs(i - FocusedStage));
            var width = BlockWidth + ((open - BlockWidth) * focus);
            var isDisqualification = EndsInDisqualification && StageCount > 1 && i == StageCount - 1;
            Band(x, width, isDisqualification ? EmptyDisqualification : Empty);
            Band(x, width * Math.Clamp(Position - i, 0, 1), IncidentHeat.Mix(Served, FillColor, focus));
            x += width + Gap;
        }

        void Band(double from, double width, Color color)
        {
            if (width > 0)
            {
                dc.DrawGeometry(new SolidColorBrush(color), null, CockpitDashboard.Slanted(new Rect(from, 0, width + lean, ActualHeight), lean));
            }
        }
    }

    private static DependencyProperty Property<T>(string name, T initial) => DependencyProperty.Register(
        name, typeof(T), typeof(IncidentStageBar),
        new FrameworkPropertyMetadata(initial, FrameworkPropertyMetadataOptions.AffectsRender));
}
