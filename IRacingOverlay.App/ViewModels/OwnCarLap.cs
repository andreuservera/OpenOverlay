using IRacingOverlay.Sdk;

namespace IRacingOverlay.App.ViewModels;

/// <summary>
/// Where the player's own car is in its laps: laps started, laps completed and how far round the
/// current one. iRacing's player-only variables (Lap, LapCompleted, LapDistPct) read 0 whenever the
/// player isn't in the car — and in a team race the car carries on with a teammate driving it. Seen
/// at Spa's 12 h (2026-11-28): through the teammate's stints LapCompleted read 0 while the car was on
/// lap 31…299, so the lap counter showed "0/" the laps left and the fuel history was wiped at every
/// driver swap. Out of the car, the car's own CarIdx entry is read instead; it is the same car.
/// </summary>
internal readonly record struct OwnCarLap(int Lap, int LapCompleted, double LapDistPct)
{
    /// <summary>The player's car's lap; null without either lap counter at all.</summary>
    public static OwnCarLap? Read(TelemetrySnapshot telemetry, IracingSessionInfo? session)
    {
        if (!InTheCar(telemetry) && FromTheCarArrays(telemetry, session) is { } car)
        {
            return car;
        }

        var hasLap = telemetry.HasVariable(TelemetryVarNames.Lap);
        var hasCompleted = telemetry.HasVariable(TelemetryVarNames.LapCompleted);
        if (!hasLap && !hasCompleted)
        {
            return null;
        }

        var completed = hasCompleted ? telemetry.GetInt(TelemetryVarNames.LapCompleted) : telemetry.GetInt(TelemetryVarNames.Lap) - 1;
        var lap = hasLap ? telemetry.GetInt(TelemetryVarNames.Lap) : completed + 1;
        var pct = telemetry.HasVariable(TelemetryVarNames.LapDistPct) ? telemetry.GetFloat(TelemetryVarNames.LapDistPct) : 0;
        return new OwnCarLap(lap, completed, pct);
    }

    /// <summary>A missing IsOnTrack reads as in the car: the player-only variables are then all there is.</summary>
    private static bool InTheCar(TelemetrySnapshot telemetry) =>
        !telemetry.HasVariable(TelemetryVarNames.IsOnTrack) || telemetry.GetBool(TelemetryVarNames.IsOnTrack);

    /// <summary>The car's CarIdx entry, while it is in the world; null otherwise (garage, tow).</summary>
    private static OwnCarLap? FromTheCarArrays(TelemetrySnapshot telemetry, IracingSessionInfo? session)
    {
        if (session?.DriverInfo is not { } driverInfo ||
            !telemetry.HasVariable(TelemetryVarNames.CarIdxLap) ||
            !telemetry.HasVariable(TelemetryVarNames.CarIdxLapDistPct))
        {
            return null;
        }

        var carIdx = driverInfo.DriverCarIdx;
        var laps = telemetry.GetIntArray(TelemetryVarNames.CarIdxLap);
        var pcts = telemetry.GetFloatArray(TelemetryVarNames.CarIdxLapDistPct);
        if (carIdx < 0 || carIdx >= laps.Length || carIdx >= pcts.Length || laps[carIdx] < 0 || pcts[carIdx] < 0)
        {
            return null;
        }

        var completed = laps[carIdx] - 1;
        if (telemetry.HasVariable(TelemetryVarNames.CarIdxLapCompleted) &&
            telemetry.GetIntArray(TelemetryVarNames.CarIdxLapCompleted) is var completedArray &&
            carIdx < completedArray.Length)
        {
            completed = completedArray[carIdx];
        }

        return new OwnCarLap(laps[carIdx], completed, pcts[carIdx]);
    }
}
