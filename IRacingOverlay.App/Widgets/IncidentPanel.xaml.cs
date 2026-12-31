using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using IRacingOverlay.App.Overlay;
using IRacingOverlay.App.ViewModels;
using IRacingOverlay.App.Widgets.Cockpit;

namespace IRacingOverlay.App.Widgets;

public partial class IncidentPanel : UserControl
{
    // One incident, in milliseconds from its start.
    private const double WipeMs = 200;
    private const double LandedMs = 380;
    private const double FirstBeatMs = 650;
    private const double BeatMs = 420;
    private const double LeaveMs = 3000;
    private const double EndMs = 3300;

    // The bar and the colours moving to a new count.
    private const double SettleMs = 500;
    // At a penalty the bar stays full for a moment before the next stretch opens.
    private const double FullMs = 1300;

    private static readonly DependencyProperty HeatProperty = DependencyProperty.Register(
        nameof(Heat), typeof(double), typeof(IncidentPanel), new PropertyMetadata(0.0, (d, _) => ((IncidentPanel)d).PaintHeat()));

    private static readonly IEasingFunction EaseOut = Frozen(new CubicEase { EasingMode = EasingMode.EaseOut });
    private static readonly IEasingFunction EaseInOut = Frozen(new SineEase { EasingMode = EasingMode.EaseInOut });
    private static readonly IEasingFunction Overshoot = Frozen(new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.5 });

    private readonly IncidentAlertTracker _alerts = new();
    private readonly TranslateTransform _wipe = new();
    // What the bar and colours show or are moving to; null until the first count.
    private (int Total, int Stage, double Position, double Heat)? _shown;

    public IncidentPanel()
    {
        InitializeComponent();
        Flash.SizeChanged += (_, e) => ShapeWipe(e.NewSize);
        PaintHeat();
    }

    private double Heat => (double)GetValue(HeatProperty);

    // Without the system's animations everything changes in place.
    private static bool Moves => SystemParameters.ClientAreaAnimation;

    public void UpdateState(IncidentState state)
    {
        // Empty = disconnected or cleared: the next real count is a baseline, not an incident.
        var isEmpty = ReferenceEquals(state, IncidentState.Empty);
        if (isEmpty)
        {
            _alerts.Reset();
            _shown = null;
            StopAlert();
        }
        else if (_alerts.Observe(state.MyIncidentCount, TimeSpan.FromMilliseconds(Environment.TickCount64), state.LatestReport) is { } alert)
        {
            if (alert.IsCorrection)
            {
                AlertText.Text = InTwoLines(alert.Label);
            }
            else
            {
                ShowAlert(alert);
            }
        }

        // The limit applies to the team's total in a team race, so that's the count on the plate.
        var isTeamRace = state.TeamIncidentCount is not null;
        TotalFigure.Text = isEmpty ? "–" : Number(state.CountedTotal);
        TeamCaption.Visibility = isTeamRace ? Visibility.Visible : Visibility.Collapsed;
        TotalFigure.FontSize = isTeamRace ? 36 : 42;
        MineText.Visibility = TeamCaption.Visibility;
        MineRun.Text = Number(state.MyIncidentCount);

        var limit = state.NextLimit;
        var (oldLabel, oldLimit) = (LimitLabelRun.Text, LimitRun.Text);
        LimitLabelRun.Text = limit is null
            ? ""
            : Loc.T(state.IsDisqualificationNext ? "incident.disqualification" : "incident.driveThrough") + " ";
        LimitRun.Text = limit is { } points ? Number(points) : "";
        LimitText.Visibility = limit is null ? Visibility.Collapsed : Visibility.Visible;
        DockPanel.SetDock(MineText, limit is null ? Dock.Left : Dock.Right);
        var isAlone = limit is null && !isTeamRace;
        Details.Visibility = isAlone ? Visibility.Collapsed : Visibility.Visible;
        AloneText.Visibility = isAlone ? Visibility.Visible : Visibility.Collapsed;
        AloneText.Tag = isEmpty;

        Bar.Visibility = limit is null ? Visibility.Collapsed : Visibility.Visible;
        Bar.StageCount = Math.Max(1, state.StageCount);
        Bar.EndsInDisqualification = state.Limit is > 0;
        if (MoveTo(state, isEmpty))
        {
            LimitLabelRun.BeginAnimation(Run.TextProperty, Keep(oldLabel));
            LimitRun.BeginAnimation(Run.TextProperty, Keep(oldLimit));
        }
    }

    /// <summary>Takes the bar and the colours to the new count. True when it passed a penalty, whose
    /// stretch stays full for a moment.</summary>
    private bool MoveTo(IncidentState state, bool isEmpty)
    {
        var target = (Total: state.CountedTotal, state.Stage, Position: state.Stage + (state.Progress ?? 0), state.Heat);
        if (_shown == target)
        {
            return false;
        }

        // Only more incidents are worth moving for: the first count, a new session or other limits aren't.
        var animate = Moves && _shown is { } last && target.Total > last.Total && target.Stage >= last.Stage;
        var passedPenalty = animate && target.Stage > _shown!.Value.Stage;
        _shown = isEmpty ? null : target;
        if (!animate)
        {
            Set(Bar, IncidentStageBar.PositionProperty, target.Position);
            Set(Bar, IncidentStageBar.FocusedStageProperty, (double)target.Stage);
            Set(this, HeatProperty, target.Heat);
            LimitLabelRun.BeginAnimation(Run.TextProperty, null);
            LimitRun.BeginAnimation(Run.TextProperty, null);
            return false;
        }

        if (passedPenalty)
        {
            // Full and red first, so the penalty is seen to be reached; then the next stretch opens.
            Bar.BeginAnimation(IncidentStageBar.PositionProperty, Track((SettleMs, target.Stage, EaseOut), (FullMs, target.Stage, null), (FullMs + SettleMs, target.Position, EaseInOut)));
            Bar.BeginAnimation(IncidentStageBar.FocusedStageProperty, Track((0, Bar.FocusedStage, null), (FullMs, Bar.FocusedStage, null), (FullMs + SettleMs, target.Stage, EaseInOut)));
            BeginAnimation(HeatProperty, Track((SettleMs, 1, EaseOut), (FullMs, 1, null), (FullMs + SettleMs, target.Heat, EaseInOut)));
        }
        else
        {
            Bar.BeginAnimation(IncidentStageBar.PositionProperty, Track((SettleMs, target.Position, EaseOut)));
            Bar.BeginAnimation(IncidentStageBar.FocusedStageProperty, Track((SettleMs, target.Stage, EaseOut)));
            BeginAnimation(HeatProperty, Track((SettleMs, target.Heat, EaseOut)));
        }

        return passedPenalty;
    }

    private void PaintHeat()
    {
        var isCalm = Heat <= 0;
        TotalFigure.Foreground = isCalm ? StatePalette.TextPrimary : Solid(IncidentHeat.At(Heat, IncidentHeat.ColorOf(StatePalette.TextPrimary)));
        Bar.FillColor = IncidentHeat.At(Heat, IncidentHeat.ColorOf(StatePalette.TextSecondary));
        Plate.Tint = isCalm ? null : Solid(IncidentHeat.PlateTint(Heat));
        Plate.LineBrush = isCalm ? null : Solid(IncidentHeat.At(Heat, SlantedPlate.LineColor));
    }

    /// <summary>
    /// The incident's colour wipes over the plate and its points drop onto it, with a glint across
    /// the panel and its name sliding in beside them. The figure then beats once per point it cost,
    /// a 4x shakes too, and it all wipes away to the new count. A second incident starts it over.
    /// </summary>
    internal void ShowAlert(IncidentAlert alert)
    {
        var brush = alert.Points switch
        {
            0 => StatePalette.TextMuted,
            1 => StatePalette.Accent,
            2 => StatePalette.Warning,
            _ => StatePalette.Critical,
        };
        FlashPlate.Tint = brush;
        FlashPlate.LineBrush = brush;
        FlashFigure.Text = string.Create(CultureInfo.InvariantCulture, $"{alert.Points}x");
        FlashFigure.Foreground = alert.Points > 2 ? Brushes.White : StatePalette.TextOnAccent;
        AlertText.Text = InTwoLines(alert.Label);
        AlertWash.Background = Wash(IncidentHeat.ColorOf(brush));

        StopAlert();
        if (!Moves)
        {
            Flash.BeginAnimation(OpacityProperty, Track((0, 1, null), (LeaveMs, 1, null), (LeaveMs + 1, 0, null)));
            AlertBlock.BeginAnimation(OpacityProperty, Track((0, 1, null), (LeaveMs, 1, null), (LeaveMs + 1, 0, null)));
            Info.BeginAnimation(OpacityProperty, Track((0, 0, null), (LeaveMs, 0, null), (LeaveMs + 1, 1, null)));
            return;
        }

        var width = Plate.ActualWidth + (Plate.ActualHeight / 2);
        Flash.BeginAnimation(OpacityProperty, Track((0, 1, null), (EndMs, 1, null), (EndMs + 1, 0, null)));
        _wipe.BeginAnimation(TranslateTransform.XProperty, Track((0, -width, null), (WipeMs, 0, EaseOut), (LeaveMs, 0, null), (EndMs, width, EaseInOut)));

        AlertBlock.BeginAnimation(OpacityProperty, Track((0, 0, null), (120, 0, null), (LandedMs, 1, EaseOut), (LeaveMs, 1, null), (LeaveMs + 150, 0, EaseInOut)));
        AlertSlide.BeginAnimation(TranslateTransform.XProperty, Track((0, -18, null), (120, -18, null), (LandedMs + 60, 0, EaseOut)));
        Info.BeginAnimation(OpacityProperty, Track((120, 0, EaseOut), (LeaveMs + 100, 0, null), (EndMs, 1, EaseInOut)));

        // A light contact costs nothing: it is named, without the noise.
        if (alert.Points == 0)
        {
            return;
        }

        var scale = new List<(double, double, IEasingFunction?)> { (0, 2.2, null), (60, 2.2, null), (LandedMs, 1, Overshoot) };
        for (var beat = 0; beat < Math.Min(alert.Points, 4); beat++)
        {
            var start = FirstBeatMs + (beat * BeatMs);
            scale.AddRange([(start, 1, null), (start + 110, 1.16, EaseOut), (start + 330, 1, EaseInOut)]);
        }

        Scale(FlashScale, Track([.. scale]));
        FlashFigure.BeginAnimation(OpacityProperty, Track((0, 0, null), (60, 0, null), (180, 1, null)));
        AlertWash.BeginAnimation(OpacityProperty, Track((WipeMs, 1, EaseOut), (700, 0.45, EaseInOut), (LeaveMs, 0.45, null), (EndMs, 0, EaseInOut)));
        Glint.BeginAnimation(OpacityProperty, Track((0, 0, null), (90, 0, null), (200, 0.8, null), (400, 0.15, null), (470, 0, null)));
        GlintSlide.BeginAnimation(TranslateTransform.XProperty, Track((0, -30, null), (560, ActualWidth, EaseInOut)));
        // Out of sight until the plate is wiped, so the new count isn't glimpsed before its incident.
        TotalFigure.BeginAnimation(OpacityProperty, Track((0, 0, null), (LeaveMs, 0, null), (LeaveMs + 1, 1, null)));
        Scale(TotalScale, Track((0, 1.3, null), (LeaveMs + 60, 1.3, null), (EndMs + 200, 1, Overshoot)));
        if (alert.Points > 2)
        {
            FlashShake.BeginAnimation(TranslateTransform.XProperty, Track((0, 0, null), (250, 0, null), (300, -5, null), (355, 4, null), (410, -3, null), (465, 2, null), (520, 0, null)));
        }
    }

    private void StopAlert()
    {
        foreach (UIElement element in new UIElement[] { Flash, FlashFigure, TotalFigure, AlertBlock, Info, AlertWash, Glint })
        {
            element.BeginAnimation(OpacityProperty, null);
        }

        foreach (var slide in new[] { _wipe, AlertSlide, GlintSlide, FlashShake })
        {
            slide.BeginAnimation(TranslateTransform.XProperty, null);
        }

        Scale(FlashScale, null);
        Scale(TotalScale, null);
    }

    // Leaning like the plate, so the colour's edge travels parallel to its cut.
    private void ShapeWipe(Size size)
    {
        var lean = size.Height / 4;
        var shape = CockpitDashboard.Slanted(new Rect(-lean, 0, size.Width + (2 * lean), size.Height), lean).Clone();
        shape.Transform = _wipe;
        Flash.Clip = shape;
    }

    /// <summary>The name over two lines when it has more than one word, split where they come out most even.</summary>
    internal static string InTwoLines(string label)
    {
        var middle = -1;
        for (var i = label.IndexOf(' '); i >= 0; i = label.IndexOf(' ', i + 1))
        {
            if (middle < 0 || Math.Max(i, label.Length - i - 1) < Math.Max(middle, label.Length - middle - 1))
            {
                middle = i;
            }
        }

        return middle < 0 ? label : $"{label[..middle]}\n{label[(middle + 1)..]}";
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static void Set(UIElement element, DependencyProperty property, double value)
    {
        element.BeginAnimation(property, null);
        element.SetValue(property, value);
    }

    private static void Scale(ScaleTransform transform, AnimationTimeline? animation)
    {
        transform.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        transform.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }

    /// <summary>The limit just reached stays written while its stretch is full, then the next one shows.</summary>
    private static StringAnimationUsingKeyFrames Keep(string text)
    {
        var keep = new StringAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(FullMs), FillBehavior = FillBehavior.Stop };
        keep.KeyFrames.Add(new DiscreteStringKeyFrame(text, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        return keep;
    }

    /// <summary>A value over time: each step is reached at its millisecond, eased or straight.</summary>
    private static DoubleAnimationUsingKeyFrames Track(params (double Ms, double Value, IEasingFunction? Ease)[] steps)
    {
        var track = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(steps[^1].Ms) };
        foreach (var (ms, value, ease) in steps)
        {
            track.KeyFrames.Add(new EasingDoubleKeyFrame(value, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms)), ease));
        }

        track.Freeze();
        return track;
    }

    private static Brush Wash(Color color)
    {
        var brush = new LinearGradientBrush(
            Color.FromArgb(0x80, color.R, color.G, color.B),
            Color.FromArgb(0x00, color.R, color.G, color.B),
            0);
        brush.Freeze();
        return brush;
    }

    private static Brush Solid(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static T Frozen<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
