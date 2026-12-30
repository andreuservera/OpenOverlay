using System.Globalization;
using IRacingOverlay.App.ViewModels;

namespace IRacingOverlay.App.Widgets.Cockpit;

/// <summary>What a value means for the driver; the dashboard turns it into a colour. Only
/// <see cref="Warning"/> and <see cref="Critical"/> are states that also tint the module's card.</summary>
internal enum CockpitTone
{
    Normal,
    Positive,
    Negative,
    Warning,
    Critical,
}

/// <summary>A bar inside a module (the pedal inputs), 0 to 1.</summary>
internal readonly record struct CockpitBar(double Value, CockpitTone Tone);

/// <summary>What one module shows right now: a value, or a set of bars in its place, and an
/// optional level gauge drawn under the value when the module has a full column to itself.</summary>
internal sealed record CockpitReading(
    string Value,
    CockpitTone Tone = CockpitTone.Normal,
    double? Gauge = null,
    IReadOnlyList<CockpitBar>? Bars = null);

/// <summary>
/// One entry of the module catalog: how the module is named in the settings, labelled on the
/// dashboard, how much room it takes, and how it reads <see cref="CockpitState"/>. A module the car
/// can't feed (<see cref="CockpitState.Unsupported"/>) is left out of the dashboard.
/// </summary>
/// <param name="IsLarge">Takes a full column (two rows); small modules pair up in one.</param>
/// <param name="Width">Preferred column width at scale M. A shared column takes the wider of its two.</param>
/// <param name="FullSize">Value size when the module has a full column to itself.</param>
/// <param name="AloneWidth">Column width when a small module has it to itself, if its longest usual
/// value needs more than <paramref name="Width"/> at <paramref name="FullSize"/>: the figures would
/// otherwise change size as digits come and go.</param>
/// <param name="Centered">Value centred in the card rather than right-aligned.</param>
internal sealed record CockpitModuleSpec(
    CockpitModule Module,
    Func<UnitSystem, string> Label,
    bool IsLarge,
    double Width,
    double FullSize,
    Func<CockpitState, CockpitReading> Read,
    bool Centered = false,
    double? AloneWidth = null)
{
    public double FullWidth => AloneWidth ?? Width;

    /// <summary>The module in the settings ("Water temp"), in the current language.</summary>
    public string Name => Loc.T($"cockpit.{Module}.name");
}

/// <summary>
/// The catalog. Adding a module is adding a <see cref="CockpitModule"/> value and an entry here:
/// the composition and the drawing work from these entries alone.
/// </summary>
internal static class CockpitModules
{
    // Warning thresholds stay in the telemetry's own units (°C, fraction of the tank); only the
    // text is converted.
    private const double LowFuelFraction = 0.1;
    private const double WaterWarnCelsius = 105;
    private const double OilWarnCelsius = 125;

    private const double SmallFullSize = 30;

    private static readonly Dictionary<CockpitModule, CockpitModuleSpec> Specs = new CockpitModuleSpec[]
    {
        new(CockpitModule.Gear, _ => Loc.T("cockpit.label.gear"), IsLarge: true, Width: 58, FullSize: 56,
            state => new CockpitReading(state.Gear, state.ShiftBlink ? CockpitTone.Critical : CockpitTone.Normal), Centered: true),
        new(CockpitModule.Speed, units => Units.SpeedUnit(units).ToUpperInvariant(), IsLarge: true, Width: 86, FullSize: 42,
            state => new CockpitReading(state.SpeedKph > 0 ? Whole(Units.Speed(state.SpeedKph, state.UnitSystem)) : "—")),
        new(CockpitModule.Rpm, _ => "RPM", IsLarge: false, Width: 74, FullSize: SmallFullSize,
            state => new CockpitReading(state.Rpm > 0 ? Whole(state.Rpm) : "—"), AloneWidth: 102),
        // The configured level; intervention is shown by the tone, never by changing the text.
        new(CockpitModule.Abs, _ => "ABS", IsLarge: false, Width: 70, FullSize: SmallFullSize,
            state => new CockpitReading(
                state.AbsLevel?.ToString(CultureInfo.InvariantCulture) ?? "—",
                state.AbsActive ? CockpitTone.Warning : CockpitTone.Normal)),
        new(CockpitModule.Fuel, units => Loc.F("cockpit.label.fuel", Units.VolumeUnit(units).ToUpperInvariant()), IsLarge: false, Width: 74, FullSize: SmallFullSize,
            state => new CockpitReading(
                state.FuelLiters is { } liters ? Units.Volume(liters, state.UnitSystem).ToString("0.0", CultureInfo.InvariantCulture) : "—",
                state.FuelPct is < LowFuelFraction ? CockpitTone.Warning : CockpitTone.Normal,
                Gauge: state.FuelPct), AloneWidth: 92),
        new(CockpitModule.Inputs, _ => Loc.T("cockpit.label.inputs"), IsLarge: false, Width: 66, FullSize: SmallFullSize,
            state => new CockpitReading("", Bars: [new(state.Throttle, CockpitTone.Positive), new(state.Brake, CockpitTone.Critical)])),
        new(CockpitModule.WaterTemp, units => Loc.F("cockpit.label.water", Units.TemperatureUnit(units)), IsLarge: false, Width: 70, FullSize: SmallFullSize,
            state => Temperature(state, state.WaterTempC, WaterWarnCelsius)),
        new(CockpitModule.OilTemp, units => Loc.F("cockpit.label.oil", Units.TemperatureUnit(units)), IsLarge: false, Width: 70, FullSize: SmallFullSize,
            state => Temperature(state, state.OilTempC, OilWarnCelsius)),
        new(CockpitModule.BrakeBias, _ => "BB %", IsLarge: false, Width: 70, FullSize: SmallFullSize,
            state => new CockpitReading(state.BrakeBias is { } bias ? bias.ToString("0.0", CultureInfo.InvariantCulture) : "—"), AloneWidth: 76),
        new(CockpitModule.TractionControl, _ => "TC", IsLarge: false, Width: 70, FullSize: SmallFullSize,
            state => new CockpitReading(state.TractionControl?.ToString(CultureInfo.InvariantCulture) ?? "—")),
        // Against the limit when the session has one, coloured as the Incidents widget colours it. Wide
        // and without spaces round the slash so a team's "148/150" fits a shared column.
        new(CockpitModule.Incidents, _ => "INC", IsLarge: false, Width: 88, FullSize: SmallFullSize,
            state => state.Incidents is not { } incidents
                ? new CockpitReading("—")
                : new CockpitReading(
                    incidents.NextLimit is { } limit
                        ? string.Create(CultureInfo.InvariantCulture, $"{incidents.CountedTotal}/{limit}")
                        : incidents.CountedTotal.ToString(CultureInfo.InvariantCulture),
                    incidents.Severity switch
                    {
                        IncidentSeverity.Critical => CockpitTone.Critical,
                        IncidentSeverity.Warning => CockpitTone.Warning,
                        _ => CockpitTone.Normal,
                    }), AloneWidth: 98),
        // Green while ahead of the session's best lap, red while behind it.
        new(CockpitModule.Delta, _ => "DELTA", IsLarge: false, Width: 80, FullSize: SmallFullSize,
            state => state.Delta is not { IsValid: true } delta
                ? new CockpitReading("—")
                : new CockpitReading(
                    Delta(delta.DeltaSeconds),
                    delta.DeltaSeconds < 0 ? CockpitTone.Positive : delta.DeltaSeconds > 0 ? CockpitTone.Negative : CockpitTone.Normal), AloneWidth: 106),
    }.ToDictionary(spec => spec.Module);

    public static CockpitModuleSpec Of(CockpitModule module) => Specs[module];

    private static string Whole(double value) => value.ToString("0", CultureInfo.InvariantCulture);

    /// <summary>Always four figures, so it keeps its size: past ten seconds, after a spin or a stop,
    /// the last decimals mean nothing anyway.</summary>
    private static string Delta(double seconds)
    {
        var format = Math.Abs(seconds) switch { >= 99.995 => "0.0", >= 9.9995 => "0.00", _ => "0.000" };
        return (seconds <= 0 ? "-" : "+") + Math.Abs(seconds).ToString(format, CultureInfo.InvariantCulture);
    }

    private static CockpitReading Temperature(CockpitState state, double? celsius, double warnAtCelsius) => new(
        celsius is { } c ? Whole(Units.Temperature(c, state.UnitSystem)) : "—",
        celsius >= warnAtCelsius ? CockpitTone.Warning : CockpitTone.Normal);
}
