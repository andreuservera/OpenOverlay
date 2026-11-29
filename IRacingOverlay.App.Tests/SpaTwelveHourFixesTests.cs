using IRacingOverlay.App.ViewModels;
using IRacingOverlay.Sdk;
using IRacingOverlay.Sdk.Interop;
using IRacingOverlay.Sdk.Tests;

namespace IRacingOverlay.App.Tests;

/// <summary>
/// What went wrong in a 51-car, 12 h team race at Spa (2026-11-28): iRacing only sent the positions
/// of the ~35 cars nearest the player, and its player-only lap variables read 0 whenever the
/// teammate was driving.
/// </summary>
public class SpaTwelveHourFixesTests
{
    private const int Cars = 5;

    private static SyntheticMemoryBuilder RaceVars()
    {
        var builder = new SyntheticMemoryBuilder();
        builder.AddVar("SessionNum", IrsdkVarType.Int);
        builder.AddVar("SessionTime", IrsdkVarType.Double);
        builder.AddVar("SessionState", IrsdkVarType.Int);
        builder.AddVar("SessionTimeRemain", IrsdkVarType.Double);
        builder.AddVar("SessionTimeTotal", IrsdkVarType.Double);
        builder.AddVar("SessionLapsTotal", IrsdkVarType.Int);
        builder.AddVar("SessionLapsRemainEx", IrsdkVarType.Int);
        builder.AddVar("IsOnTrack", IrsdkVarType.Bool);
        builder.AddVar("Lap", IrsdkVarType.Int);
        builder.AddVar("LapCompleted", IrsdkVarType.Int);
        builder.AddVar("LapDistPct", IrsdkVarType.Float);
        builder.AddVar("CarIdxPosition", IrsdkVarType.Int, count: Cars);
        builder.AddVar("CarIdxLap", IrsdkVarType.Int, count: Cars);
        builder.AddVar("CarIdxLapCompleted", IrsdkVarType.Int, count: Cars);
        builder.AddVar("CarIdxLapDistPct", IrsdkVarType.Float, count: Cars);
        builder.AddVar("CarIdxTireCompound", IrsdkVarType.Int, count: Cars);
        return builder;
    }

    /// <summary>One tick. A negative race distance is a car iRacing doesn't send. The player-only
    /// variables follow car 0 while <paramref name="inCar"/>, and read 0 while a teammate drives.</summary>
    private static TelemetrySnapshot Tick(
        double[] distance,
        int[] official,
        bool inCar = true,
        double timeRemain = 20_000,
        int lapsTotal = 32767,
        int state = 4,
        int[]? tyres = null,
        double sessionTime = 1000) =>
        TestSnapshotFactory.Build(RaceVars(), w =>
        {
            w.SetInt("SessionNum", 0);
            w.SetDouble("SessionTime", sessionTime);
            w.SetInt("SessionState", state);
            w.SetDouble("SessionTimeRemain", timeRemain);
            w.SetDouble("SessionTimeTotal", 43_200);
            w.SetInt("SessionLapsTotal", lapsTotal);
            w.SetInt("SessionLapsRemainEx", 32767);
            w.SetBool("IsOnTrack", inCar);
            var own = distance[0];
            w.SetInt("Lap", inCar ? (int)Math.Floor(own) + 1 : 0);
            w.SetInt("LapCompleted", inCar ? (int)Math.Floor(own) : 0);
            w.SetFloat("LapDistPct", inCar ? (float)(own - Math.Floor(own)) : 0);
            w.SetIntArray("CarIdxPosition", official);
            w.SetIntArray("CarIdxLapCompleted", distance.Select(d => d < 0 ? -1 : (int)Math.Floor(d)).ToArray());
            w.SetIntArray("CarIdxLap", distance.Select(d => d < 0 ? -1 : (int)Math.Floor(d) + 1).ToArray());
            w.SetFloatArray("CarIdxLapDistPct", distance.Select(d => d < 0 ? -1f : (float)(d - Math.Floor(d))).ToArray());
            w.SetIntArray("CarIdxTireCompound", tyres ?? distance.Select(d => d < 0 ? -1 : 0).ToArray());
        });

    private static IracingSessionInfo Race(List<SessionResultPosition>? results = null) => new()
    {
        WeekendInfo = new WeekendInfoSection { TeamRacing = 1 },
        SessionInfo = new SessionInfoSection
        {
            Sessions = [new SessionEntry { SessionNum = 0, SessionType = "Race", SessionLaps = "unlimited", ResultsPositions = results ?? [] }],
        },
        DriverInfo = new DriverInfoSection
        {
            DriverCarIdx = 0,
            DriverTires = [new DriverTireEntry { TireIndex = 0, TireCompoundType = "Hard" }, new DriverTireEntry { TireIndex = 1, TireCompoundType = "Wet" }],
            Drivers = Enumerable.Range(0, Cars)
                .Select(i => new DriverEntry
                {
                    CarIdx = i, UserName = $"Driver {i}", CarNumber = $"{i + 20}", CarClassID = 1, CarClassEstLapTime = 136.5, IRating = 2000 + i * 100,
                })
                .ToList(),
        },
    };

    // ---- Relative position ----

    [Fact]
    public void Relative_CarsIracingDoesntSend_KeepTheirOfficialPlace()
    {
        // Officially: cars 3 and 4 lead, out of range up the road on our lap; car 1 third, us fourth,
        // car 2 fifth. Counting the unsent pair at the start of their lap put them behind us: P2.
        var official = new[] { 4, 3, 5, 1, 2 };
        var results = new List<SessionResultPosition>
        {
            new() { CarIdx = 3, Position = 1, LapsComplete = 9 },
            new() { CarIdx = 4, Position = 2, LapsComplete = 9 },
        };
        var session = Race(results);
        var snapshot = Tick([9.10, 9.50, 9.05, -1, -1], official);

        var standings = StandingsBuilder.BuildStandings(snapshot, session, new SessionBestLapTracker());
        var relative = StandingsBuilder.BuildRelative(snapshot, session, standings: standings).OfType<RelativeRow>().ToList();

        Assert.Equal(4, relative.Single(r => r.IsPlayer).Position);
        Assert.Equal(3, relative.Single(r => r.CarIdx == 1).Position);
    }

    [Fact]
    public void Relative_APassBetweenCarsOnTrack_StillShowsAtOnce()
    {
        // Car 2 has just gone by; the official order still has us ahead until the line.
        var official = new[] { 4, 3, 5, 1, 2 };
        var results = new List<SessionResultPosition>
        {
            new() { CarIdx = 3, Position = 1, LapsComplete = 9 },
            new() { CarIdx = 4, Position = 2, LapsComplete = 9 },
        };
        var session = Race(results);
        var snapshot = Tick([9.10, 9.50, 9.12, -1, -1], official);

        var standings = StandingsBuilder.BuildStandings(snapshot, session, new SessionBestLapTracker());
        var relative = StandingsBuilder.BuildRelative(snapshot, session, standings: standings).OfType<RelativeRow>().ToList();

        Assert.Equal(5, relative.Single(r => r.IsPlayer).Position);
        Assert.Equal(4, relative.Single(r => r.CarIdx == 2).Position);
    }

    // ---- Standings laps and tyres ----

    [Fact]
    public void Standings_ALeaderLastSeenOnTheGrid_CatchesUpWithItsScoredLaps()
    {
        // Seen on the grid, then out of range: the lap column held the grid's lap all race long.
        var crossings = new LineCrossingTracker();
        crossings.Update(Tick([0.02, 0.01, 0.03, 0.05, 0.04], [5, 4, 3, 2, 1], state: 3), Race());

        var results = new List<SessionResultPosition> { new() { CarIdx = 4, Position = 1, LapsComplete = 4 } };
        var session = Race(results);
        var now = Tick([3.5, 3.6, 3.4, 3.9, -1], [5, 3, 4, 2, 1], sessionTime: 1500);
        crossings.Update(now, session);

        var rows = StandingsBuilder.BuildStandings(now, session, new SessionBestLapTracker(), crossings: crossings);

        Assert.Equal(5, rows.Single(r => r.CarIdx == 4).CurrentLap); // lap 5 under way, as CarIdxLap counts
        Assert.Equal(4, rows.Single(r => r.CarIdx == 0).CurrentLap);
    }

    [Theory]
    [InlineData(false, 8)] // out of range, still racing: on the lap after its last scored one
    [InlineData(true, 7)]  // parked in the garage: no lap under way
    public void Standings_ACarNeverSeen_CountsTheLapItIsOn(bool inGarage, int expected)
    {
        // Attached mid-race: car 4 has never been sent.
        var results = new List<SessionResultPosition> { new() { CarIdx = 4, Position = 1, LapsComplete = 7 } };
        var session = Race(results);
        var now = Tick([5.5, 5.6, 5.4, 5.9, -1], [5, 3, 4, 2, 1], sessionTime: 1500);

        var rows = StandingsBuilder.BuildStandings(
            now, session, new SessionBestLapTracker(), inGarage: inGarage ? new HashSet<int> { 4 } : null);

        Assert.Equal(expected, rows.Single(r => r.CarIdx == 4).CurrentLap);
    }

    [Fact]
    public void Standings_ACarOutOfRange_KeepsTheTyreItWasLastSeenOn()
    {
        var crossings = new LineCrossingTracker();
        var session = Race([new SessionResultPosition { CarIdx = 4, Position = 1, LapsComplete = 3 }]);
        crossings.Update(Tick([3.5, 3.6, 3.4, 3.9, 3.95], [5, 3, 4, 2, 1], tyres: [0, 1, 0, 0, 1]), session);
        var now = Tick([3.6, 3.7, 3.5, 4.0, -1], [5, 3, 4, 2, 1], tyres: [0, 1, 0, 0, -1], sessionTime: 1010);
        crossings.Update(now, session);

        var rows = StandingsBuilder.BuildStandings(now, session, new SessionBestLapTracker(), crossings: crossings);

        Assert.Equal("Wet", rows.Single(r => r.CarIdx == 4).TireCompound?.Name);
    }

    // ---- iRating after the flag ----

    [Fact]
    public void IRating_HeldOnceTheFieldStartsLeavingAfterTheFlag()
    {
        var hold = new IRatingEstimateHold();
        var field = Race().DriverInfo!.Drivers;

        Assert.Equal(1.0, hold.Apply(2, afterTheFlag: false, field, new() { [0] = 1.0 })[0]);
        Assert.Equal(52.0, hold.Apply(2, afterTheFlag: true, field, new() { [0] = 52.0 })[0]); // last cars still finishing
        Assert.Equal(52.0, hold.Apply(2, afterTheFlag: true, field.Skip(1).Prepend(field[0]).Take(4), new() { [0] = 10.0 })[0]);
    }

    [Fact]
    public void IRating_ADriverChangingIRatingAfterTheFlag_HoldsTheEstimateToo()
    {
        var hold = new IRatingEstimateHold();
        var field = Race().DriverInfo!.Drivers;
        hold.Apply(2, afterTheFlag: true, field, new() { [0] = 52.0 });

        var changed = field.Select(d => d.CarIdx == 3 ? new DriverEntry { CarIdx = 3, IRating = 1500 } : d).ToList();

        Assert.Equal(52.0, hold.Apply(2, afterTheFlag: true, changed, new() { [0] = 10.0 })[0]);
    }

    // ---- Spectating the teammate ----

    [Fact]
    public void LapCounter_WhileTheTeammateDrives_ReadsTheCarsLap()
    {
        var snapshot = Tick([26.4, 27.0, 26.0, 27.5, 25.0], [3, 2, 4, 1, 5], inCar: false, lapsTotal: 302);

        var progress = SessionProgressBuilder.Build(snapshot, Race(), 0);

        Assert.Equal("27/302", progress.LapDisplay);
    }

    [Fact]
    public void LapLog_ATeammatesStint_DoesntWipeTheFuelHistory()
    {
        var log = new LapLog();
        void Sample(int lap, float fuel, double time, bool onTrack)
        {
            var builder = new SyntheticMemoryBuilder();
            builder.AddVar("SessionNum", IrsdkVarType.Int);
            builder.AddVar("Lap", IrsdkVarType.Int);
            builder.AddVar("FuelLevel", IrsdkVarType.Float);
            builder.AddVar("SessionState", IrsdkVarType.Int);
            builder.AddVar("SessionTime", IrsdkVarType.Double);
            builder.AddVar("LapDistPct", IrsdkVarType.Float);
            builder.AddVar("IsOnTrack", IrsdkVarType.Bool);
            log.Observe(TestSnapshotFactory.Build(builder, w =>
            {
                w.SetInt("SessionNum", 2);
                w.SetInt("Lap", lap);
                w.SetFloat("FuelLevel", fuel);
                w.SetInt("SessionState", 4);
                w.SetDouble("SessionTime", time);
                w.SetFloat("LapDistPct", 0.01f);
                w.SetBool("IsOnTrack", onTrack);
            }));
        }

        Sample(50, 90, 7000, onTrack: true);
        Sample(51, 86, 7143, onTrack: true);
        Sample(0, 0, 7300, onTrack: false); // out of the car: iRacing's Lap reads 0
        Sample(80, 100, 11000, onTrack: true);

        Assert.Equal([4.0], log.FuelPerLap.Select(v => Math.Round(v, 3)));
        Assert.Equal(143.0, log.RecentLapSeconds(), precision: 3);
    }

    // ---- How a timed race ends ----

    [Fact]
    public void TimedRace_TheLeadersWhiteFlagLapCounts()
    {
        // Spa: 30 s left, us 298.6 laps in at 143 s a lap, the leader at 302.9. The clock runs out
        // with us on lap 299 and the leader on lap 304; the leader's white flag comes as they finish
        // it, their chequered flag on 305, and we finish the lap we are on then: 301.
        var snapshot = Tick([298.6, 302.9, 290.0, 280.0, 270.0], [19, 1, 30, 40, 45], timeRemain: 30);

        var progress = SessionProgressBuilder.Build(snapshot, Race(), recentRacingLapSeconds: 143);

        // 298.6 + 0.21 to the clock + 1.89 of the leader's laps to their flag = 300.70.
        Assert.Equal(300.70, progress.EstimatedTotalLaps!.Value, precision: 2);
        Assert.Equal("299/~300.7", progress.LapDisplay);
    }

    [Fact]
    public void TimedRace_ALeaderOutOfRange_IsTakenAsHalfwayRound()
    {
        var results = new List<SessionResultPosition> { new() { CarIdx = 1, Position = 1, LapsComplete = 302 } };
        var snapshot = Tick([298.6, -1, 290.0, 280.0, 270.0], [19, 1, 30, 40, 45], timeRemain: 30);

        var finalLaps = new TimedRaceFinish().PlayerFinalLaps(snapshot, Race(results), lapSeconds: 143);

        Assert.Equal(301, finalLaps); // 298.6 + 0.2 to the clock + 1.5 to the leader's flag
    }

    [Fact]
    public void TimedRace_ALeaderNotSent_IsPlacedFromTheScoringTableLessItsMeasuredDelay()
    {
        // Cars 1, 3 and 4 are sent and cross the line at 101 s; the scoring table shows their laps at
        // 103 s: a 2 s delay. It shows the leader (car 2, never sent) completing lap 11 at 103 s too,
        // so the leader crossed at about 101 s.
        var official = new[] { 5, 4, 1, 3, 2 };
        static List<SessionResultPosition> Scored(int laps) =>
            [.. new[] { 1, 2, 3, 4 }.Select(car => new SessionResultPosition { CarIdx = car, Position = car == 2 ? 1 : car + 1, LapsComplete = laps })];
        var finish = new TimedRaceFinish();
        var before = Race(Scored(10));
        finish.Update(Tick([10.5, 10.9, -1, 10.95, 10.97], official, timeRemain: 1000, sessionTime: 100), before);
        finish.Update(Tick([10.51, 11.01, -1, 11.0, 11.02], official, timeRemain: 999, sessionTime: 101), before);
        var after = Race(Scored(11));
        finish.Update(Tick([10.52, 11.02, -1, 11.01, 11.03], official, timeRemain: 997, sessionTime: 103), after);

        Assert.Equal(2.0, finish.ScoredLapDelaySeconds!.Value, precision: 3);

        // 57.2 s later (0.4 of the leader's 143 s lap) with 30 s left: the leader is 0.61 into their
        // lap at zero, 1.39 laps from their flag: we are at 10.8 + 1.60. Halfway would give 12.51.
        var later = Tick([10.8, 11.4, -1, 11.4, 11.4], official, timeRemain: 30, sessionTime: 158.2);
        var atTheFlag = finish.PlayerDistanceAtTheFlag(later, after, lapSeconds: 143);

        Assert.Equal(12.40, atTheFlag!.Value, precision: 2);
    }

    [Fact]
    public void TimedRace_AfterTheClock_CountsFromTheLeadersLapAtZero()
    {
        var finish = new TimedRaceFinish();
        var session = Race();
        finish.Update(Tick([298.8, 303.0, 290, 280, 270], [19, 1, 30, 40, 45], timeRemain: 1), session);
        finish.Update(Tick([298.81, 303.1, 290, 280, 270], [19, 1, 30, 40, 45], timeRemain: 0), session);

        Assert.Equal(303, finish.LeaderLapsWhenTheClockRanOut);

        // Later: the leader halfway round lap 305 (their last), us 0.9 into lap 300.
        var later = Tick([299.9, 304.5, 291, 281, 271], [19, 1, 30, 40, 45], timeRemain: 0);

        Assert.Equal(301, finish.PlayerFinalLaps(later, session, lapSeconds: 143));
    }

    [Fact]
    public void TimedRace_TheLeadersOwnFinish_IsTheirWhiteFlagLapPlusOne()
    {
        // Leading, 0.3 into lap 100 with 60 s (half a lap) left: lap 100 ends after the clock, the
        // white flag; lap 101 is the last.
        var snapshot = Tick([99.3, 98.0, 97.0, 96.0, 95.0], [1, 2, 3, 4, 5], timeRemain: 60);

        var finalLaps = new TimedRaceFinish().PlayerFinalLaps(snapshot, Race(), lapSeconds: 120);

        Assert.Equal(101, finalLaps);
    }

    [Fact]
    public void TimedRace_ALapLimitedRace_HasNoTimedFinish()
    {
        // On the last lap of a 24-lap race iRacing's laps-remaining reads 0: still not a timed race.
        var snapshot = Tick([23.4, 23.6, 23.1, 22.9, 22.5], [2, 1, 3, 4, 5], timeRemain: 1200, lapsTotal: 24);

        Assert.Null(new TimedRaceFinish().PlayerDistanceAtTheFlag(snapshot, Race(), lapSeconds: 120));
    }

    [Fact]
    public void TimedRace_AfterTheChequeredFlag_TheLapUnderWayIsTheLast()
    {
        // Attached after the clock ran out, so no record of the leader's lap at zero: once the flag is
        // out there is no lap left to add.
        var snapshot = Tick([300.4, 305.1, 290, 280, 270], [19, 1, 30, 40, 45], timeRemain: 0, state: 5);
        var finish = new TimedRaceFinish();

        Assert.Equal(300.4, finish.PlayerDistanceAtTheFlag(snapshot, Race(), lapSeconds: 143)!.Value, precision: 3);
        Assert.Equal(301, finish.PlayerFinalLaps(snapshot, Race(), lapSeconds: 143));
    }

    [Fact]
    public void TimedRace_ACountdownBeforeTheGreen_IsNotTheClockRunningOut()
    {
        var finish = new TimedRaceFinish();
        finish.Update(Tick([0, 0, 0, 0, 0], [1, 2, 3, 4, 5], timeRemain: 2, state: 3), Race());
        finish.Update(Tick([0, 0, 0, 0, 0], [1, 2, 3, 4, 5], timeRemain: 0, state: 3), Race());

        Assert.Null(finish.LeaderLapsWhenTheClockRanOut);
    }

    [Fact]
    public void TimedRace_AReplayRewoundBeforeZero_ForgetsTheLeadersLapAtZero()
    {
        var finish = new TimedRaceFinish();
        finish.Update(Tick([298.8, 303.0, 290, 280, 270], [19, 1, 30, 40, 45], timeRemain: 1, sessionTime: 43_199), Race());
        finish.Update(Tick([298.81, 303.1, 290, 280, 270], [19, 1, 30, 40, 45], timeRemain: 0, sessionTime: 43_200), Race());
        Assert.Equal(303, finish.LeaderLapsWhenTheClockRanOut);

        finish.Update(Tick([200, 204, 190, 180, 170], [19, 1, 30, 40, 45], timeRemain: 14_000, sessionTime: 29_200), Race());

        Assert.Null(finish.LeaderLapsWhenTheClockRanOut);
    }

    [Theory]
    [InlineData(202.0, 12)] // shown 2 s (the table's delay) after a crossing 1 s before zero
    [InlineData(204.0, 11)] // a crossing 1 s after zero: the white flag, not the lap at zero
    public void TimedRace_ALeaderNotSent_CrossingJustBeforeZero_IsCountedAtZero(double shownAt, int expected)
    {
        // As in the test above, a 2 s delay measured on cars 1, 3 and 4; car 2 leads, never sent.
        var official = new[] { 5, 4, 1, 3, 2 };
        static List<SessionResultPosition> Scored(int laps, int leaderLaps) =>
            [.. new[] { 1, 2, 3, 4 }.Select(car => new SessionResultPosition
            {
                CarIdx = car, Position = car == 2 ? 1 : car + 1, LapsComplete = car == 2 ? leaderLaps : laps,
            })];
        var finish = new TimedRaceFinish();
        var before = Race(Scored(10, 10));
        finish.Update(Tick([10.5, 10.9, -1, 10.95, 10.97], official, timeRemain: 1000, sessionTime: 100), before);
        finish.Update(Tick([10.51, 11.01, -1, 11.0, 11.02], official, timeRemain: 999, sessionTime: 101), before);
        var after = Race(Scored(11, 11));
        finish.Update(Tick([10.52, 11.02, -1, 11.01, 11.03], official, timeRemain: 997, sessionTime: 103), after);

        // The clock runs out at 201 s with the table still showing the leader on 11 laps.
        finish.Update(Tick([11.3, 11.7, -1, 11.7, 11.7], official, timeRemain: 1, sessionTime: 200), after);
        finish.Update(Tick([11.31, 11.71, -1, 11.71, 11.71], official, timeRemain: 0, sessionTime: 201), after);
        Assert.Equal(11, finish.LeaderLapsWhenTheClockRanOut);

        finish.Update(Tick([11.32, 11.72, -1, 11.72, 11.72], official, timeRemain: 0, sessionTime: shownAt), Race(Scored(11, 12)));

        Assert.Equal(expected, finish.LeaderLapsWhenTheClockRanOut);
    }

    [Fact]
    public void Fuel_TimedRace_FuelsTheLapsToTheFlag()
    {
        var builder = new FuelCalculatorBuilder();
        var session = Race();
        session.DriverInfo!.DriverCarFuelMaxLtr = 110;
        var options = new FuelCalculatorOptions { MarginLaps = 0, MarginLiters = 0 };

        builder.Build(FuelTick(fuel: 20, timeRemain: 260, lap: 298), session, options);
        var state = builder.Build(FuelTick(fuel: 16, timeRemain: 117, lap: 299), session, options);

        // 298.0 laps in, 117 s left at 143 s a lap, leader halfway: 3 laps to the flag, 4 L a lap.
        Assert.Equal(3.0, state.LapsLeftInSession!.Value, precision: 3);
        Assert.Equal(12.0, state.FuelToFinishLiters, precision: 3);
    }

    [Fact]
    public void Fuel_AShortfallBiggerThanTheTank_RefuelsOnlyWhatFits()
    {
        var state = new FuelCalculatorState
        {
            LevelLiters = 20, LevelPct = 0.18, LastLapLiters = 4, AverageLiters = 4, MinLiters = 4, MaxLiters = 4,
            LapsRemainingWithFuel = 5, LapsLeftInSession = 175, FuelToFinishLiters = 700, FuelDeltaLiters = -680,
            TankCapacityLiters = 110,
        };

        Assert.Equal(90, state.RefuelLiters);
        Assert.True(state.IsShortOfFuel);
    }

    // ---- Standings gaps next to the scoring table (log only) ----

    private static StandingsRow GapRow(int carIdx, int position, double gap, int lapsDown = 0, int classId = 1) => new()
    {
        CarIdx = carIdx, Position = position, ClassPosition = position, Name = $"Driver {carIdx}", CarNumber = $"{carIdx + 20}",
        IsPlayer = carIdx == 0, OnPitRoad = false, CurrentLap = 10, LastLapTime = 143, BestLapTime = 142, IsMultiClass = false,
        IRating = 2000, LicString = "A 4.99", IRatingDelta = 0, IsSessionFastestLap = false, CarClassID = classId,
        GapToLeaderSeconds = gap, LapsDown = lapsDown,
    };

    [Fact]
    public void GapAudit_PutsEachGapBesideTheScoringTables()
    {
        // Car 3 is out of sight: we last measured it 20 s back, iRacing has it a lap down.
        var session = Race(
        [
            new() { CarIdx = 4, Position = 1, Time = 0, Lap = 0 },
            new() { CarIdx = 3, Position = 2, Time = 31.2, Lap = 1 },
            new() { CarIdx = 0, Position = 3, Time = 45.0, Lap = 1 },
        ]);
        var snapshot = Tick([9.10, -1, -1, -1, 10.2], [3, 0, 0, 2, 1]);
        var rows = new[] { GapRow(4, 1, 0), GapRow(3, 2, 20.0), GapRow(0, 3, 45.4, lapsDown: 1) };

        var gaps = new StandingsGapAudit().Due(snapshot, session, rows)!.Value;

        Assert.Equal("P1:4 0.0+0L|0.0+0L P2:3~ 20.0+0L|31.2+1L P3:0 45.4+1L|45.0+1L", gaps.Cars);
        Assert.Equal("P3:0 45.4+1L|45.0+1L", gaps.Player);
        Assert.Equal(1, gaps.Disagreeing);
    }

    [Fact]
    public void GapAudit_OnceEveryFewMinutes()
    {
        var session = Race([new() { CarIdx = 0, Position = 1 }]);
        var rows = new[] { GapRow(0, 1, 0) };
        var audit = new StandingsGapAudit();

        Assert.NotNull(audit.Due(Tick([9.1, 9, 9, 9, 9], [1, 2, 3, 4, 5], sessionTime: 1000), session, rows));
        Assert.Null(audit.Due(Tick([9.1, 9, 9, 9, 9], [1, 2, 3, 4, 5], sessionTime: 1299), session, rows));
        Assert.NotNull(audit.Due(Tick([9.1, 9, 9, 9, 9], [1, 2, 3, 4, 5], sessionTime: 1300), session, rows));
    }

    [Fact]
    public void GapAudit_AnotherClass_DoesntCountAsDisagreeing()
    {
        // Ours is to its class leader, iRacing's to the overall one: they can't be compared.
        var session = Race(
        [
            new() { CarIdx = 4, Position = 1, Time = 0 },
            new() { CarIdx = 0, Position = 2, Time = 80.0 },
        ]);
        var rows = new[] { GapRow(4, 1, 0, classId: 1), GapRow(0, 2, 0, classId: 2) };

        var gaps = new StandingsGapAudit().Due(Tick([9.1, 9, 9, 9, 9.5], [2, 0, 0, 0, 1]), session, rows)!.Value;

        Assert.Equal(0, gaps.Disagreeing);
    }

    /// <summary>The player crossing the line to start <paramref name="lap"/>.</summary>
    private static TelemetrySnapshot FuelTick(float fuel, double timeRemain, int lap)
    {
        var builder = RaceVars();
        builder.AddVar("FuelLevel", IrsdkVarType.Float);
        builder.AddVar("FuelLevelPct", IrsdkVarType.Float);
        builder.AddVar("OnPitRoad", IrsdkVarType.Bool);
        builder.AddVar("LapLastLapTime", IrsdkVarType.Float);
        var completed = lap - 1;
        const float pct = 0f;
        return TestSnapshotFactory.Build(builder, w =>
        {
            w.SetInt("SessionNum", 0);
            w.SetDouble("SessionTime", 43_200 - timeRemain);
            w.SetInt("SessionState", 4);
            w.SetDouble("SessionTimeRemain", timeRemain);
            w.SetDouble("SessionTimeTotal", 43_200);
            w.SetInt("SessionLapsTotal", 32767);
            w.SetInt("SessionLapsRemainEx", 32767);
            w.SetBool("IsOnTrack", true);
            w.SetInt("Lap", completed + 1);
            w.SetInt("LapCompleted", completed);
            w.SetFloat("LapDistPct", pct);
            w.SetFloat("FuelLevel", fuel);
            w.SetFloat("FuelLevelPct", fuel / 110f);
            w.SetFloat("LapLastLapTime", 143);
            w.SetIntArray("CarIdxPosition", [19, 0, 0, 0, 0]);
            w.SetIntArray("CarIdxLapCompleted", [completed, -1, -1, -1, -1]);
            w.SetIntArray("CarIdxLap", [completed + 1, -1, -1, -1, -1]);
            w.SetFloatArray("CarIdxLapDistPct", [pct, -1, -1, -1, -1]);
            w.SetIntArray("CarIdxTireCompound", [0, -1, -1, -1, -1]);
        });
    }
}
