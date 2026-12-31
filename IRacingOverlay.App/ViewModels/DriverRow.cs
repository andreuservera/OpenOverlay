using System.Globalization;
using IRacingOverlay.App.Localization;

namespace IRacingOverlay.App.ViewModels;

/// <summary>Where a car is in the race relative to the player, whatever their order on track.</summary>
public enum LapRelation
{
    SameLap,
    /// <summary>A lap or more down on the player: the player is lapping them.</summary>
    Lapped,
    /// <summary>A lap or more up on the player: they are lapping, or have lapped, the player.</summary>
    Lapping,
    /// <summary>A lapped car just up the road: the player is about to put it a(nother) lap down.</summary>
    BeingLapped,
}

/// <summary>What the pits have to say about a car, for the row's pit plate.</summary>
public enum PitPhase
{
    /// <summary>Hasn't stopped yet.</summary>
    None,
    InLane,
    OutLap,
    /// <summary>Racing on after its last stop.</summary>
    Stopped,
}

/// <summary>A penalty flag a driver-table row can show.</summary>
public enum PenaltyFlag
{
    None,
    Black,
    Meatball,
    Furled,
}

/// <summary>
/// One driver's line in a timing table, with every column's formatting. Shared by Standings and
/// Relative so the two tables can't drift apart: they render from the same template against the
/// same column set, and the only thing each defines for itself is what its GAP column means.
/// </summary>
public abstract class DriverRow
{
    public required int CarIdx { get; init; }
    public required int Position { get; init; }
    public required int ClassPosition { get; init; }

    /// <summary>Starting grid slot, overall and in class; 0 when the car has none (not a race, or
    /// it joined after the grid was set).</summary>
    public int StartPosition { get; init; }
    public int StartClassPosition { get; init; }
    public required string Name { get; init; }

    /// <summary>The name is the team's (a team event), written as registered: the driver name
    /// formats split a person's name and mean nothing for a team's. Trimmed when it doesn't fit.</summary>
    public bool IsTeamName { get; init; }
    public required string CarNumber { get; init; }
    public required bool IsPlayer { get; init; }

    /// <summary>A spectator driving as a ghost: listed, but out of the classification — no position,
    /// no iRating swing, and not counted in its class's size or strength.</summary>
    public bool IsGhost { get; init; }
    public required bool OnPitRoad { get; init; }

    /// <summary>Whole seconds in the pit lane so far; null for a car not on a stop, or whose way in
    /// wasn't seen (out of the garage, towed). Whole, so the row redraws once a second at most.</summary>
    public int? PitLaneSeconds { get; init; }

    /// <summary>Out of the pits (a stop, or the garage) and still on the lap it left on: tagged OUT
    /// where PIT was. Never together with <see cref="OnPitRoad"/>.</summary>
    public bool IsOutLap { get; init; }

    /// <summary>The out-lap follows <see cref="LastPitStop"/>, rather than the garage.</summary>
    public bool IsOutLapFromStop { get; init; }

    /// <summary>Has taken the chequered flag (Standings, and Relative from it). Its tag is then the
    /// row's only one, replacing PIT, OUT and any penalty flag: after the line, being done is the
    /// news, and two tags squeezed the name down to a few letters.</summary>
    public bool HasFinished { get; init; }

    public bool ShowsPitTag => OnPitRoad && !HasFinished;

    public bool ShowsOutTag => IsOutLap && !HasFinished;

    /// <summary>PIT or OUT, beside the name when the last-pit column isn't there to say it.</summary>
    public bool ShowsPitStateTag => ShowsPitTag || ShowsOutTag;

    public bool ShowsPenaltyTag => HasPenaltyFlag && !HasFinished;

    /// <summary>Out of the race for now: parked in the garage, retired or disconnected (see
    /// GarageTracker). Only Standings sets this, and only in a race; Relative leaves out every car
    /// not on track.</summary>
    public bool InGarage { get; init; }
    public bool HasBlackFlag { get; init; }
    /// <summary>The furled black flag: a warning, or a slow-down penalty to serve on track.</summary>
    public bool HasFurledFlag { get; init; }
    public bool HasMeatballFlag { get; init; }

    /// <summary>The row's tag holds two flags at most, the more serious first: black (serve a
    /// penalty in the pits), meatball (pit for repairs), furled black (slow down).</summary>
    public PenaltyFlag PrimaryPenalty => HasBlackFlag ? PenaltyFlag.Black
        : HasMeatballFlag ? PenaltyFlag.Meatball
        : HasFurledFlag ? PenaltyFlag.Furled
        : PenaltyFlag.None;

    public PenaltyFlag SecondaryPenalty => PrimaryPenalty switch
    {
        PenaltyFlag.Black when HasMeatballFlag => PenaltyFlag.Meatball,
        PenaltyFlag.Black or PenaltyFlag.Meatball when HasFurledFlag => PenaltyFlag.Furled,
        _ => PenaltyFlag.None,
    };

    public bool HasPenaltyFlag => PrimaryPenalty != PenaltyFlag.None;
    public required int CurrentLap { get; init; }
    public required double LastLapTime { get; init; }
    public required double BestLapTime { get; init; }
    public required bool IsMultiClass { get; init; }
    public required int IRating { get; init; }
    public required string LicString { get; init; }
    public required double IRatingDelta { get; init; }
    /// <summary>Fastest lap of the session within the driver's own class.</summary>
    public required bool IsSessionFastestLap { get; init; }
    public string ClassColor { get; init; } = "#FFFFFF";
    public int CarClassID { get; init; }
    public string CarClassName { get; init; } = "";

    /// <summary>Only Relative sets this; the row template tints lapped cars blue and lapping cars red.</summary>
    public LapRelation LapRelation { get; init; }

    /// <summary>Most recent completed pit stop this session; null until the car has made one.</summary>
    public PitStop? LastPitStop { get; init; }

    /// <summary>The tyre the car is on; null when iRacing doesn't say.</summary>
    public TireCompound? TireCompound { get; init; }

    public bool HasTireCompound => TireCompound is not null;

    public string TireCompoundLetter => TireCompound?.Letter ?? "";

    public string TireCompoundColor => TireCompound?.Color ?? "#8B95A3";

    /// <summary>The car's make, or the placeholder for one the app doesn't know.</summary>
    public CarBrand? CarBrand { get; init; }

    public string CarBrandLogo => CarBrand?.Logo ?? "";

    public string CarBrandMonogram => CarBrand?.Monogram ?? "";

    /// <summary>The flag the driver picked on their iRacing profile, by name ("Spain").</summary>
    public string FlairName { get; init; } = "";

    /// <summary>What the GAP column shows. The one thing the two tables genuinely disagree on:
    /// Standings measures to the class leader, Relative to the player.</summary>
    public abstract string GapDisplay { get; }

    /// <summary>The position that actually means something to the driver. In multiclass that's the
    /// standing within their own class — overall position mixes categories that never race each
    /// other, so a GT3 leader reading "20" tells them nothing. Single-class sessions have only one
    /// position, and the two are the same number.</summary>
    public string PositionDisplay => RankInOwnRace > 0 ? RankInOwnRace.ToString(CultureInfo.InvariantCulture) : "—";

    protected int RankInOwnRace => IsMultiClass ? ClassPosition : Position;

    /// <summary>The colour of the row's class mark; empty with a single class, which needs none.</summary>
    public string ClassMarkColor => IsMultiClass ? ClassColor : "";

    public string CarNumberDisplay => string.IsNullOrWhiteSpace(CarNumber) ? "—" : CarNumber;

    /// <summary>iRacing reports -1 for a car that isn't on track and has nothing scored, which is
    /// "no laps", not minus one lap. Shown as a dash like every other unknown value.</summary>
    public string LapDisplay => CurrentLap >= 0 ? Loc.F("table.lapsValue", CurrentLap) : "—";

    public string LastLapDisplay => FormatLapTime(LastLapTime);

    public PitPhase PitPhase => ShowsPitTag ? PitPhase.InLane
        : ShowsOutTag ? PitPhase.OutLap
        : LastPitStop is not null ? PitPhase.Stopped
        : PitPhase.None;

    /// <summary>The pit plate's first half: PIT, OUT, or the lap of the last stop ("L24").</summary>
    public string PitLabel => PitPhase switch
    {
        PitPhase.InLane => Loc.T("table.pit"),
        PitPhase.OutLap => Loc.T("table.out"),
        PitPhase.Stopped => $"L{LastPitStop!.Value.Lap.ToString(CultureInfo.InvariantCulture)}",
        _ => "",
    };

    /// <summary>Its second half: the time in the lane, running while the car is there, then what the
    /// stop took. Empty when there is none to tell, as for a car out of the garage: an older stop's
    /// time next to PIT or OUT would read as this one's.</summary>
    public string PitTimeDisplay => PitPhase switch
    {
        PitPhase.InLane when PitLaneSeconds is { } seconds => FormatMinutesSeconds(seconds),
        PitPhase.OutLap when IsOutLapFromStop && LastPitStop is { } stop => FormatMinutesSeconds(stop.Seconds),
        PitPhase.Stopped => FormatMinutesSeconds(LastPitStop!.Value.Seconds),
        _ => "",
    };

    public bool HasPitTime => PitTimeDisplay.Length > 0;

    private static string FormatMinutesSeconds(double seconds)
    {
        var total = (int)Math.Round(Math.Max(0, seconds));
        return string.Create(CultureInfo.InvariantCulture, $"{total / 60}:{total % 60:00}");
    }

    public string BestLapDisplay => FormatLapTime(BestLapTime);

    // Purple is reserved for the fastest lap of each class — the one lap time worth colouring.
    // Every other best lap is in the primary ink, like the gap.
    public string BestLapForeground => IsSessionFastestLap ? "#B58CFF" : "#F2F4F7";

    // Broadcast convention: green when the lap just completed is the driver's personal best, purple
    // when that personal best is also the fastest lap of their class.
    public string LastLapForeground => !IsLastLapPersonalBest
        ? "#F2F4F7"
        : IsSessionFastestLap ? "#B58CFF" : "#3DD68C";

    private bool IsLastLapPersonalBest =>
        LastLapTime > 0 && BestLapTime > 0 && Math.Abs(LastLapTime - BestLapTime) < 0.0005;

    public string IRatingDisplay => IRating > 0
        ? (IRating >= 1000 ? $"{(IRating / 1000.0).ToString("0.0", CultureInfo.InvariantCulture)}k" : IRating.ToString(CultureInfo.InvariantCulture))
        : "—";

    public string LicStringDisplay => string.IsNullOrWhiteSpace(LicString) ? "—" : LicString;

    /// <summary>The licence class alone ("A"), for the column without its points.</summary>
    public string LicClassDisplay => string.IsNullOrWhiteSpace(LicString) ? "—" : LicString.Trim().Split(' ')[0];

    // iRacing's own license-bar colors: Rookie red, D orange, C yellow, B green, A blue, Pro purple.
    // Falls back to gray for a blank/unrecognized license string rather than guessing.
    public string LicenseColor => (string.IsNullOrWhiteSpace(LicString) ? ' ' : char.ToUpperInvariant(LicString[0])) switch
    {
        'R' => "#E0413D",
        'D' => "#E08A2E",
        'C' => "#E0C93D",
        'B' => "#3DBF5C",
        'A' => "#3D7FE0",
        'P' => "#9B4DE0",
        _ => "#666666",
    };

    // Estimated points swing for the current race — StandingsBuilder's pairwise-duel approximation
    // of iRacing's undisclosed iRating formula. Direction and rough magnitude only; iRacing has
    // never published the exact constant, so this won't necessarily match the real post-race number.
    // A swing that rounds to nothing reads as a dash, not "0": practice and qualifying produce no
    // estimate at all, and "0" there looks like a computed result rather than an absent one.
    // The magnitude only: the direction is drawn as an arrow (see IRatingTrend).
    public string IRatingDeltaDisplay => HasIRatingDelta
        ? Math.Abs(RoundedIRatingDelta).ToString("0", CultureInfo.InvariantCulture)
        : "—";

    /// <summary>+1 gaining, -1 losing, 0 no estimate — picks the arrow in the iRating badge.</summary>
    public int IRatingTrend => HasIRatingDelta ? Math.Sign(RoundedIRatingDelta) : 0;

    public string IRatingDeltaForeground => !HasIRatingDelta
        ? "#8B95A3"
        : RoundedIRatingDelta > 0 ? "#3DD68C" : "#F26D6D";

    // Rounded before the zero test, so a swing of 0.4 shows a dash rather than "+0".
    private double RoundedIRatingDelta => Math.Round(IRatingDelta);

    private bool HasIRatingDelta => IRating > 0 && RoundedIRatingDelta != 0;

    /// <summary>Places made up since the start, on the same basis as the position shown (in class
    /// for multiclass); negative for places lost. 0 when there's no grid slot to compare with.</summary>
    public int PlacesGained
    {
        get
        {
            var start = IsMultiClass ? StartClassPosition : StartPosition;
            return start > 0 && RankInOwnRace > 0 ? start - RankInOwnRace : 0;
        }
    }

    public bool HasStartPosition => (IsMultiClass ? StartClassPosition : StartPosition) > 0;

    /// <summary>Blank without a grid slot; otherwise the magnitude, "0" for no change (the row
    /// template puts a dash where the arrow would be).</summary>
    public string PlacesGainedDisplay => !HasStartPosition ? ""
        : Math.Abs(PlacesGained).ToString(CultureInfo.InvariantCulture);

    /// <summary>+1 gained, -1 lost, 0 unchanged — picks the arrow, as <see cref="IRatingTrend"/> does.</summary>
    public int PlacesGainedTrend => Math.Sign(PlacesGained);

    /// <summary>The gap is the number a driver reads the table for, so it gets primary ink.</summary>
    public virtual string GapForeground => "#F2F4F7";

    private static string FormatLapTime(double seconds) =>
        seconds > 0 ? TimeSpan.FromSeconds(seconds).ToString(@"m\:ss\.fff", CultureInfo.InvariantCulture) : "—";
}
