using System.Globalization;
using System.Text;
using IRacingOverlay.Sdk;

namespace IRacingOverlay.App.ViewModels;

/// <summary>The Standings' gaps next to iRacing's own, for the log.</summary>
/// <param name="Cars">One entry per car, in the table's order: place, CarIdx (<c>~</c> when this
/// client isn't being sent the car's position), our gap and laps down, then iRacing's.</param>
/// <param name="Disagreeing">Cars whose laps down differ, or whose seconds differ by more than one.
/// Only the overall leader's class counts: anywhere else ours is to the class leader and iRacing's to
/// the overall one, so they can't agree.</param>
internal readonly record struct StandingsGapComparison(string Player, string Cars, int Disagreeing);

/// <summary>
/// Puts the Standings' gaps beside the scoring table's, every few minutes of a race, so a long race
/// shows how far they drift apart. The Standings measure each gap at the line from the crossings
/// this client sees, and iRacing only sends the positions of the cars nearest the player: a car
/// out of sight keeps its last measured gap, and laps down can come out short. The scoring table
/// (<see cref="SessionResultPosition.Time"/> and <see cref="SessionResultPosition.Lap"/>) covers
/// every car but runs late and is measured to the overall leader, not the class leader. Which one to
/// trust, and when, is to be decided from what this logs; nothing on screen uses it.
/// </summary>
internal sealed class StandingsGapAudit
{
    private const double LogEverySeconds = 300;
    private const double SecondsApartToDisagree = 1.0;

    private int _sessionNum = -1;
    private double? _lastLoggedAt;

    /// <summary>The comparison once every few minutes of a race; null in between, outside a race,
    /// or while the scoring table is empty.</summary>
    public StandingsGapComparison? Due(TelemetrySnapshot telemetry, IracingSessionInfo? session, IReadOnlyList<StandingsRow> rows)
    {
        var sessionNum = CurrentSession.Number(telemetry, session);
        if (sessionNum != _sessionNum)
        {
            _sessionNum = sessionNum;
            _lastLoggedAt = null;
        }

        if (!telemetry.HasVariable(TelemetryVarNames.SessionTime) || !StandingsBuilder.IsRaceSession(telemetry, session))
        {
            return null;
        }

        var now = telemetry.GetDouble(TelemetryVarNames.SessionTime);
        if (_lastLoggedAt is { } last && now - last < LogEverySeconds)
        {
            return null;
        }

        var results = CurrentSession.Results(telemetry, session);
        if (results.Count == 0 || rows.Count == 0)
        {
            return null;
        }

        _lastLoggedAt = now;
        var pcts = telemetry.HasVariable(TelemetryVarNames.CarIdxLapDistPct) ? telemetry.GetFloatArray(TelemetryVarNames.CarIdxLapDistPct) : [];
        var cars = new StringBuilder();
        var player = "-";
        var disagreeing = 0;
        var leadingClass = rows.FirstOrDefault(r => r.Position == 1)?.CarClassID;
        foreach (var row in rows)
        {
            results.TryGetValue(row.CarIdx, out var scored);
            var unsent = row.CarIdx >= pcts.Length || pcts[row.CarIdx] < 0;
            var entry = string.Create(CultureInfo.InvariantCulture,
                $"P{row.Position}:{row.CarIdx}{(unsent ? "~" : "")} {Ours(row)}|{Theirs(scored)}");
            cars.Append(cars.Length == 0 ? "" : " ").Append(entry);
            if (row.IsPlayer)
            {
                player = entry;
            }

            if (scored is not null && row.CarClassID == leadingClass && !double.IsNaN(row.GapToLeaderSeconds) &&
                (row.LapsDown != scored.Lap || Math.Abs(row.GapToLeaderSeconds - scored.Time) > SecondsApartToDisagree))
            {
                disagreeing++;
            }
        }

        return new StandingsGapComparison(player, cars.ToString(), disagreeing);
    }

    private static string Ours(StandingsRow row) => double.IsNaN(row.GapToLeaderSeconds)
        ? "-"
        : string.Create(CultureInfo.InvariantCulture, $"{row.GapToLeaderSeconds:0.0}+{row.LapsDown}L");

    private static string Theirs(SessionResultPosition? scored) => scored is null
        ? "-"
        : string.Create(CultureInfo.InvariantCulture, $"{scored.Time:0.0}+{scored.Lap}L");
}
