using IRacingOverlay.Sdk;

namespace IRacingOverlay.App.ViewModels;

/// <summary>The driver-directed penalties a timing table shows on a car's row, each its own bit.</summary>
internal readonly record struct CarPenalties(bool Black, bool Meatball, bool Furled = false);

/// <summary>Why a blue flag out on the opening laps of a race was shown, or that it wasn't.</summary>
internal enum OpeningLapBlueReason
{
    /// <summary>Nothing on track accounts for it: hidden.</summary>
    Unconfirmed,
    /// <summary>A car is half a lap or more up on the player in race distance.</summary>
    Lapping,
    /// <summary>A car of a faster class is close behind on the road.</summary>
    FasterClassBehind,
}

/// <summary>What was decided about a blue flag on the opening laps, for the log: the player's
/// LapCompleted and track position, and the car that accounts for the flag, if any.</summary>
internal readonly record struct OpeningLapBlue(OpeningLapBlueReason Reason, int LapCompleted, TrackPosition? Player, int? ByCarIdx);

/// <summary>
/// Decodes iRacing's SessionFlags bitfield (irsdk_Flags) into every flag currently out. Pure
/// decoding: which of them are shown, and how, is <see cref="FlagPresenter"/>'s job. Bit values
/// match irsdk_defines.h.
/// </summary>
internal static class FlagBuilder
{
    [Flags]
    private enum IrsdkFlags : uint
    {
        Checkered = 0x00000001,
        White = 0x00000002,
        Green = 0x00000004,
        Yellow = 0x00000008,
        Red = 0x00000010,
        Blue = 0x00000020,
        Debris = 0x00000040,
        Crossed = 0x00000080,
        YellowWaving = 0x00000100,
        OneLapToGreen = 0x00000200,
        GreenHeld = 0x00000400, // the field held for the green on the pace lap; not green yet
        TenToGo = 0x00000800,
        FiveToGo = 0x00001000,
        RandomWaving = 0x00002000,
        Caution = 0x00004000,
        CautionWaving = 0x00008000,
        Black = 0x00010000,      // "Client has a black (penalty) flag" — directed at the local driver
        Disqualify = 0x00020000, // "Client has been disqualified"
        Servicible = 0x00040000, // NOT a flag — official SDK comment: "car is allowed service".
                                  // Confirmed bug source: this was once treated as the meatball flag,
                                  // so it outranked Green around rolling starts. Deliberately ignored.
        Furled = 0x00080000,
        Repair = 0x00100000,     // the meatball flag: black with an orange dot — car damage, must pit
        DqScoringInvalid = 0x00200000, // disqualified and score card voided; Disqualify is set too
        StartHidden = 0x10000000,
        StartReady = 0x20000000,
        StartSet = 0x40000000,
        StartGo = 0x80000000,
    }

    /// <param name="onOpeningLapBlue">Told what was decided each time the blue flag is out on the
    /// opening laps of a race, for the log.</param>
    public static List<ActiveFlag> Decode(
        TelemetrySnapshot telemetry,
        IracingSessionInfo? session = null,
        Action<OpeningLapBlue>? onOpeningLapBlue = null)
    {
        if (!telemetry.HasVariable(TelemetryVarNames.SessionFlags))
        {
            return [];
        }

        var raw = ReadFlagsBits(telemetry);
        if ((raw & (uint)IrsdkFlags.Blue) != 0 && OnTheOpeningLapsOfARace(telemetry, session))
        {
            var check = CheckOpeningLapBlue(telemetry, session);
            onOpeningLapBlue?.Invoke(check);
            if (check.Reason == OpeningLapBlueReason.Unconfirmed)
            {
                raw &= ~(uint)IrsdkFlags.Blue;
            }
        }

        if (InATestDrive(telemetry, session))
        {
            raw &= ~(uint)IrsdkFlags.OneLapToGreen;
        }

        return Decode(raw);
    }

    /// <summary>
    /// A test drive never goes green, yet iRacing keeps OneLapToGreen raised for the whole session
    /// (SessionFlags 0x10040200 throughout, seen in every recorded "Offline Testing" session).
    /// </summary>
    private static bool InATestDrive(TelemetrySnapshot telemetry, IracingSessionInfo? session) =>
        (CurrentSession.Entry(telemetry, session)?.SessionType ?? "").Contains("Testing", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// iRacing raises the blue flag for a second or two just after the start when nobody is coming
    /// through: seen in rallycross races, right after crossing the line on lap 1. Lap 2 is covered too
    /// because LapCompleted can't be trusted there: at Charlotte rallycross long the grid sits just
    /// past the line and the field runs backwards first, so iRacing counts a lap ~18 s in, raises
    /// blue, and takes the lap back 5 s later. Only in a race; in practice a faster car can come up
    /// behind at any time.
    ///
    /// The flag isn't dropped on these laps, only checked (<see cref="CheckOpeningLapBlue"/>): a
    /// player towed or stuck on lap 1 is lapped for real on lap 2, and a faster class can come
    /// through at any time.
    ///
    /// The car's own lap is read even while a teammate drives it: the player-only LapCompleted reads 0
    /// then, which kept this check on for whole stints of a 12 h team race.
    /// </summary>
    private static bool OnTheOpeningLapsOfARace(TelemetrySnapshot telemetry, IracingSessionInfo? session) =>
        OwnCarLap.Read(telemetry, session) is { LapCompleted: < 2 } &&
        (CurrentSession.Entry(telemetry, session)?.SessionType ?? "").Contains("Race", StringComparison.OrdinalIgnoreCase);

    /// <summary>How close behind on the road a car of a faster class has to be to account for a
    /// blue flag. The road distance is priced at the player's estimated lap, so it is rough.</summary>
    private const double FasterClassBehindWithinSeconds = 3;

    /// <summary>
    /// Whether the cars on track account for a blue flag on the opening laps: one is half a lap or
    /// more up on the player in race distance (lapping them), or one of a faster class is close
    /// behind on the road (iRacing waves blue for a faster class on the same lap too). With no
    /// positions to read it is left unconfirmed, as before the check existed.
    /// </summary>
    internal static OpeningLapBlue CheckOpeningLapBlue(TelemetrySnapshot telemetry, IracingSessionInfo? session)
    {
        var lapCompleted = OwnCarLap.Read(telemetry, session)?.LapCompleted ?? 0;
        if (session?.DriverInfo is not { } driverInfo ||
            !telemetry.HasVariable(TelemetryVarNames.CarIdxLap) ||
            !telemetry.HasVariable(TelemetryVarNames.CarIdxLapDistPct))
        {
            return new(OpeningLapBlueReason.Unconfirmed, lapCompleted, null, null);
        }

        var laps = telemetry.GetIntArray(TelemetryVarNames.CarIdxLap);
        var lapDistPct = telemetry.GetFloatArray(TelemetryVarNames.CarIdxLapDistPct);
        var onPitRoad = telemetry.HasVariable(TelemetryVarNames.CarIdxOnPitRoad)
            ? telemetry.GetBoolArray(TelemetryVarNames.CarIdxOnPitRoad)
            : null;
        var playerCarIdx = driverInfo.DriverCarIdx;
        var player = driverInfo.Drivers.FirstOrDefault(d => d.CarIdx == playerCarIdx);
        if (player is null || TrackPosition.Read(laps, lapDistPct, playerCarIdx) is not { } mine)
        {
            return new(OpeningLapBlueReason.Unconfirmed, lapCompleted, null, null);
        }

        foreach (var driver in driverInfo.Drivers)
        {
            if (driver.CarIdx == playerCarIdx || driver.IsPaceCar || driver.IsGhost ||
                TrackPosition.Read(laps, lapDistPct, driver.CarIdx) is not { } theirs)
            {
                continue;
            }

            if (mine.RaceGapTo(theirs) > 0.5)
            {
                return new(OpeningLapBlueReason.Lapping, lapCompleted, mine, driver.CarIdx);
            }

            var fasterClass = driver.CarClassID != player.CarClassID &&
                driver.CarClassEstLapTime > 0 && driver.CarClassEstLapTime < player.CarClassEstLapTime;
            var inPitLane = onPitRoad is not null && driver.CarIdx < onPitRoad.Length && onPitRoad[driver.CarIdx];
            var secondsBehind = -mine.OnTrackGapTo(theirs) * player.CarClassEstLapTime;
            if (fasterClass && !inPitLane && secondsBehind is > 0 and <= FasterClassBehindWithinSeconds)
            {
                return new(OpeningLapBlueReason.FasterClassBehind, lapCompleted, mine, driver.CarIdx);
            }
        }

        return new(OpeningLapBlueReason.Unconfirmed, lapCompleted, mine, null);
    }

    public static List<ActiveFlag> Decode(uint raw)
    {
        var bits = (IrsdkFlags)raw;
        var flags = new List<ActiveFlag>();

        if (bits.HasFlag(IrsdkFlags.DqScoringInvalid))
        {
            flags.Add(new(FlagKind.Disqualified, FlagVariant.ScoreVoided));
        }
        else if (bits.HasFlag(IrsdkFlags.Disqualify))
        {
            flags.Add(new(FlagKind.Disqualified));
        }

        AddIf(IrsdkFlags.Black, FlagKind.Black);
        AddIf(IrsdkFlags.Repair, FlagKind.Meatball);
        AddIf(IrsdkFlags.Furled, FlagKind.Furled);
        AddIf(IrsdkFlags.Red, FlagKind.Red);
        AddIf(IrsdkFlags.Checkered, FlagKind.Checkered);
        AddIf(IrsdkFlags.White, FlagKind.White);

        if (bits.HasFlag(IrsdkFlags.CautionWaving))
        {
            flags.Add(new(FlagKind.Caution, FlagVariant.Waving));
        }
        else if (bits.HasFlag(IrsdkFlags.Caution))
        {
            flags.Add(new(FlagKind.Caution));
        }

        if (bits.HasFlag(IrsdkFlags.YellowWaving))
        {
            flags.Add(new(FlagKind.Yellow, FlagVariant.Waving));
        }
        else if (bits.HasFlag(IrsdkFlags.Yellow))
        {
            flags.Add(new(FlagKind.Yellow));
        }

        AddIf(IrsdkFlags.Debris, FlagKind.Debris);
        AddIf(IrsdkFlags.Blue, FlagKind.Blue);

        // OneLapToGreen means "still on the pace lap", never "green is out" — it gets its own board
        // rather than being folded into Green, which once showed the green flag before the start.
        // iRacing raises it again with the checkered (end of a lone qualify, cool down), when no
        // green is coming.
        if (bits.HasFlag(IrsdkFlags.OneLapToGreen) && !bits.HasFlag(IrsdkFlags.Checkered))
        {
            flags.Add(new(FlagKind.OneLapToGreen));
        }

        // GreenHeld is not the green: on a rolling start it comes out with OneLapToGreen 9-18 s
        // before it (seen in every recorded start). Read as green, the green's display timer ran
        // out before the real one — no green flag at the start.
        if (bits.HasFlag(IrsdkFlags.Green) || bits.HasFlag(IrsdkFlags.StartGo))
        {
            flags.Add(new(FlagKind.Green));
        }
        else if (!bits.HasFlag(IrsdkFlags.StartHidden))
        {
            if (bits.HasFlag(IrsdkFlags.StartSet))
            {
                flags.Add(new(FlagKind.StartLights, FlagVariant.LightsSet));
            }
            else if (bits.HasFlag(IrsdkFlags.StartReady))
            {
                flags.Add(new(FlagKind.StartLights));
            }
        }

        if (bits.HasFlag(IrsdkFlags.FiveToGo))
        {
            flags.Add(new(FlagKind.FiveToGo));
        }
        else if (bits.HasFlag(IrsdkFlags.TenToGo))
        {
            flags.Add(new(FlagKind.TenToGo));
        }

        AddIf(IrsdkFlags.Crossed, FlagKind.Crossed);
        AddIf(IrsdkFlags.RandomWaving, FlagKind.RandomWaving);

        return flags;

        void AddIf(IrsdkFlags bit, FlagKind kind)
        {
            if (bits.HasFlag(bit))
            {
                flags.Add(new(kind));
            }
        }
    }

    /// <summary>
    /// Black, furled black and meatball flags per CarIdx, from CarIdxSessionFlags. The player's own
    /// SessionFlags is folded into their car, so their row is right even when the per-car array is missing.
    /// </summary>
    public static Func<int, CarPenalties> ReadCarPenalties(TelemetrySnapshot telemetry, int playerCarIdx)
    {
        var perCar = telemetry.HasVariable(TelemetryVarNames.CarIdxSessionFlags) ? ReadCarFlagsBits(telemetry) : null;
        var own = telemetry.HasVariable(TelemetryVarNames.SessionFlags) ? ReadFlagsBits(telemetry) : 0u;

        return carIdx =>
        {
            var bits = perCar is not null && carIdx >= 0 && carIdx < perCar.Length ? perCar[carIdx] : 0u;
            if (carIdx == playerCarIdx)
            {
                bits |= own;
            }

            var flags = (IrsdkFlags)bits;
            return new(flags.HasFlag(IrsdkFlags.Black), flags.HasFlag(IrsdkFlags.Repair), flags.HasFlag(IrsdkFlags.Furled));
        };
    }

    /// <summary>Decode and present with default options and no timing — what a fresh widget would
    /// show the instant these flags came out.</summary>
    public static IReadOnlyList<FlagState> Build(TelemetrySnapshot telemetry) =>
        FlagPresenter.Compose(Decode(telemetry), new FlagOptions());

    private static uint ReadFlagsBits(TelemetrySnapshot telemetry)
    {
        // SessionFlags is a genuine bitmask (multiple flags combine, powers of two), unlike
        // CarLeftRight which turned out to be mislabeled — but read defensively anyway given that
        // exact lesson, rather than assume the var-header type without a fallback.
        try
        {
            return telemetry.GetBitField(TelemetryVarNames.SessionFlags);
        }
        catch (InvalidOperationException)
        {
            return unchecked((uint)telemetry.GetInt(TelemetryVarNames.SessionFlags));
        }
    }

    private static uint[] ReadCarFlagsBits(TelemetrySnapshot telemetry)
    {
        try
        {
            return telemetry.GetBitFieldArray(TelemetryVarNames.CarIdxSessionFlags);
        }
        catch (InvalidOperationException)
        {
            return Array.ConvertAll(telemetry.GetIntArray(TelemetryVarNames.CarIdxSessionFlags), v => unchecked((uint)v));
        }
    }
}
