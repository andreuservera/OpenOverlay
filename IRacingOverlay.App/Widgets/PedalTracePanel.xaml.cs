using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using IRacingOverlay.App.Overlay;
using IRacingOverlay.App.ViewModels;

namespace IRacingOverlay.App.Widgets;

public partial class PedalTracePanel : UserControl
{
    private const double BlockGap = 14;
    // From the first or last block to the panel's edge.
    private const double EdgePadding = 12;
    // Beside the gear's plate: its cut already leaves room.
    private const double PlateGap = 8;
    // The plate's width with one side cut, and the room each cut takes from its figure.
    private const double PlateWidth = 64;
    private const double PlateCut = 14;

    // Swapping in the persisted instance is a DependencyProperty change, and the strip is laid out
    // again for it.
    public static readonly DependencyProperty OptionsProperty = DependencyProperty.Register(
        nameof(Options), typeof(PedalTraceOptions), typeof(PedalTracePanel),
        new PropertyMetadata(new PedalTraceOptions(), (d, e) => ((PedalTracePanel)d).OnOptionsChanged(e)));

    public static readonly DependencyProperty TraceMinWidthProperty = DependencyProperty.Register(
        nameof(TraceMinWidth), typeof(double), typeof(PedalTracePanel), new PropertyMetadata(220.0));

    private readonly Dictionary<PedalTraceElement, FrameworkElement> _blocks;

    public PedalTracePanel()
    {
        InitializeComponent();
        _blocks = new Dictionary<PedalTraceElement, FrameworkElement>
        {
            [PedalTraceElement.Gear] = GearBlock,
            [PedalTraceElement.Speed] = SpeedBlock,
            [PedalTraceElement.Steering] = SteeringBlock,
            [PedalTraceElement.Trace] = TraceBlock,
            [PedalTraceElement.Pedals] = PedalsBlock,
        };
        PropertyChangedEventManager.AddHandler(Options, OnOptionChanged, string.Empty);
        LayoutStrip();
    }

    public PedalTraceOptions Options
    {
        get => (PedalTraceOptions)GetValue(OptionsProperty);
        set => SetValue(OptionsProperty, value);
    }

    /// <summary>The trace's own width, which with the other blocks' gives the widget its width:
    /// hiding a block narrows the widget rather than stretching the trace.</summary>
    public double TraceMinWidth
    {
        get => (double)GetValue(TraceMinWidthProperty);
        set => SetValue(TraceMinWidthProperty, value);
    }

    public void UpdateState(PedalTraceState state)
    {
        SetPedal(ThrottleBar, ThrottleText, state.Throttle);
        SetPedal(BrakeBar, BrakeText, state.Brake);
        SetPedal(ClutchBar, ClutchText, state.Clutch);
        SetText(GearText, state.Gear);
        SetText(SpeedText, state.SpeedDisplay);
        SetText(SpeedUnitText, state.SpeedUnitDisplay);
        WheelRotation.Angle = state.SteeringIconAngle;
        Trace.SetTrace(state);
    }

    /// <summary>Puts the visible blocks into the strip in the options' order; the trace's column
    /// stretches, every other block keeps its own width.</summary>
    private void LayoutStrip()
    {
        Strip.ColumnDefinitions.Clear();
        foreach (var block in _blocks.Values)
        {
            block.Visibility = Visibility.Collapsed;
        }

        var strip = Options.Strip().ToList();
        for (var i = 0; i < strip.Count; i++)
        {
            var element = strip[i];
            var block = _blocks[element];
            Strip.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = element == PedalTraceElement.Trace ? new GridLength(1, GridUnitType.Star) : GridLength.Auto,
            });
            Grid.SetColumn(block, i);
            block.Visibility = Visibility.Visible;
            var (isFirst, isLast) = (i == 0, i == strip.Count - 1);
            if (element == PedalTraceElement.Gear)
            {
                LayoutPlate(isFirst, isLast);
                continue;
            }

            var left = isFirst ? EdgePadding : strip[i - 1] == PedalTraceElement.Gear ? PlateGap : BlockGap;
            var vertical = element is PedalTraceElement.Trace or PedalTraceElement.Pedals ? 9 : 8;
            block.Margin = new Thickness(left, vertical, isLast ? EdgePadding : 0, vertical);
        }
    }

    /// <summary>The gear's plate runs to the panel's edge at either end of the strip, and is cut on the
    /// slant wherever another block follows or comes before it.</summary>
    private void LayoutPlate(bool isFirst, bool isLast)
    {
        GearPlate.CutsLeft = !isFirst;
        GearPlate.CutsRight = !isLast;
        GearBlock.Width = isFirst || isLast ? PlateWidth : PlateWidth + PlateCut;
        GearBlock.Margin = new Thickness(isFirst ? 0 : PlateGap, 0, 0, 0);
        // Centred on what the cuts leave; lifted a touch, as the figure sits low in its line.
        GearText.Margin = new Thickness(isFirst ? 0 : PlateCut, -4, isLast ? 0 : PlateCut, 0);
    }

    private void OnOptionsChanged(DependencyPropertyChangedEventArgs e)
    {
        // Weak, so a thrown-away preview panel isn't kept alive by the long-lived shared options.
        if (e.OldValue is PedalTraceOptions old)
        {
            PropertyChangedEventManager.RemoveHandler(old, OnOptionChanged, string.Empty);
        }

        if (e.NewValue is PedalTraceOptions current)
        {
            PropertyChangedEventManager.AddHandler(current, OnOptionChanged, string.Empty);
        }

        LayoutStrip();
    }

    private void OnOptionChanged(object? sender, PropertyChangedEventArgs e) => LayoutStrip();

    // A released pedal's figure steps back, so the ones in use stand out.
    private static void SetPedal(PedalBar bar, TextBlock percent, double value)
    {
        bar.Value = value;
        var text = PedalTraceState.Percent(value);
        SetText(percent, text);
        percent.Foreground = text == "0" ? StatePalette.TextMuted : StatePalette.TextPrimary;
    }

    // Only when it changes: the widget updates at the high rate, and a new Text measures again.
    private static void SetText(TextBlock block, string text)
    {
        if (block.Text != text)
        {
            block.Text = text;
        }
    }
}
