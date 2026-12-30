using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using IRacingOverlay.App.Overlay;
using IRacingOverlay.App.ViewModels;

namespace IRacingOverlay.App.Widgets;

public partial class TrackInfoPanel : UserControl
{
    private static readonly Brush UsageEmpty = StatePalette.TrackEmpty;
    private static readonly Brush UsageClean = StatePalette.Info;
    private static readonly Brush UsageLow = StatePalette.Positive;
    private static readonly Brush UsageMedium = StatePalette.Warning;
    private static readonly Brush UsageHigh = StatePalette.Critical;

    // Every reading is a cell: 12 either side, 7 above and below, a 1px rule on its left.
    private static readonly Thickness CellPadding = new(12, 7, 12, 7);

    // Swapping in the persisted instance is a DependencyProperty change, and the bar is laid out
    // again for it.
    public static readonly DependencyProperty OptionsProperty = DependencyProperty.Register(
        nameof(Options), typeof(TrackInfoOptions), typeof(TrackInfoPanel),
        new PropertyMetadata(new TrackInfoOptions(), (d, e) => ((TrackInfoPanel)d).OnOptionsChanged(e)));

    // How far a plate's cut leans into it at the bar's height.
    private const double PlateCut = 8;

    private readonly Dictionary<TrackInfoField, FrameworkElement> _fields;
    private readonly List<StackPanel> _stretches = [];

    public TrackInfoPanel()
    {
        InitializeComponent();
        _fields = new Dictionary<TrackInfoField, FrameworkElement>
        {
            [TrackInfoField.TrackName] = FieldTrackName,
            [TrackInfoField.Session] = SessionLabelText,
            [TrackInfoField.AirTemp] = FieldAirTemp,
            [TrackInfoField.TrackTemp] = FieldTrackTemp,
            [TrackInfoField.Wind] = FieldWind,
            [TrackInfoField.Humidity] = FieldHumidity,
            [TrackInfoField.TrackUsage] = FieldTrackUsage,
            [TrackInfoField.TimeLeft] = FieldTimeLeft,
            [TrackInfoField.Lap] = FieldLap,
        };
        PropertyChangedEventManager.AddHandler(Options, OnOptionChanged, string.Empty);
        // The track usage's room depends on the language's own words for it.
        PropertyChangedEventManager.AddHandler(Loc.Instance, OnLanguageChanged, string.Empty);
        LayoutBar();
        Loaded += (_, _) => HoldWidths();
    }

    /// <summary>
    /// The readings that change while driving, each with its widest possible value in either unit
    /// system. Each keeps that width whatever it shows, so the bar never changes size as a decimal
    /// or a digit comes and goes (22°C ↔ 22.5°C, 10:00 → 9:59, E ↔ WNW) — a widget that grows and
    /// shrinks moves everything after it, and can't be placed against anything else on screen. The
    /// dashes shown without data get the same room, so the widget is the same size either way.
    /// </summary>
    private (TextBlock Text, Run? Unit, string[] Widest)[] HeldReadings =>
    [
        (AirTempText, AirTempUnit, ["-88.8°F", "-88.8°C"]),
        (TrackTempText, TrackTempUnit, ["-88.8°F", "-88.8°C"]),
        (WindText, WindUnit, ["88.8 km/h WNW", "88.8 mph WNW"]),
        (HumidityText, HumidityUnit, ["100%"]),
        (TrackUsageText, null, TrackInfoState.TrackUsageTexts),
        (TimeRemainingText, null, ["8:88:88"]),
        (LapText, LapUnit, ["88/~88.8", "888/888"]),
    ];

    private void HoldWidths()
    {
        var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        foreach (var (text, unit, widest) in HeldReadings)
        {
            var figure = new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch);
            if (unit is null)
            {
                text.MinWidth = widest.Max(sample => Width(sample, figure, text.FontSize));
                continue;
            }

            var quiet = new Typeface(unit.FontFamily, unit.FontStyle, unit.FontWeight, unit.FontStretch);
            text.MinWidth = widest.Max(sample =>
            {
                var (value, suffix, rest) = Split(sample);
                return Width(value, figure, text.FontSize) + Width(suffix, quiet, unit.FontSize) + Width(rest, figure, text.FontSize);
            });
        }

        double Width(string sample, Typeface typeface, double size) => new FormattedText(
            sample, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, size, Brushes.White, pixelsPerDip)
            .WidthIncludingTrailingWhitespace;
    }

    private void OnLanguageChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (IsLoaded)
        {
            HoldWidths();
        }
    }

    /// <summary>A reading as its figure, what goes quieter after it (the unit, or the lap's total) and
    /// anything that follows: "13", " km/h", " ESE".</summary>
    private static (string Value, string Unit, string After) Split(string reading)
    {
        var end = 0;
        while (end < reading.Length && (char.IsAsciiDigit(reading[end]) || reading[end] is '.' or '-' or '—'))
        {
            end++;
        }

        var next = reading.LastIndexOf(' ');
        return next > end
            ? (reading[..end], reading[end..next], reading[next..])
            : (reading[..end], reading[end..], "");
    }

    public TrackInfoOptions Options
    {
        get => (TrackInfoOptions)GetValue(OptionsProperty);
        set => SetValue(OptionsProperty, value);
    }

    /// <summary>Puts the visible fields into the bar in the options' order. Neighbours of one group
    /// share a stretch of it with a rule between them; the track and session's stretches, and the
    /// timing's, are plates, so a field looks the same wherever it goes.</summary>
    private void LayoutBar()
    {
        foreach (var cells in _stretches)
        {
            cells.Children.Clear();
        }

        _stretches.Clear();
        Bar.Children.Clear();

        var fields = Options.Bar().Select(cell => cell.Field).ToList();
        var afterPlate = false;
        for (var i = 0; i < fields.Count;)
        {
            var group = TrackInfoOptions.GroupOf(fields[i]);
            var stretch = fields.Skip(i).TakeWhile(field => TrackInfoOptions.GroupOf(field) == group).ToList();
            var onPlate = group != TrackInfoGroup.Conditions;
            var cells = Cells(stretch, onPlate ? "PlateSeparator" : "Surface.Divider");
            _stretches.Add(cells);

            var isFirst = i == 0;
            i += stretch.Count;
            var isLast = i == fields.Count;
            if (onPlate)
            {
                // Room for the cuts; a plate right after another shares that one's.
                cells.Margin = new Thickness(isFirst || afterPlate ? 0 : PlateCut, 0, isLast ? 0 : PlateCut, 0);
                var plate = new SlantedPlate
                {
                    Style = (Style)FindResource("FieldPlate"),
                    CutsLeft = !isFirst,
                    CutsRight = !isLast,
                    FollowsPlate = afterPlate,
                };
                Bar.Children.Add(new Grid { Children = { plate, cells } });
            }
            else
            {
                Bar.Children.Add(cells);
            }

            afterPlate = onPlate;
        }
    }

    private StackPanel Cells(IReadOnlyList<TrackInfoField> fields, string separator)
    {
        var cells = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var field in fields)
        {
            if (cells.Children.Count > 0)
            {
                cells.Children.Add(new Rectangle { Style = (Style)FindResource("BarSeparator"), Fill = (Brush)FindResource(separator) });
            }

            var element = _fields[field];
            element.Margin = CellPadding;
            cells.Children.Add(element);
        }

        return cells;
    }

    private void OnOptionsChanged(DependencyPropertyChangedEventArgs e)
    {
        // Weak, so a thrown-away preview panel isn't kept alive by the long-lived shared options.
        if (e.OldValue is TrackInfoOptions old)
        {
            PropertyChangedEventManager.RemoveHandler(old, OnOptionChanged, string.Empty);
        }

        if (e.NewValue is TrackInfoOptions current)
        {
            PropertyChangedEventManager.AddHandler(current, OnOptionChanged, string.Empty);
        }

        LayoutBar();
    }

    private void OnOptionChanged(object? sender, PropertyChangedEventArgs e) => LayoutBar();

    public void UpdateState(TrackInfoState state)
    {
        TrackNameText.Text = state.TrackNameDisplay;
        SessionLabelText.Text = state.SessionLabelDisplay;
        (AirTempValue.Text, AirTempUnit.Text, _) = Split(state.AirTempDisplay);
        SkyIcon.Condition = state.Condition;
        (TrackTempValue.Text, TrackTempUnit.Text, _) = Split(state.TrackTempDisplay);
        (WindValue.Text, WindUnit.Text, WindFrom.Text) = Split(state.WindDisplay);
        (HumidityValue.Text, HumidityUnit.Text, _) = Split(state.HumidityDisplay);
        TrackUsageText.Text = state.TrackUsageDisplay;
        SetUsageBar(state.TrackUsageLevel);
        TimeRemainingText.Text = state.TimeRemainingDisplay;
        (LapValue.Text, LapUnit.Text, _) = Split(state.LapDisplay);
    }

    private void SetUsageBar(int? level)
    {
        // Unknown states leave every segment dark; "clean" is level 0 and still lights the first one.
        var filled = level is { } value ? value + 1 : 0;
        var fill = level switch
        {
            <= 1 => UsageClean,
            <= 3 => UsageLow,
            <= 5 => UsageMedium,
            _ => UsageHigh,
        };

        for (var i = 0; i < TrackUsageBar.Children.Count; i++)
        {
            ((Path)TrackUsageBar.Children[i]).Fill = i < filled ? fill : UsageEmpty;
        }
    }
}
