using System.Collections.Concurrent;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using IRacingOverlay.App.ViewModels;

namespace IRacingOverlay.App.Widgets.Cockpit;

/// <summary>
/// The cockpit: the app's own panel (<c>OverlayPanel</c>'s background, edge and corners) holding a
/// row of readouts (<see cref="CockpitLayout"/>), the shift lights as a strip of slanted LEDs across
/// the top and a proximity bar down each side — drawn straight into a DrawingContext so the whole
/// thing redraws cheaply at the cockpit's high refresh rate.
///
/// The readouts sit on the panel itself, told apart by hairlines like the driver tables' rows. The
/// one thing on a plate is the gear, cut on the slant like a car's <see cref="NumberPlate"/>; the
/// LEDs and the in-car adjusters' marks lean the same way. A mark is the colour of its rotary on a
/// GT3 wheel (ABS yellow, TC blue, brake bias orange). Values are bold in tabular figures, so a
/// number never shifts sideways as its digits change. Otherwise colour marks a state: the shift
/// point, ABS intervening, low fuel, a hot temperature, incidents near the limit, gaining or losing
/// time. A new incident flashes its module (<see cref="IncidentFlash"/>).
///
/// The panel follows the widget's opacity setting (<see cref="Overlay.BackgroundOpacity"/>), so the
/// background fades like any other widget's while the values stay fully readable.
/// </summary>
public sealed class CockpitDashboard : FrameworkElement
{
    public static readonly DependencyProperty PanelBackgroundProperty = DependencyProperty.Register(
        nameof(PanelBackground), typeof(Brush), typeof(CockpitDashboard),
        new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PanelBorderProperty = DependencyProperty.Register(
        nameof(PanelBorder), typeof(Brush), typeof(CockpitDashboard),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((CockpitDashboard)d)._edge = null));

    public static readonly DependencyProperty PanelBorderThicknessProperty = DependencyProperty.Register(
        nameof(PanelBorderThickness), typeof(Thickness), typeof(CockpitDashboard),
        new FrameworkPropertyMetadata(new Thickness(1), FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((CockpitDashboard)d)._edge = null));

    public static readonly DependencyProperty PanelCornerRadiusProperty = DependencyProperty.Register(
        nameof(PanelCornerRadius), typeof(CornerRadius), typeof(CockpitDashboard),
        new FrameworkPropertyMetadata(new CornerRadius(8), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ValueFontProperty = DependencyProperty.Register(
        nameof(ValueFont), typeof(FontFamily), typeof(CockpitDashboard),
        new FrameworkPropertyMetadata(SystemFonts.MessageFontFamily, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((CockpitDashboard)d)._valueFace = null));

    public static readonly DependencyProperty LabelFontProperty = DependencyProperty.Register(
        nameof(LabelFont), typeof(FontFamily), typeof(CockpitDashboard),
        new FrameworkPropertyMetadata(SystemFonts.MessageFontFamily, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((CockpitDashboard)d)._labelFace = null));

    private const int ShiftFlashHalfPeriodMs = 90;
    internal const double Padding = 7;
    private const double LabelSize = 10.5;
    internal const double SmallValueSize = 19.5;

    // Where a card's label sits: its capitals start this far down.
    private const double LabelTop = 4;

    // Centre line of the figures in a shared card: clear of the label over them.
    private const double SmallValueCenter = 23.5;

    // Space the label takes at the top of a card.
    private const double LabelBand = 12;

    // Height of a capital in Barlow, in ems.
    private const double CapHeight = 0.7;

    private const string ValueColor = "#F2F4F7";
    private const string LabelColor = "#8B95A3";
    private const string InkColor = "#0A0C0F";
    private const string TrackColor = "#FF1B2029";
    private const string NeutralGauge = "#B4BCC8";
    private const string RadarColor = "#F5A524";
    private const string DividerColor = "#B3262C36";

    // The gear's plate: the two greys of a driver-table number plate.
    private const string PlateFill = "#FF262C36";
    private const string PlateEdge = "#FF3A424E";
    private const double PlateLean = 12;
    private const double PlateEdgeWidth = 3;

    private const double CardRadius = 4;
    private const double TrackRadius = 3;

    // A slanted mark leans a third of its height, as the number plates do.
    private const double LeanRatio = 1.0 / 3;

    // 5 green, 5 yellow, 4 red; every lamp red at the shift point.
    private static readonly string[] LampColors = ["#3DD68C", "#FFD24D", "#F04438"];
    private const string ShiftPointColor = "#F04438";

    private static readonly ConcurrentDictionary<string, Brush> BrushCache = new();
    private static readonly ConcurrentDictionary<string, Pen> PenCache = new();

    // Keeps the shift-point and incident flashes on a wall-clock cadence independent of the
    // telemetry refresh rate; only runs while one of them is on.
    private readonly DispatcherTimer _flashTimer = new() { Interval = TimeSpan.FromMilliseconds(30) };

    private readonly Dictionary<(string Text, double X, double Y), Drawing> _labels = new();

    private readonly IncidentAlertTracker _incidents = new();
    private IncidentFlash? _incidentFlash;

    private CockpitState _state = CockpitState.Empty;
    private CockpitLayout _layout = CockpitLayout.Empty;
    private IReadOnlyList<CockpitModule> _modules = [];
    private bool _shiftLights;
    private bool _radar;
    private Typeface? _valueFace;
    private Typeface? _labelFace;
    private Pen? _edge;

    public CockpitDashboard()
    {
        SnapsToDevicePixels = true;
        SetResourceReference(PanelBackgroundProperty, "Theme.PanelBackground");
        SetResourceReference(PanelBorderProperty, "Theme.PanelBorder");
        SetResourceReference(PanelBorderThicknessProperty, "Theme.PanelBorderThickness");
        SetResourceReference(PanelCornerRadiusProperty, "Theme.PanelCornerRadius");
        SetResourceReference(ValueFontProperty, "Theme.GearFontFamily");
        SetResourceReference(LabelFontProperty, "Theme.LabelFontFamily");
        _flashTimer.Tick += (_, _) =>
        {
            RunFlashTimer();
            InvalidateVisual();
        };
        Unloaded += (_, _) => _flashTimer.Stop();
        Loaded += (_, _) => RunFlashTimer();
    }

    /// <summary>The app's panel brush. Its opacity is how far the widget's opacity setting has faded
    /// the background, which the gear's plate follows.</summary>
    public Brush PanelBackground
    {
        get => (Brush)GetValue(PanelBackgroundProperty);
        set => SetValue(PanelBackgroundProperty, value);
    }

    public Brush? PanelBorder
    {
        get => (Brush?)GetValue(PanelBorderProperty);
        set => SetValue(PanelBorderProperty, value);
    }

    public Thickness PanelBorderThickness
    {
        get => (Thickness)GetValue(PanelBorderThicknessProperty);
        set => SetValue(PanelBorderThicknessProperty, value);
    }

    public CornerRadius PanelCornerRadius
    {
        get => (CornerRadius)GetValue(PanelCornerRadiusProperty);
        set => SetValue(PanelCornerRadiusProperty, value);
    }

    public FontFamily ValueFont
    {
        get => (FontFamily)GetValue(ValueFontProperty);
        set => SetValue(ValueFontProperty, value);
    }

    public FontFamily LabelFont
    {
        get => (FontFamily)GetValue(LabelFontProperty);
        set => SetValue(LabelFontProperty, value);
    }

    public void Update(CockpitState state)
    {
        var recompose = !state.Unsupported.SetEquals(_state.Unsupported);
        _state = state;
        if (recompose)
        {
            Compose();
        }

        WatchIncidents(state.Incidents);
        RunFlashTimer();
        InvalidateVisual();
    }

    /// <summary>Starts a flash when the driver's own count goes up, told apart by the same tracker as
    /// the Incidents widget. A light contact (0x) adds nothing, so it doesn't flash.</summary>
    private void WatchIncidents(IncidentState? incidents)
    {
        if (incidents is null)
        {
            // Disconnected: the next count is a baseline, not an incident.
            _incidents.Reset();
            _incidentFlash = null;
            return;
        }

        var now = Environment.TickCount64;
        if (_incidents.Observe(incidents.MyIncidentCount, TimeSpan.FromMilliseconds(now), incidents.LatestReport)
            is { Points: > 0, IsCorrection: false } alert)
        {
            _incidentFlash = new IncidentFlash(alert.Points, now);
        }
    }

    private void RunFlashTimer()
    {
        if (_incidentFlash is { } flash && flash.IsOver(Environment.TickCount64))
        {
            _incidentFlash = null;
        }

        _flashTimer.IsEnabled = IsLoaded && (_state.ShiftBlink || _incidentFlash is not null);
    }

    /// <summary>Which modules to show, in order, and whether the lights and the radar are on. The
    /// dashboard takes the composed size, so the window follows.</summary>
    public void SetLayout(IReadOnlyList<CockpitModule> modules, bool shiftLights, bool radar)
    {
        _modules = modules;
        _shiftLights = shiftLights;
        _radar = radar;
        Compose();
    }

    /// <summary>Lays out the chosen modules the car can feed.</summary>
    private void Compose()
    {
        var modules = _state.Unsupported.Count == 0 ? _modules : _modules.Where(module => !_state.Unsupported.Contains(module)).ToList();
        _layout = CockpitLayout.Compose(modules, _shiftLights, _radar);
        _labels.Clear();
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize) => _layout.Size;

    // Cached labels were laid out for the old pixels-per-dip.
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        _labels.Clear();
        base.OnDpiChanged(oldDpi, newDpi);
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (_layout.Size.Width <= 0)
        {
            return;
        }

        // The edge is centred on its path, so half of it in keeps it inside the widget.
        var edge = Edge;
        var inset = (edge?.Thickness ?? 0) / 2;
        var frame = new Rect(_layout.Size);
        frame.Inflate(-inset, -inset);
        var radius = Math.Max(0, PanelCornerRadius.TopLeft - inset);
        dc.DrawRoundedRectangle(PanelBackground, edge, frame, radius, radius);

        if (_layout.LeftRadar is { } left && _layout.RightRadar is { } right)
        {
            Radar(dc, _state.LeftProximity, left);
            Radar(dc, _state.RightProximity, right);
        }

        if (_layout.ShiftLights is { } strip)
        {
            ShiftLights(dc, strip);
        }

        Dividers(dc);
        foreach (var cell in _layout.Cells)
        {
            Module(dc, cell);
        }
    }

    /// <summary>How far the opacity setting has faded the background, 0 to 1.</summary>
    private double Fade => PanelBackground.Opacity;

    private Pen? Edge => _edge ??= PanelBorder is { } brush && PanelBorderThickness.Left > 0
        ? Frozen(new Pen(brush, PanelBorderThickness.Left))
        : null;

    // The weights are asked for explicitly: Barlow comes as one family in several weights, so a
    // Normal request would land on its lightest bundled cut. Figures in Bold, labels in SemiBold;
    // a family that is already a heavy cut (the Bahnschrift fallbacks) simply keeps its own.
    private Typeface ValueFace => _valueFace ??= new Typeface(ValueFont, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    private Typeface LabelFace => _labelFace ??= new Typeface(LabelFont, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private double PixelsPerDip => VisualTreeHelper.GetDpi(this).PixelsPerDip;

    // ===== Fixed elements =====

    private void Radar(DrawingContext dc, ProximitySide side, Rect track)
    {
        dc.DrawRoundedRectangle(B(FadedHex(TrackColor)), null, track, TrackRadius, TrackRadius);
        if (side.BandEnd > side.BandStart)
        {
            var height = Math.Max(track.Width, track.Height * (side.BandEnd - side.BandStart));
            var y = Math.Min(track.Y + (track.Height * side.BandStart), track.Bottom - height);
            dc.DrawRoundedRectangle(B(RadarColor), null, new Rect(track.X, y, track.Width, height), TrackRadius, TrackRadius);
        }
    }

    /// <summary>Slanted LEDs, grouped by stage; an unlit one is an empty track with a hint of its
    /// stage.</summary>
    private void ShiftLights(DrawingContext dc, Rect strip)
    {
        const int count = CockpitState.ShiftLightCount;
        const double gap = 2;
        const double stageGap = 6;
        var lean = strip.Height * LeanRatio;
        var lit = ShiftLampsOn ? Math.Clamp(_state.ShiftLightsLit, 0, count) : 0;
        var width = (strip.Width - lean - ((count - 3) * gap) - (2 * stageGap)) / count;
        var x = strip.X;
        for (var i = 0; i < count; i++)
        {
            if (i > 0)
            {
                x += Stage(i) != Stage(i - 1) ? stageGap : gap;
            }

            var color = _state.ShiftBlink ? ShiftPointColor : LampColors[Stage(i)];
            var lamp = Slanted(new Rect(x, strip.Y, width + lean, strip.Height), lean);
            if (i < lit)
            {
                dc.DrawGeometry(B(color), null, lamp);
            }
            else
            {
                dc.DrawGeometry(B(FadedHex(TrackColor)), null, lamp);
                dc.DrawGeometry(B(Tint(color, 0x26)), null, lamp);
            }

            x += width;
        }
    }

    /// <summary>Hairlines between the readouts, as between a driver table's rows. The gear's plate
    /// has an edge of its own, so none follows it.</summary>
    private void Dividers(DrawingContext dc)
    {
        const double half = CockpitLayout.Gap / 2;
        for (var i = 1; i < _layout.Cells.Count; i++)
        {
            var previous = _layout.Cells[i - 1];
            var r = _layout.Cells[i].Bounds;
            if (r.X == previous.Bounds.X)
            {
                dc.DrawRectangle(B(DividerColor), null, new Rect(r.X, r.Y - half - 0.5, r.Width, 1));
            }
            else if (previous.Module != CockpitModule.Gear)
            {
                dc.DrawRectangle(B(DividerColor), null, new Rect(r.X - half - 0.5, r.Y, 1, CockpitLayout.BodyHeight));
            }
        }
    }

    private static int Stage(int index) => index < 5 ? 0 : index < 10 ? 1 : 2;

    /// <summary>False during the "off" half of the shift-point flash; always true otherwise.</summary>
    private bool ShiftLampsOn => !_state.ShiftBlink || Environment.TickCount64 / ShiftFlashHalfPeriodMs % 2 == 0;

    // ===== Modules =====

    /// <summary>The colour of an in-car adjuster's rotary, as GT3 wheels mark them.</summary>
    private static string? AdjusterColor(CockpitModule module) => module switch
    {
        CockpitModule.Abs => "#FFD24D",
        CockpitModule.TractionControl => "#4C9AFF",
        CockpitModule.BrakeBias => "#FF8A3D",
        _ => null,
    };

    private void Module(DrawingContext dc, CockpitCell cell)
    {
        var spec = CockpitModules.Of(cell.Module);
        var reading = spec.Read(_state);
        var r = cell.Bounds;
        var alarm = reading.Tone is CockpitTone.Warning or CockpitTone.Critical;
        var tone = ToneColor(reading.Tone);
        var mark = AdjusterColor(cell.Module);
        var label = LabelColor;
        var value = reading.Value;
        var valueColor = reading.Tone != CockpitTone.Normal ? tone : value is "—" or "–" ? LabelColor : ValueColor;

        if (cell.Module == CockpitModule.Gear)
        {
            // The plate fills with an alarm, and its figure turns to ink on it.
            Plate(dc, r, alarm ? tone : null);
            (label, valueColor) = alarm ? (InkColor, InkColor) : (label, valueColor);
        }
        else if (alarm)
        {
            // An alarm highlights the readout and takes over its mark and label.
            Highlight(dc, r, tone, 0x2E, 0xA6);
            (mark, label) = (mark is null ? null : tone, tone);
        }

        // An incident takes the card over for a moment, whatever its state.
        if (cell.Module == CockpitModule.Incidents && _incidentFlash is { } flash)
        {
            var now = Environment.TickCount64;
            var wash = flash.Wash(now);
            Highlight(dc, r, flash.Color, (int)(wash * 255), (int)(Math.Min(1, wash * 2) * 255));
            if (flash.ShowsPoints(now))
            {
                (value, valueColor, label) = (flash.Text, ValueColor, ValueColor);
            }
        }

        // Centred on the plate at mid-height, not on the cell: the cut takes some of its right side.
        var x = spec.Centered ? r.X + ((r.Width - (PlateLean / 2)) / 2) : r.Right - Padding;
        Label(dc, spec.Label(_state.UnitSystem), x, r.Y + LabelTop, spec.Centered, label, mark);

        if (reading.Bars is { } bars)
        {
            Bars(dc, bars, new Rect(r.X + Padding, r.Y + LabelBand + 5, r.Width - (2 * Padding), r.Height - LabelBand - Padding - 3), cell.FullHeight);
            return;
        }

        var maxWidth = r.Width - (2 * Padding);
        if (!cell.FullHeight)
        {
            Figures(dc, value, SmallValueSize, B(valueColor), x, r.Y + SmallValueCenter, centered: false, maxWidth);
            return;
        }

        var middle = r.Y + LabelBand + ((r.Height - LabelBand) / 2);
        Figures(dc, value, spec.FullSize, B(valueColor), x, middle, spec.Centered, maxWidth);

        if (reading.Gauge is { } gauge)
        {
            Meter(dc, new Rect(r.X + Padding, r.Bottom - Padding - 4, maxWidth, 4), gauge, alarm ? tone : NeutralGauge, vertical: false);
        }
    }

    /// <summary>The gear's plate, its right side cut on the slant with a line along the cut. It is
    /// background, so it fades with the panel unless an alarm fills it.</summary>
    private void Plate(DrawingContext dc, Rect r, string? alarm)
    {
        var line = alarm ?? FadedHex(PlateEdge);
        var fill = alarm ?? FadedHex(PlateFill);
        var cut = r.Right + (CockpitLayout.Gap / 2);
        dc.DrawGeometry(B(fill), null, PlateShape(new Rect(r.TopLeft, new Point(cut - PlateEdgeWidth - 1.5, r.Bottom)), PlateLean));
        dc.DrawGeometry(B(line), null, Slanted(new Rect(new Point(cut - PlateEdgeWidth - PlateLean, r.Top), new Point(cut, r.Bottom)), PlateLean));
    }

    /// <summary>A readout lit up in a state's colour, framed like your own row in the tables.</summary>
    private static void Highlight(DrawingContext dc, Rect r, string color, int fillAlpha, int edgeAlpha) =>
        dc.DrawRoundedRectangle(B(Tint(color, fillAlpha)), Pen(Tint(color, edgeAlpha)), Inset(r), CardRadius, CardRadius);

    /// <summary>Vertical bars side by side when the module has a full column, horizontal bars
    /// stacked when it shares one.</summary>
    private static void Bars(DrawingContext dc, IReadOnlyList<CockpitBar> bars, Rect area, bool vertical)
    {
        const double gap = 4;
        const double widest = 20;
        var span = ((vertical ? area.Width : area.Height) - ((bars.Count - 1) * gap)) / bars.Count;
        var start = 0.0;
        if (vertical && span > widest)
        {
            // Past the width of the Pedal trace's bars they keep it, against the label's side.
            span = widest;
            start = area.Width - (bars.Count * span) - ((bars.Count - 1) * gap);
        }

        for (var i = 0; i < bars.Count; i++)
        {
            var offset = start + (i * (span + gap));
            var track = vertical
                ? new Rect(area.X + offset, area.Y, span, area.Height)
                : new Rect(area.X, area.Y + offset, area.Width, span);
            Meter(dc, track, bars[i].Value, ToneColor(bars[i].Tone), vertical);
        }
    }

    /// <summary>A rounded track filled from the left, or from the bottom, to <paramref name="value"/>.</summary>
    private static void Meter(DrawingContext dc, Rect track, double value, string color, bool vertical)
    {
        var radius = Math.Min(TrackRadius, Math.Min(track.Width, track.Height) / 2);
        dc.DrawRoundedRectangle(B(TrackColor), null, track, radius, radius);
        value = Math.Clamp(value, 0, 1);
        if (value <= 0)
        {
            return;
        }

        var fill = vertical
            ? new Rect(track.X, track.Bottom - (track.Height * value), track.Width, track.Height * value)
            : new Rect(track.X, track.Y, track.Width * value, track.Height);
        dc.DrawRoundedRectangle(B(color), null, fill, radius, radius);
    }

    /// <summary>A parallelogram leaning right by <paramref name="lean"/> over its height.</summary>
    internal static Geometry Slanted(Rect r, double lean)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(new Point(r.Left + lean, r.Top), isFilled: true, isClosed: true);
            context.PolyLineTo([new Point(r.Right, r.Top), new Point(r.Right - lean, r.Bottom), new Point(r.Left, r.Bottom)], isStroked: true, isSmoothJoin: false);
        }

        geometry.Freeze();
        return geometry;
    }

    /// <summary>A card with rounded left corners and its right side leaning by <paramref name="lean"/>.</summary>
    private static Geometry PlateShape(Rect r, double lean)
    {
        var corner = new Size(CardRadius, CardRadius);
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(new Point(r.Left + CardRadius, r.Top), isFilled: true, isClosed: true);
            context.LineTo(new Point(r.Right, r.Top), isStroked: true, isSmoothJoin: false);
            context.LineTo(new Point(r.Right - lean, r.Bottom), isStroked: true, isSmoothJoin: false);
            context.LineTo(new Point(r.Left + CardRadius, r.Bottom), isStroked: true, isSmoothJoin: false);
            context.ArcTo(new Point(r.Left, r.Bottom - CardRadius), corner, 0, isLargeArc: false, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: false);
            context.LineTo(new Point(r.Left, r.Top + CardRadius), isStroked: true, isSmoothJoin: false);
            context.ArcTo(new Point(r.Left + CardRadius, r.Top), corner, 0, isLargeArc: false, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: false);
        }

        geometry.Freeze();
        return geometry;
    }

    private static string ToneColor(CockpitTone tone) => tone switch
    {
        CockpitTone.Positive => "#3DD68C",
        CockpitTone.Negative => "#F26D6D",
        CockpitTone.Warning => "#F5A524",
        CockpitTone.Critical => "#F04438",
        _ => ValueColor,
    };

    // ===== Text =====

    /// <summary>A card's label, over its value and on the same side, with an adjuster's slanted mark
    /// before it. Labels never change between frames at the same place: laid out once, then redrawn
    /// from a frozen drawing.</summary>
    private void Label(DrawingContext dc, string text, double x, double capTop, bool centered, string color, string? mark)
    {
        var key = ($"{text}|{color}|{mark}", x, capTop);
        if (!_labels.TryGetValue(key, out var drawing))
        {
            var group = new DrawingGroup();
            using (var context = group.Open())
            {
                const double capHeight = LabelSize * CapHeight;
                var formatted = Formatted(text, LabelFace, LabelSize, B(color));
                var left = x - (centered ? formatted.Width / 2 : formatted.Width);
                context.DrawText(formatted, new Point(left, capTop + capHeight - formatted.Baseline));
                if (mark is not null)
                {
                    const double lean = capHeight * LeanRatio;
                    const double width = 3 + lean;
                    context.DrawGeometry(B(mark), null, Slanted(new Rect(left - 3.5 - width, capTop, width, capHeight), lean));
                }
            }

            group.Freeze();
            drawing = group;
            _labels[key] = drawing;
        }

        dc.DrawDrawing(drawing);
    }

    /// <summary>
    /// A value in tabular figures: every digit advances by the widest digit's width, so "1" and "8"
    /// take the same room and a number never shifts as it changes. Anchored by the right edge (or
    /// the centre), centred vertically on the capitals, and shrunk to fit if it would overflow.
    /// Drawn as one glyph run; a face that can't give one falls back to a slot per character.
    /// </summary>
    private void Figures(DrawingContext dc, string text, double size, Brush brush, double x, double capCenterY, bool centered, double maxWidth)
    {
        if (text.Length == 0)
        {
            return;
        }

        if (!ValueFace.TryGetGlyphTypeface(out var glyphs) || !text.All(c => glyphs.CharacterToGlyphMap.ContainsKey(c)))
        {
            FiguresBySlot(dc, text, size, brush, x, capCenterY, centered, maxWidth);
            return;
        }

        var indices = new ushort[text.Length];
        var advances = new double[text.Length];
        var offsets = new Point[text.Length];
        var slot = DigitSlot(glyphs);
        for (var i = 0; i < text.Length; i++)
        {
            indices[i] = glyphs.CharacterToGlyphMap[text[i]];
            var own = glyphs.AdvanceWidths[indices[i]];
            advances[i] = Advance(glyphs, text[i], slot);
            offsets[i] = new Point((advances[i] - own) / 2, 0);
        }

        size = FittedSize(glyphs, text, size, maxWidth);
        for (var i = 0; i < text.Length; i++)
        {
            advances[i] *= size;
            offsets[i].X *= size;
        }

        var total = advances.Sum();
        var left = centered ? x - (total / 2) : x - total;
        var baseline = capCenterY + (glyphs.CapsHeight * size / 2);
        var run = new GlyphRun(glyphs, 0, false, size, (float)PixelsPerDip, indices, new Point(left, baseline),
            advances, offsets, null, null, null, null, null);
        dc.DrawGlyphRun(brush, run);
    }

    /// <summary><paramref name="size"/>, or the largest size at which the figures fit
    /// <paramref name="maxWidth"/> if that is smaller.</summary>
    internal static double FittedSize(GlyphTypeface glyphs, string text, double size, double maxWidth)
    {
        var slot = DigitSlot(glyphs);
        return Math.Min(size, maxWidth / text.Sum(c => Advance(glyphs, c, slot)));
    }

    private static double DigitSlot(GlyphTypeface glyphs) =>
        Enumerable.Range('0', 10).Max(digit => glyphs.AdvanceWidths[glyphs.CharacterToGlyphMap[digit]]);

    private static double Advance(GlyphTypeface glyphs, char c, double slot) =>
        char.IsAsciiDigit(c) ? slot : glyphs.AdvanceWidths[glyphs.CharacterToGlyphMap[c]];

    private void FiguresBySlot(DrawingContext dc, string text, double size, Brush brush, double x, double capCenterY, bool centered, double maxWidth)
    {
        var characters = text.Select(c => Formatted(c.ToString(), ValueFace, size, brush)).ToArray();
        var slot = Enumerable.Range('0', 10).Max(digit => Formatted(((char)digit).ToString(), ValueFace, size, brush).WidthIncludingTrailingWhitespace);
        var widths = text.Select((c, i) => char.IsAsciiDigit(c) ? slot : characters[i].WidthIncludingTrailingWhitespace).ToArray();
        var scale = Math.Min(1, maxWidth / widths.Sum());
        var total = widths.Sum() * scale;
        var left = centered ? x - (total / 2) : x - total;
        if (scale < 1)
        {
            dc.PushTransform(new ScaleTransform(scale, scale, left, capCenterY));
        }

        var position = left;
        for (var i = 0; i < characters.Length; i++)
        {
            var character = characters[i];
            dc.DrawText(character, new Point(position + ((widths[i] - character.WidthIncludingTrailingWhitespace) / 2), capCenterY - character.Baseline + (size * 0.35)));
            position += widths[i];
        }

        if (scale < 1)
        {
            dc.Pop();
        }
    }

    private FormattedText Formatted(string text, Typeface face, double size, Brush brush) =>
        new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, brush, PixelsPerDip);

    // ===== Brushes =====

    /// <summary>Half a pixel in, so a 1px outline lands on whole pixels.</summary>
    private static Rect Inset(Rect rect) => new(rect.X + 0.5, rect.Y + 0.5, Math.Max(0, rect.Width - 1), Math.Max(0, rect.Height - 1));

    private static string Tint(string hex, int alpha) => $"#{alpha:X2}{hex[^6..]}";

    private static Brush B(string hex) => BrushCache.GetOrAdd(hex, static value =>
        Frozen(new SolidColorBrush((Color)ColorConverter.ConvertFromString(value))));

    private static Pen Pen(string hex) => PenCache.GetOrAdd(hex, static value => Frozen(new Pen(B(value), 1)));

    /// <summary>The colour with its alpha scaled by the panel's fade, in 1% steps so the brush cache
    /// stays small.</summary>
    private string FadedHex(string hex) =>
        Tint(hex, (int)Math.Round(Convert.ToInt32(hex[1..3], 16) * Math.Round(Math.Clamp(Fade, 0, 1), 2)));

    private static T Frozen<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
