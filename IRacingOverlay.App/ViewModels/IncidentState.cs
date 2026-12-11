namespace IRacingOverlay.App.ViewModels;

public enum IncidentSeverity
{
    Normal,
    Warning,
    Critical,
}

public sealed class IncidentState
{
    public required int MyIncidentCount { get; init; }
    /// <summary>null when not in a team race (solo racing has no separate team total).</summary>
    public required int? TeamIncidentCount { get; init; }

    /// <summary>Incident points before disqualification; null when the session has no limit.</summary>
    public int? Limit { get; init; }

    /// <summary>Incident points that bring the first drive-through (iRacing's
    /// IncidentWarningInitialLimit); null when the session hands out none.</summary>
    public int? FirstDriveThroughAt { get; init; }

    /// <summary>Further points that bring each next drive-through after the first
    /// (IncidentWarningSubsequentLimit); null when only the first one is set.</summary>
    public int? DriveThroughEvery { get; init; }

    /// <summary>The latest incident as iRacing logged it; null on builds without PlayerIncidents.</summary>
    public IncidentReport? LatestReport { get; init; }

    public static IncidentState Empty { get; } = new() { MyIncidentCount = 0, TeamIncidentCount = null };

    /// <summary>The total the limit applies to: the team's in a team race, otherwise your own.</summary>
    public int CountedTotal => TeamIncidentCount ?? MyIncidentCount;

    /// <summary>
    /// The next count that costs something: the next drive-through while there is one before the
    /// disqualification, otherwise the disqualification itself. At Spa's 12 h (first at 50, then
    /// every 20, out at 150) that is 50, then 70, 90, 110, 130 and 150. Reaching a threshold serves
    /// it, so the one after shows from that point on. Null when the session has no limit at all.
    /// </summary>
    public int? NextLimit => Thresholds.Next;

    /// <summary>Colour only means something against a limit: amber from half of the way from the
    /// last threshold to the next, red from 80% of it. Before the first one that is simply the
    /// fraction of it, as it always was.</summary>
    public IncidentSeverity Severity => Progress switch
    {
        null => IncidentSeverity.Normal,
        >= 0.8 => IncidentSeverity.Critical,
        >= 0.5 => IncidentSeverity.Warning,
        _ => IncidentSeverity.Normal,
    };

    /// <summary>How far from the last threshold to the next the count is, 0–1; null without a limit.
    /// At or past the disqualification, the last threshold there is, it stays full.</summary>
    public double? Progress => Thresholds is { Next: { } next } thresholds
        ? CountedTotal >= next
            ? 1
            : Math.Clamp((double)(CountedTotal - thresholds.Previous) / (next - thresholds.Previous), 0, 1)
        : null;

    private (int Previous, int? Next) Thresholds
    {
        get
        {
            var total = CountedTotal;
            var disqualification = Limit is > 0 ? Limit : null;
            if (FirstDriveThroughAt is not { } first || first <= 0)
            {
                return (0, disqualification);
            }

            var previous = 0;
            int? next = first;
            if (total >= first)
            {
                previous = first;
                if (DriveThroughEvery is { } every && every > 0)
                {
                    var served = (total - first) / every;
                    previous = first + served * every;
                    next = previous + every;
                }
                else
                {
                    next = null;
                }
            }

            // Past the last drive-through, or with none left before it, the disqualification is next.
            if (disqualification is { } dq && (next is null || next >= dq))
            {
                return (Math.Min(previous, dq), dq);
            }

            return (previous, next);
        }
    }
}
