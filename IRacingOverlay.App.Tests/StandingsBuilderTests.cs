using IRacingOverlay.App.ViewModels;
using IRacingOverlay.Sdk;
using IRacingOverlay.Sdk.Interop;
using IRacingOverlay.Sdk.Tests;

namespace IRacingOverlay.App.Tests;

public class StandingsBuilderTests
{
    private static SyntheticMemoryBuilder RelativeVars()
    {
        var builder = new SyntheticMemoryBuilder();
        builder.AddVar("CarIdxLap", IrsdkVarType.Int, count: 4);
        builder.AddVar("CarIdxLapDistPct", IrsdkVarType.Float, count: 4);
        builder.AddVar("CarIdxEstTime", IrsdkVarType.Float, count: 4);
        builder.AddVar("CarIdxLastLapTime", IrsdkVarType.Float, count: 4);
        builder.AddVar("CarIdxBestLapTime", IrsdkVarType.Float, count: 4);
        builder.AddVar("CarIdxOnPitRoad", IrsdkVarType.Bool, count: 4);
        return builder;
    }

    /// <summary>The real rows out of a Relative build. The builder also emits reserved placeholder
    /// slots to hold the widget's height steady, which these tests aren't about.</summary>
    private static List<RelativeRow> RelativeRows(
        TelemetrySnapshot snapshot, IracingSessionInfo session, int maxEachSide = 4, EstTimeProfile? profile = null) =>
        StandingsBuilder.BuildRelative(snapshot, session, maxEachSide, estTimeProfile: profile).OfType<RelativeRow>().ToList();

    /// <summary>The player's car: a GT3 iRacing estimates at 75.4s round this track.</summary>
    private const double OurEstLap = 75.4;

    private static DriverEntry Me() =>
        new() { CarIdx = 0, UserName = "Me", CarNumber = "7", CarID = 1, CarClassID = 1, CarClassEstLapTime = OurEstLap };

    private static DriverEntry Car(int carIdx, string name, int carId = 1, int classId = 1, double estLap = OurEstLap) =>
        new() { CarIdx = carIdx, UserName = name, CarNumber = $"{carIdx + 10}", CarID = carId, CarClassID = classId, CarClassEstLapTime = estLap };

    private static IracingSessionInfo Field(params DriverEntry[] others) => new()
    {
        DriverInfo = new DriverInfoSection { DriverCarIdx = 0, Drivers = [Me(), .. others] },
    };

    [Fact]
    public void BuildRelative_SoloSession_StillReturnsThePlayer()
    {
        var snapshot = TestSnapshotFactory.Build(RelativeVars(), w =>
        {
            w.SetIntArray("CarIdxLap", [3, 0, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.125f, 0, 0, 0]);
            w.SetFloatArray("CarIdxEstTime", [9.4f, 0, 0, 0]);
        });

        var row = Assert.Single(RelativeRows(snapshot, Field()));
        Assert.True(row.IsPlayer);
        Assert.Equal(0, row.GapSeconds);
    }

    [Theory]
    [InlineData(1, "Apex Endurance Racing", true)]
    [InlineData(0, "Alex Moreno", false)]
    public void BuildRelative_TeamEvent_NamesTheTeam_WrittenAsRegistered(int teamRacing, string expected, bool isTeam)
    {
        var snapshot = TestSnapshotFactory.Build(RelativeVars(), w =>
        {
            w.SetIntArray("CarIdxLap", [3, 0, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.125f, 0, 0, 0]);
            w.SetFloatArray("CarIdxEstTime", [9.4f, 0, 0, 0]);
        });
        var session = Field();
        session.DriverInfo!.Drivers[0].UserName = "Alex Moreno";
        session.DriverInfo.Drivers[0].TeamName = "Apex Endurance Racing";
        session.WeekendInfo = new WeekendInfoSection { TeamRacing = teamRacing };

        var row = Assert.Single(RelativeRows(snapshot, session));
        Assert.Equal(expected, row.Name);
        Assert.Equal(isTeam, row.IsTeamName);
    }

    [Fact]
    public void RowName_TeamEventWithoutATeamName_FallsBackToTheDriver()
    {
        var driver = new DriverEntry { CarIdx = 1, UserName = "Solo Driver", TeamName = "  " };

        Assert.Equal("Solo Driver", StandingsBuilder.RowName(driver, teamRacing: true));
    }

    [Fact]
    public void BuildRelative_SameCar_GapIsTheDifferenceInEstimatedTime_NotTheDistance()
    {
        // 3% of the lap apart, but through a slow corner: iRacing's estimate puts the rival 2.0s
        // behind, where 3% of an average lap would read 2.26s. The estimate is what iRacing's own
        // relative shows; the distance at an average speed drifts from it all round the lap.
        var snapshot = TestSnapshotFactory.Build(RelativeVars(), w =>
        {
            w.SetIntArray("CarIdxLap", [5, 5, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.13f, 0.10f, 0, 0]);
            w.SetFloatArray("CarIdxEstTime", [10.0f, 8.0f, 0, 0]);
        });

        var rows = RelativeRows(snapshot, Field(Car(1, "Rival")));

        Assert.Equal([0, 1], rows.Select(r => r.CarIdx));
        Assert.Equal(2.0, rows.Single(r => r.CarIdx == 1).GapSeconds, precision: 3);
    }

    [Fact]
    public void BuildRelative_CarAheadOnSameLap_ShowsNegativeGap()
    {
        var snapshot = TestSnapshotFactory.Build(RelativeVars(), w =>
        {
            w.SetIntArray("CarIdxLap", [5, 5, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.13f, 0.17f, 0, 0]);
            w.SetFloatArray("CarIdxEstTime", [10.0f, 13.0f, 0, 0]);
        });

        var rows = RelativeRows(snapshot, Field(Car(1, "Rival")));

        Assert.Equal([1, 0], rows.Select(r => r.CarIdx));
        Assert.Equal(-3.0, rows.Single(r => r.CarIdx == 1).GapSeconds, precision: 3);
    }

    [Fact]
    public void BuildRelative_FormationLap_ShowsGapsBeforeAnyoneHasALap()
    {
        // Reported live: gaps priced from measured lap times were blank through the formation lap
        // and the first racing lap. iRacing's estimate is there from the first tick.
        var snapshot = TestSnapshotFactory.Build(RelativeVars(), w =>
        {
            w.SetIntArray("CarIdxLap", [0, 0, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.40f, 0.42f, 0.37f, 0]);
            w.SetFloatArray("CarIdxEstTime", [30.0f, 31.5f, 28.2f, 0]);
        });

        var rows = RelativeRows(snapshot, Field(Car(1, "Ahead"), Car(2, "Behind")));

        Assert.Equal([1, 0, 2], rows.Select(r => r.CarIdx));
        Assert.Equal([-1.5, 0.0, 1.8], rows.Select(r => Math.Round(r.GapSeconds, 2)));
    }

    [Fact]
    public void BuildRelative_AcrossTheLine_FoldsToTheNearestHalfLap()
    {
        // We've just crossed the line (0.6s into the lap); the rival is 0.6s from crossing it.
        var snapshot = TestSnapshotFactory.Build(RelativeVars(), w =>
        {
            w.SetIntArray("CarIdxLap", [6, 5, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.008f, 0.995f, 0, 0]);
            w.SetFloatArray("CarIdxEstTime", [0.6f, 74.8f, 0, 0]);
        });

        var rows = RelativeRows(snapshot, Field(Car(1, "Rival")));

        Assert.Equal(1.2, rows.Single(r => r.CarIdx == 1).GapSeconds, precision: 3);
    }

    [Fact]
    public void BuildRelative_PracticeSession_HighLapCountDifference_DoesNotProduceMultiLapGap()
    {
        // Regression test for the reported "very large number of seconds" bug: in Practice, cars
        // don't start together, so a car dozens of laps ahead in count can still be right next to the
        // player on track. Multiplying the lap-count difference by a lap time once produced gaps of
        // thousands of seconds for cars that were genuinely side by side.
        var snapshot = TestSnapshotFactory.Build(RelativeVars(), w =>
        {
            w.SetIntArray("CarIdxLap", [2, 40, 0, 0]); // rival is 38 laps further into the session
            w.SetFloatArray("CarIdxLapDistPct", [0.16f, 0.15f, 0, 0]); // but only a second back
            w.SetFloatArray("CarIdxEstTime", [12.0f, 11.0f, 0, 0]);
            w.SetFloatArray("CarIdxLastLapTime", [92.3f, 0, 0, 0]);
        });

        var rows = RelativeRows(snapshot, Field(Car(1, "Rival")));

        Assert.Equal(1.0, rows.Single(r => r.CarIdx == 1).GapSeconds, precision: 3);
    }

    [Fact]
    public void BuildRelative_IgnoresPaceCar()
    {
        var snapshot = TestSnapshotFactory.Build(RelativeVars(), w =>
        {
            w.SetIntArray("CarIdxLap", [1, 1, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.01f, 0.2f, 0, 0]);
            w.SetFloatArray("CarIdxEstTime", [0.8f, 15f, 0, 0]);
        });

        var rows = RelativeRows(snapshot, Field(new DriverEntry { CarIdx = 1, UserName = "Pace Car", CarIsPaceCar = 1 }));

        Assert.Single(rows);
    }

    [Fact]
    public void BuildRelative_PlayerNotInTheWorld_ShowsOnlyThemselves()
    {
        // In the garage iRacing reports -1 for the player's own lap and track position: there is
        // nothing to measure anyone else against.
        var snapshot = TestSnapshotFactory.Build(RelativeVars(), w =>
        {
            w.SetIntArray("CarIdxLap", [-1, 12, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [-1f, 0.30f, 0, 0]);
            w.SetFloatArray("CarIdxEstTime", [0, 22.6f, 0, 0]);
        });

        var row = Assert.Single(RelativeRows(snapshot, Field(Car(1, "Rival"))));
        Assert.True(row.IsPlayer);
    }

    [Fact]
    public void BuildRelative_NoEstimatedLapForOurCar_LeavesTheGapBlank()
    {
        var snapshot = TestSnapshotFactory.Build(RelativeVars(), w =>
        {
            w.SetIntArray("CarIdxLap", [5, 5, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.50f, 0.48f, 0, 0]);
            w.SetFloatArray("CarIdxEstTime", [37.7f, 36.2f, 0, 0]);
        });
        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers = [new DriverEntry { CarIdx = 0, UserName = "Me" }, new DriverEntry { CarIdx = 1, UserName = "Rival" }],
            },
        };

        var rows = RelativeRows(snapshot, session);

        Assert.Equal([0, 1], rows.Select(r => r.CarIdx)); // still in its place on the road
        Assert.Equal("—", rows.Single(r => r.CarIdx == 1).GapDisplay);
    }

    [Fact]
    public void BuildRelative_OtherModel_BeforeOurCurveIsKnown_ScalesItsEstimateToOurLap()
    {
        // A GTP (65.0s estimate) 2% of the lap behind. Its estimate runs on its own clock: 31.2s,
        // which raw would put it 6.5s behind. As a share of its lap, on our 75.4s clock: 36.19s.
        var snapshot = TestSnapshotFactory.Build(RelativeVars(), w =>
        {
            w.SetIntArray("CarIdxLap", [5, 5, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.50f, 0.48f, 0, 0]);
            w.SetFloatArray("CarIdxEstTime", [37.7f, 31.2f, 0, 0]);
        });

        var rows = RelativeRows(snapshot, Field(Car(1, "GTP", carId: 2, classId: 2, estLap: 65.0)));

        Assert.Equal(1.51, rows.Single(r => r.CarIdx == 1).GapSeconds, precision: 2);
    }

    /// <summary>Our car's estimate round a lap that is anything but uniform: slow and fast sections.</summary>
    private static double OurCurve(double pct) => OurEstLap * (pct + 0.03 * Math.Sin(2 * Math.PI * pct));

    /// <summary>The curve learned the way it is live: our car driven round the lap, a tick at a time.</summary>
    private static EstTimeProfile DrivenLap(IracingSessionInfo session)
    {
        var profile = new EstTimeProfile();
        for (var pct = 0.0; pct < 1; pct += 0.004)
        {
            var at = pct;
            profile.Update(TestSnapshotFactory.Build(RelativeVars(), w =>
            {
                w.SetIntArray("CarIdxLap", [0, -1, -1, -1]);
                w.SetFloatArray("CarIdxLapDistPct", [(float)at, -1, -1, -1]);
                w.SetFloatArray("CarIdxEstTime", [(float)OurCurve(at), 0, 0, 0]);
            }), session);
        }

        return profile;
    }

    [Fact]
    public void BuildRelative_OtherModel_IsReadOnTheCurveWeHaveDriven()
    {
        // With our lap driven once, a GTP's spot is looked up on our own curve: the time our car takes
        // to get from where it is to where we are. The same separation to a car of our own model reads
        // the same — scaling the GTP's own estimate could not promise that.
        var gtp = Car(1, "GTP", carId: 2, classId: 2, estLap: 65.0);
        var session = Field(gtp, Car(2, "Same model as us"));
        var profile = DrivenLap(session);
        var snapshot = TestSnapshotFactory.Build(RelativeVars(), w =>
        {
            w.SetIntArray("CarIdxLap", [5, 5, 5, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.30f, 0.27f, 0.27f, 0]);
            w.SetFloatArray("CarIdxEstTime", [(float)OurCurve(0.30), (float)(0.27 * 65.0), (float)OurCurve(0.27), 0]);
        });

        var rows = RelativeRows(snapshot, session, profile: profile);

        var expected = OurCurve(0.30) - OurCurve(0.27);
        Assert.Equal(expected, rows.Single(r => r.CarIdx == 2).GapSeconds, precision: 3);
        Assert.Equal(expected, rows.Single(r => r.CarIdx == 1).GapSeconds, precision: 2);
    }

    [Fact]
    public void BuildRelative_CarsOfDifferentClassesBehind_StayInTrackOrder()
    {
        // Both behind us: an 80s-estimate car 3% of a lap back and a 65s one 4% back. Raw, their
        // estimates (37.6s and 29.9s against our 37.7s) would even put the slower car alongside.
        var snapshot = TestSnapshotFactory.Build(RelativeVars(), w =>
        {
            w.SetIntArray("CarIdxLap", [5, 5, 5, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.50f, 0.47f, 0.46f, 0]);
            w.SetFloatArray("CarIdxEstTime", [37.7f, 37.6f, 29.9f, 0]);
        });

        var rows = RelativeRows(snapshot, Field(
            Car(1, "Slower", carId: 3, classId: 3, estLap: 80.0),
            Car(2, "Faster", carId: 2, classId: 2, estLap: 65.0)));

        Assert.Equal([0, 1, 2], rows.Select(r => r.CarIdx));
        Assert.Equal([0.0, 2.26, 3.02], rows.Select(r => Math.Round(r.GapSeconds, 2)));
    }

    private static SyntheticMemoryBuilder RaceVars(int cars)
    {
        var builder = new SyntheticMemoryBuilder();
        builder.AddVar("SessionNum", IrsdkVarType.Int);
        builder.AddVar("SessionTime", IrsdkVarType.Double);
        builder.AddVar("SessionState", IrsdkVarType.Int);
        builder.AddVar("CarIdxPosition", IrsdkVarType.Int, count: cars);
        builder.AddVar("CarIdxLap", IrsdkVarType.Int, count: cars);
        builder.AddVar("CarIdxLapCompleted", IrsdkVarType.Int, count: cars);
        builder.AddVar("CarIdxLapDistPct", IrsdkVarType.Float, count: cars);
        builder.AddVar("CarIdxOnPitRoad", IrsdkVarType.Bool, count: cars);
        return builder;
    }

    private static IracingSessionInfo RaceSession(params DriverEntry[] drivers) => new()
    {
        SessionInfo = new SessionInfoSection { Sessions = [new SessionEntry { SessionNum = 0, SessionType = "Race" }] },
        DriverInfo = new DriverInfoSection { DriverCarIdx = 0, Drivers = drivers.ToList() },
    };

    private static IracingSessionInfo LeaderAndRival() => RaceSession(
        new DriverEntry { CarIdx = 0, UserName = "Leader", CarNumber = "1", CarClassID = 1 },
        new DriverEntry { CarIdx = 1, UserName = "Rival", CarNumber = "2", CarClassID = 1 });

    /// <summary>
    /// A race run tick by tick, the way the overlay sees one: each car's race distance (laps completed
    /// plus the fraction of the next) at each moment, with the line-crossing timing watching every
    /// tick. Ticks come a little over 10 Hz and never land on the line, as live.
    /// </summary>
    private sealed class Race(IracingSessionInfo session, int cars)
    {
        public LineCrossingTracker Crossings { get; } = new();

        public TelemetrySnapshot Latest { get; private set; } = null!;

        /// <summary>irsdk_SessionState: 4 racing, 5 chequered.</summary>
        public int State { get; set; } = 4;

        public Race Drive(double from, double to, Func<double, double[]> distanceAt, int[]? official = null, bool[]? onPitRoad = null)
        {
            for (var time = from; time <= to; time += 0.097)
            {
                Tick(time, distanceAt(time), official, onPitRoad);
            }

            return this;
        }

        public Race Tick(double time, double[] distance, int[]? official = null, bool[]? onPitRoad = null)
        {
            Latest = TestSnapshotFactory.Build(RaceVars(cars), w =>
            {
                w.SetInt("SessionNum", 0);
                w.SetDouble("SessionTime", time);
                w.SetInt("SessionState", State);
                w.SetIntArray("CarIdxPosition", official ?? new int[cars]);
                // A negative distance is a car out of the world: towed, in the garage, disconnected.
                w.SetIntArray("CarIdxLapCompleted", distance.Select(d => d < 0 ? -1 : (int)Math.Floor(d)).ToArray());
                w.SetIntArray("CarIdxLap", distance.Select(d => d < 0 ? -1 : (int)Math.Floor(d) + 1).ToArray());
                w.SetFloatArray("CarIdxLapDistPct", distance.Select(d => d < 0 ? -1f : (float)(d - Math.Floor(d))).ToArray());
                w.SetBoolArray("CarIdxOnPitRoad", onPitRoad ?? new bool[cars]);
            });
            Crossings.Update(Latest, session);
            return this;
        }

        public Dictionary<int, StandingsRow> Standings() =>
            StandingsBuilder.BuildStandings(Latest, session, new SessionBestLapTracker(), crossings: Crossings)
                .ToDictionary(r => r.CarIdx);

        public List<int> Order() =>
            StandingsBuilder.BuildStandings(Latest, session, new SessionBestLapTracker(), crossings: Crossings)
                .Select(r => r.CarIdx).ToList();
    }

    private static SyntheticMemoryBuilder StandingsVars(int carCount = 4)
    {
        var builder = new SyntheticMemoryBuilder();
        builder.AddVar("CarIdxPosition", IrsdkVarType.Int, count: carCount);
        builder.AddVar("CarIdxClassPosition", IrsdkVarType.Int, count: carCount);
        builder.AddVar("CarIdxLap", IrsdkVarType.Int, count: carCount);
        builder.AddVar("CarIdxLapDistPct", IrsdkVarType.Float, count: carCount);
        builder.AddVar("CarIdxF2Time", IrsdkVarType.Float, count: carCount);
        builder.AddVar("CarIdxLastLapTime", IrsdkVarType.Float, count: carCount);
        builder.AddVar("CarIdxBestLapTime", IrsdkVarType.Float, count: carCount);
        builder.AddVar("CarIdxOnPitRoad", IrsdkVarType.Bool, count: carCount);
        return builder;
    }

    [Fact]
    public void BuildStandings_NoOfficialPosition_FallsBackToTrackPositionAndStillShowsPlayer()
    {
        // Mirrors a solo/offline Test session: CarIdxPosition exists in the var table but is never
        // populated (stays 0), which is exactly what iRacing does for non-scored sessions.
        var builder = StandingsVars();
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxPosition", [0, 0, 0, 0]);
            w.SetIntArray("CarIdxLap", [3, 0, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.125f, 0, 0, 0]);
        });

        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers = [new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7" }],
            },
        };

        var rows = StandingsBuilder.BuildStandings(snapshot, session);

        var row = Assert.Single(rows);
        Assert.True(row.IsPlayer);
        Assert.Equal(1, row.Position);
    }

    [Fact]
    public void BuildStandings_GhostAiWithAssignedPositionButNeverStarted_IsExcluded()
    {
        // Regression test for what live testing surfaced: a solo Test session's placeholder AI
        // roster all sat at CarIdxLap == -1 (iRacing's "never left the garage" sentinel) but still
        // carried an assigned CarIdxPosition, which let them slip through as "eligible" and show up
        // as a full grid of cars all tied on an identical, meaningless gap to the actual player.
        var builder = StandingsVars();
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxPosition", [1, 2, 3, 0]);
            w.SetIntArray("CarIdxLap", [5, -1, -1, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.125f, 0, 0, 0]);
        });

        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers =
                [
                    new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7" },
                    new DriverEntry { CarIdx = 1, UserName = "Ghost1", CarNumber = "9" },
                    new DriverEntry { CarIdx = 2, UserName = "Ghost2", CarNumber = "11" },
                ],
            },
        };

        var rows = StandingsBuilder.BuildStandings(snapshot, session);

        var row = Assert.Single(rows);
        Assert.True(row.IsPlayer);
    }

    [Fact]
    public void BuildStandings_NoOfficialPosition_RanksByLapsThenWhoCompletedTheLatestOneFirst()
    {
        // An unscored session: iRacing assigns no positions, so the classification is timed by hand
        // the same way. The rival completed lap 1 half a second before us; we're further round lap 2
        // now, and that changes nothing until the line.
        var race = new Race(LeaderAndRival(), cars: 2)
            .Drive(95.03, 101, t => [(t - 0.5) / 100, t / 100])
            .Drive(101.01, 150, t => [1.005 + (t - 101) / 80, 1.01 + (t - 101) / 100]);

        Assert.Equal([1, 0], race.Order());
    }

    [Fact]
    public void BuildStandings_MultipleClasses_FlagsMultiClassAndTracksClassPosition()
    {
        // Each car is alone in its class, so each leads it; overall, car 0 is first.
        var builder = StandingsVars();
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxLap", [5, 5, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.2f, 0.15f, 0, 0]);
            w.SetFloatArray("CarIdxBestLapTime", [90.0f, 95.0f, 0, 0]);
        });

        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers =
                [
                    new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7", CarClassID = 100 },
                    new DriverEntry { CarIdx = 1, UserName = "Other Class", CarNumber = "9", CarClassID = 200 },
                ],
            },
        };

        var rows = StandingsBuilder.BuildStandings(snapshot, session);

        Assert.All(rows, r => Assert.True(r.IsMultiClass));
        var leader = rows.Single(r => r.CarIdx == 0);
        Assert.Equal("1", leader.PositionDisplay);
    }

    [Fact]
    public void BuildStandings_MultipleClasses_EstimatesIRatingWithinEachClassOnly()
    {
        // Overall: faster-class car 1, then Me, then car 2 of my class. Equal ratings, so leading my
        // class is a duel won at even odds (200 / 2 cars * 0.5 = +50, and the fudge factor nudges
        // last place to -49); the faster car ahead doesn't count.
        var builder = StandingsVars();
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxLap", [5, 6, 5, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.5f, 0.5f, 0.4f, 0]);
        });

        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers =
                [
                    new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7", CarClassID = 200, IRating = 2000 },
                    new DriverEntry { CarIdx = 1, UserName = "Faster Class", CarNumber = "1", CarClassID = 100, IRating = 2000 },
                    new DriverEntry { CarIdx = 2, UserName = "Class Rival", CarNumber = "9", CarClassID = 200, IRating = 2000 },
                ],
            },
        };

        var rows = StandingsBuilder.BuildStandings(snapshot, session);

        Assert.Equal([1, 0, 2], rows.Select(r => r.CarIdx));
        Assert.Equal(50, rows.Single(r => r.CarIdx == 0).IRatingDelta, precision: 6);
        Assert.Equal(-49, rows.Single(r => r.CarIdx == 2).IRatingDelta, precision: 6);
        Assert.Equal(0, rows.Single(r => r.CarIdx == 1).IRatingDelta);
    }

    [Fact]
    public void BuildStandings_EntrantsWhoLeftWithoutALap_StillCountLastInTheIRatingEstimate()
    {
        // Watkins Glen (2026-12-21), the 22 GT3s: iRating before and iRacing's official change, in
        // finishing order. The last two disconnected without completing a lap, so they are out of the
        // table; left out of the estimate too, P18 (the player) read -44 for -29.
        (int IRating, int Official)[] field =
        [
            (9857, 18), (8092, 26), (5982, 49), (7700, 13), (4350, 63), (6348, 15), (6550, 2), (4832, 25),
            (4464, 24), (3267, 42), (4749, 1), (3207, 25), (3224, 16), (2986, 12), (4998, -41), (2926, -4),
            (2790, -10), (3209, -29), (3585, -46), (2862, -39), (3743, -73), (4593, -89),
        ];
        const int classified = 20;
        var snapshot = TestSnapshotFactory.Build(StandingsVars(carCount: field.Length), w =>
        {
            w.SetIntArray("CarIdxLap", [.. Enumerable.Range(0, field.Length).Select(i => i < classified ? 40 - i : -1)]);
            w.SetFloatArray("CarIdxLapDistPct", [.. Enumerable.Range(0, field.Length).Select(i => i < classified ? 0.5f : -1f)]);
        });
        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 17,
                Drivers = [.. field.Select((d, i) => new DriverEntry
                {
                    CarIdx = i, UserName = $"Driver {i}", CarNumber = $"{i}", CarClassID = 1, IRating = d.IRating,
                })],
            },
        };

        var rows = StandingsBuilder.BuildStandings(snapshot, session);

        Assert.Equal(Enumerable.Range(0, classified), rows.Select(r => r.CarIdx));
        Assert.All(rows, row => Assert.InRange(row.IRatingDelta - field[row.CarIdx].Official, -1, 1));
    }

    [Fact]
    public void BuildStandings_GhostPlayer_ListedUnranked_AndOutOfTheIRatingDuels()
    {
        // Joined as a spectator and driving as a ghost, running ahead of the whole field: the real
        // race still has its own P1 and P2, and their iRating swing is as if the ghost weren't there.
        var builder = StandingsVars();
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxPosition", [0, 1, 2, 0]);
            w.SetIntArray("CarIdxLap", [6, 5, 5, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.5f, 0.5f, 0.4f, 0]);
        });

        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers =
                [
                    new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7", IRating = 4000, IsSpectator = 1 },
                    new DriverEntry { CarIdx = 1, UserName = "Leader", CarNumber = "1", IRating = 2000 },
                    new DriverEntry { CarIdx = 2, UserName = "Second", CarNumber = "2", IRating = 2000 },
                ],
            },
        };

        var rows = StandingsBuilder.BuildStandings(snapshot, session);

        Assert.Equal([1, 2, 0], rows.Select(r => r.CarIdx));
        Assert.Equal([1, 2], rows.Take(2).Select(r => r.Position));
        var me = rows[2];
        Assert.True(me.IsPlayer);
        Assert.True(me.IsGhost);
        Assert.Equal("—", me.PositionDisplay);
        Assert.Equal("—", me.GapDisplay);
        Assert.Equal(0, me.IRatingDelta);
        Assert.Equal(50, rows[0].IRatingDelta, precision: 6);
        Assert.Equal(-49, rows[1].IRatingDelta, precision: 6);
    }

    [Fact]
    public void BuildStandings_GhostPlayerInPractice_ListedAfterTheField_Unranked()
    {
        var builder = StandingsVars();
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxLap", [3, 3, 3, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.2f, 0.3f, 0.4f, 0]);
            w.SetFloatArray("CarIdxBestLapTime", [88.0f, 90.0f, 91.0f, 0]);
        });

        var driverInfo = new DriverInfoSection
        {
            DriverCarIdx = 0,
            Drivers =
            [
                new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7", IsSpectator = 1 },
                new DriverEntry { CarIdx = 1, UserName = "Fastest", CarNumber = "1" },
                new DriverEntry { CarIdx = 2, UserName = "Slower", CarNumber = "2" },
            ],
        };

        var rows = StandingsBuilder.BuildStandings(snapshot, PracticeSession(driverInfo));

        Assert.Equal([1, 2, 0], rows.Select(r => r.CarIdx));
        Assert.Equal([1, 2, 0], rows.Select(r => r.Position));
        Assert.True(rows[0].IsSessionFastestLap);
        Assert.False(rows[2].IsSessionFastestLap);
    }

    [Fact]
    public void BuildRelative_GhostPlayer_HasNoPosition_AndTakesNoneFromTheField()
    {
        var snapshot = TestSnapshotFactory.Build(RelativeVars(), w =>
        {
            w.SetIntArray("CarIdxLap", [5, 5, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.13f, 0.10f, 0, 0]);
            w.SetFloatArray("CarIdxEstTime", [10.0f, 8.0f, 0, 0]);
        });

        var ghost = Me();
        ghost.IsSpectator = 1;
        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection { DriverCarIdx = 0, Drivers = [ghost, Car(1, "Rival")] },
        };

        var rows = RelativeRows(snapshot, session);

        Assert.Equal([0, 1], rows.Select(r => r.CarIdx));
        Assert.Equal("—", rows[0].PositionDisplay);
        Assert.Equal(0, rows[0].IRatingDelta);
        Assert.Equal(2.0, rows[1].GapSeconds, precision: 3);
    }

    [Fact]
    public void BuildRelative_CameraOnAnotherCar_CentresOnThatCar()
    {
        // Spectating car 2: the table reads as if sitting in it — it is the highlighted row, and the
        // gaps are to it.
        var builder = RelativeVars();
        builder.AddVar("CamCarIdx", IrsdkVarType.Int);
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetInt("CamCarIdx", 2);
            w.SetIntArray("CarIdxLap", [5, 5, 5, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.50f, 0.13f, 0.10f, 0]);
            w.SetFloatArray("CarIdxEstTime", [37.7f, 10.0f, 8.0f, 0]);
        });

        var rows = RelativeRows(snapshot, Field(Car(1, "Ahead"), Car(2, "Watched")));

        var watched = Assert.Single(rows, r => r.IsPlayer);
        Assert.Equal(2, watched.CarIdx);
        Assert.Equal(0, watched.GapSeconds);
        Assert.Equal(-2.0, rows.Single(r => r.CarIdx == 1).GapSeconds, precision: 3);
    }

    [Fact]
    public void BuildStandings_CameraOnAnotherCar_HighlightsThatCar_ButCameraOnThePaceCarDoesNot()
    {
        var builder = StandingsVars();
        builder.AddVar("CamCarIdx", IrsdkVarType.Int);
        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers =
                [
                    new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7" },
                    new DriverEntry { CarIdx = 1, UserName = "Watched", CarNumber = "1" },
                    new DriverEntry { CarIdx = 2, UserName = "Pace Car", CarIsPaceCar = 1 },
                ],
            },
        };

        List<StandingsRow> WithCameraOn(int carIdx) => StandingsBuilder.BuildStandings(
            TestSnapshotFactory.Build(builder, w =>
            {
                w.SetInt("CamCarIdx", carIdx);
                w.SetIntArray("CarIdxPosition", [2, 1, 0, 0]);
                w.SetIntArray("CarIdxLap", [5, 5, 5, 0]);
                w.SetFloatArray("CarIdxLapDistPct", [0.4f, 0.5f, 0.6f, 0]);
            }),
            session);

        Assert.Equal(1, Assert.Single(WithCameraOn(1), r => r.IsPlayer).CarIdx);
        Assert.Equal(0, Assert.Single(WithCameraOn(2), r => r.IsPlayer).CarIdx);
    }

    [Fact]
    public void ComputeStrengthOfField_LeavesOutAGhost()
    {
        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers =
                [
                    new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7", IRating = 9000, IsSpectator = 1 },
                    new DriverEntry { CarIdx = 1, UserName = "A", CarNumber = "1", IRating = 2500 },
                    new DriverEntry { CarIdx = 2, UserName = "B", CarNumber = "2", IRating = 2500 },
                ],
            },
        };

        Assert.Equal(2500, StandingsBuilder.ComputeStrengthOfField(session), precision: 3);
    }

    [Fact]
    public void BuildStandings_ClassShortNameBlank_NeverFallsBackToTheCarName()
    {
        // Fixed/spec series leave CarClassShortName blank. The class header then reads "CLASS n"
        // rather than the car: the table names categories, not cars.
        var builder = StandingsVars();
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxLap", [5, 5]);
            w.SetFloatArray("CarIdxLapDistPct", [0.2f, 0.15f]);
        });

        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers =
                [
                    new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7", CarClassID = 100, CarClassShortName = "", CarScreenNameShort = "Porsche Cup" },
                    new DriverEntry { CarIdx = 1, UserName = "GT3 Driver", CarNumber = "9", CarClassID = 200, CarClassShortName = "GT3", CarScreenNameShort = "911 GT3 R" },
                ],
            },
        };

        var rows = StandingsBuilder.BuildStandings(snapshot, session);

        Assert.Equal("", rows.Single(r => r.CarIdx == 0).CarClassName);
        Assert.Equal("GT3", rows.Single(r => r.CarIdx == 1).CarClassName);
    }

    [Fact]
    public void BuildStandings_SingleClass_PositionDisplayIsPlainNumber()
    {
        var builder = StandingsVars();
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxLap", [5, 5, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.2f, 0.15f, 0, 0]);
        });

        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers =
                [
                    new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7", CarClassID = 100 },
                    new DriverEntry { CarIdx = 1, UserName = "Rival", CarNumber = "9", CarClassID = 100 },
                ],
            },
        };

        var rows = StandingsBuilder.BuildStandings(snapshot, session);

        var leader = rows.Single(r => r.CarIdx == 0);
        Assert.Equal("1", leader.PositionDisplay);
    }

    [Fact]
    public void BuildStandings_InARace_HoldsPositionsAndGapsUntilEachCarCrossesTheLine()
    {
        // Lap 1: the leader on 100s laps, the rival 1.5s behind it.
        var race = new Race(LeaderAndRival(), cars: 2)
            .Drive(95.03, 102, t => [t / 100, (t - 1.5) / 100], official: [1, 2]);
        Assert.Equal([0, 1], race.Order());
        Assert.Equal("+1.5", race.Standings()[1].GapDisplay);

        // Mid-lap 2 the rival goes by on the road. Nothing moves: iRacing's order and the gap at the
        // line both hold until the next crossing.
        race.Drive(150.01, 160, t => [1.5 + (t - 150) / 120, 1.485 + (t - 150) / 80], official: [1, 2]);
        Assert.Equal([0, 1], race.Order());
        Assert.Equal("+1.5", race.Standings()[1].GapDisplay);

        // The rival completes lap 2 first, 0.8s clear, and the table turns over at the line.
        race.Drive(190.03, 197, t => [2 + (t - 195.8) / 100, 2 + (t - 195.0) / 100], official: [2, 1]);
        Assert.Equal([1, 0], race.Order());
        Assert.Equal("Leader", race.Standings()[1].GapDisplay);
        Assert.Equal("+0.8", race.Standings()[0].GapDisplay);
    }

    [Fact]
    public void BuildStandings_AfterTheChequeredFlag_FinishedCarsKeepTheirPlaceWhenTheyLeave()
    {
        // Three cars 1s apart on 100s laps; the leader takes the flag completing lap 2 at 200s.
        var session = RaceSession(
            new DriverEntry { CarIdx = 0, UserName = "Player", CarNumber = "1", CarClassID = 1, IRating = 2000 },
            new DriverEntry { CarIdx = 1, UserName = "Second", CarNumber = "2", CarClassID = 1, IRating = 2000 },
            new DriverEntry { CarIdx = 2, UserName = "Third", CarNumber = "3", CarClassID = 1, IRating = 2000 });
        session.DriverInfo!.DriverCarIdx = 2;
        var race = new Race(session, cars: 3)
            .Drive(150.01, 199.9, t => [t / 100, (t - 1) / 100, (t - 2) / 100], official: [1, 2, 3]);
        race.State = 5;
        race.Drive(200.01, 205, t => [t / 100, (t - 1) / 100, (t - 2) / 100], official: [1, 2, 3]);
        var atTheFlag = race.Standings();

        // The winner and second head straight for the garage; iRacing stops placing them and moves
        // the third car up.
        race.Tick(210, [-1, -1, 2.08], official: [0, 0, 1]);

        var rows = race.Standings();
        Assert.Equal([0, 1, 2], race.Order());
        Assert.Equal([1, 2, 3], rows.Values.OrderBy(r => r.CarIdx).Select(r => r.Position));
        Assert.Equal(atTheFlag[2].IRatingDelta, rows[2].IRatingDelta);
    }

    [Fact]
    public void BuildStandings_AfterTheChequeredFlag_MarksEachCarFinishedAsItCrossesTheLine()
    {
        // Three cars 1s apart on 100s laps; the leader takes the flag completing lap 2 at 200s.
        var session = RaceSession(
            new DriverEntry { CarIdx = 0, UserName = "Player", CarNumber = "1", CarClassID = 1 },
            new DriverEntry { CarIdx = 1, UserName = "Second", CarNumber = "2", CarClassID = 1 },
            new DriverEntry { CarIdx = 2, UserName = "Third", CarNumber = "3", CarClassID = 1 });
        var race = new Race(session, cars: 3)
            .Drive(150.01, 199.9, t => [t / 100, (t - 1) / 100, (t - 2) / 100], official: [1, 2, 3]);
        Assert.DoesNotContain(race.Standings().Values, r => r.HasFinished);

        race.State = 5;
        race.Drive(200.01, 200.5, t => [t / 100, (t - 1) / 100, (t - 2) / 100], official: [1, 2, 3]);
        Assert.Equal([0], race.Standings().Values.Where(r => r.HasFinished).Select(r => r.CarIdx));

        race.Drive(200.51, 205, t => [t / 100, (t - 1) / 100, (t - 2) / 100], official: [1, 2, 3]);
        Assert.All(race.Standings().Values, r => Assert.True(r.HasFinished));
    }

    [Fact]
    public void BuildRelative_FinishedCars_CarryTheFlagFromTheStandings()
    {
        var snapshot = TestSnapshotFactory.Build(RelativeVars(), w =>
        {
            w.SetIntArray("CarIdxLap", [3, 3, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.125f, 0.2f, 0, 0]);
            w.SetFloatArray("CarIdxEstTime", [9.4f, 15f, 0, 0]);
        });
        var session = Field(Car(1, "Ahead"));
        StandingsRow Ranked(int carIdx, bool finished) => new()
        {
            CarIdx = carIdx, Position = carIdx + 1, ClassPosition = carIdx + 1, Name = "", CarNumber = "", IsPlayer = carIdx == 0,
            OnPitRoad = false, HasFinished = finished, CurrentLap = 3, LastLapTime = 0, BestLapTime = 0,
            IsSessionFastestLap = false, IsMultiClass = false, IRating = 0, LicString = "", IRatingDelta = 0, GapToLeaderSeconds = 0,
        };

        var rows = StandingsBuilder.BuildRelative(snapshot, session, 4, standings: [Ranked(0, false), Ranked(1, true)])
            .OfType<RelativeRow>().ToList();

        Assert.True(rows.Single(r => r.CarIdx == 1).HasFinished);
        Assert.False(rows.Single(r => r.CarIdx == 0).HasFinished);
    }

    [Fact]
    public void FinishedCar_ShowsOnlyTheChequeredFlag()
    {
        var row = new StandingsRow
        {
            CarIdx = 0, Position = 1, ClassPosition = 1, Name = "A", CarNumber = "1", IsPlayer = false,
            OnPitRoad = true, IsOutLap = false, HasFinished = true, HasFurledFlag = true, CurrentLap = 20, LastLapTime = 0,
            BestLapTime = 0, IsSessionFastestLap = false, IsMultiClass = false, IRating = 0, LicString = "",
            IRatingDelta = 0, GapToLeaderSeconds = 0,
        };

        Assert.False(row.ShowsPitTag);
        Assert.False(row.ShowsOutTag);
        Assert.True(row.HasPenaltyFlag);
        Assert.False(row.ShowsPenaltyTag);
    }

    [Fact]
    public void BuildStandings_FinishAwayFromTheLapLine_TakesThePlaceLostOnTheLastLap()
    {
        // Rallycross: the finish is three quarters round the lap, so the flag comes out with every
        // car still on the lap it is finishing, and iRacing re-places them only as they reach the
        // lap line after it. The player led at the last crossing and was passed on the last lap.
        var session = LeaderAndRival();
        var race = new Race(session, cars: 2)
            .Drive(560.01, 574.9, t => [(t - 1) / 100, t / 100], official: [1, 2]);
        race.State = 5;
        race.Drive(575.01, 600.9, t => [(t - 1) / 100, t / 100], official: [1, 2])
            .Drive(601.01, 606, t => [(t - 1) / 100, t / 100], official: [2, 1])
            .Tick(610, [-1, -1], official: [0, 0]);

        Assert.Equal([1, 0], race.Order());
    }

    [Fact]
    public void BuildStandings_BeforeTheGreen_FollowsTheGrid()
    {
        // On the pace laps nobody has an official position yet, and the lap count flips between -1
        // and 0 as cars cross the line: the polesitter (the player) still shows P1.
        var builder = RaceVars(cars: 3);
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetInt("SessionNum", 0);
            w.SetInt("SessionState", 3);
            w.SetIntArray("CarIdxPosition", [0, 0, 0]);
            w.SetIntArray("CarIdxLap", [0, 1, 1]);
            w.SetIntArray("CarIdxLapCompleted", [-1, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.98f, 0.01f, 0.02f]);
        });
        var session = RaceSession(
            new DriverEntry { CarIdx = 0, UserName = "Pole", CarNumber = "1", CarClassID = 1 },
            new DriverEntry { CarIdx = 1, UserName = "Third", CarNumber = "2", CarClassID = 1 },
            new DriverEntry { CarIdx = 2, UserName = "Second", CarNumber = "3", CarClassID = 1 });
        session.QualifyResultsInfo = new QualifyResultsInfoSection
        {
            Results =
            [
                new QualifyResult { Position = 0, ClassPosition = 0, CarIdx = 0 },
                new QualifyResult { Position = 1, ClassPosition = 1, CarIdx = 2 },
                new QualifyResult { Position = 2, ClassPosition = 2, CarIdx = 1 },
            ],
        };

        var rows = StandingsBuilder.BuildStandings(snapshot, session, new SessionBestLapTracker());

        Assert.Equal([0, 2, 1], rows.Select(r => r.CarIdx));
    }

    /// <summary>A race after qualifying, before the green: four cars on the grid, car 3 a late entry
    /// with no grid slot. Cars 0 and 2 are still in the garage (CarIdxLap -1).</summary>
    private static (TelemetrySnapshot Snapshot, IracingSessionInfo Session) DriversGettingIn(int sessionState, int[] laps, float[] pcts, int[] official)
    {
        var builder = RaceVars(cars: 5);
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetInt("SessionNum", 0);
            w.SetInt("SessionState", sessionState);
            w.SetIntArray("CarIdxPosition", official);
            w.SetIntArray("CarIdxLap", laps);
            w.SetIntArray("CarIdxLapCompleted", laps.Select(l => l < 0 ? -1 : 0).ToArray());
            w.SetFloatArray("CarIdxLapDistPct", pcts);
        });
        var session = RaceSession(
            new DriverEntry { CarIdx = 0, UserName = "Pole", CarNumber = "1", CarClassID = 1 },
            new DriverEntry { CarIdx = 1, UserName = "Fourth", CarNumber = "2", CarClassID = 1 },
            new DriverEntry { CarIdx = 2, UserName = "Second", CarNumber = "3", CarClassID = 1 },
            new DriverEntry { CarIdx = 3, UserName = "Late", CarNumber = "4", CarClassID = 1 },
            new DriverEntry { CarIdx = 4, UserName = "Third", CarNumber = "5", CarClassID = 1 });
        session.QualifyResultsInfo = new QualifyResultsInfoSection
        {
            Results =
            [
                new QualifyResult { Position = 0, ClassPosition = 0, CarIdx = 0 },
                new QualifyResult { Position = 1, ClassPosition = 1, CarIdx = 2 },
                new QualifyResult { Position = 2, ClassPosition = 2, CarIdx = 4 },
                new QualifyResult { Position = 3, ClassPosition = 3, CarIdx = 1 },
                new QualifyResult { Position = 4, ClassPosition = 4, CarIdx = 7 }, // never joined
            ],
        };
        return (snapshot, session);
    }

    [Fact]
    public void BuildStandings_BeforeTheGreen_ListsTheWholeGridWhileDriversGetIn()
    {
        // The player (1) is out, gridded fourth; the cars gridded first and second aren't yet. The
        // late entry (3) isn't out either, so it isn't listed.
        var (snapshot, session) = DriversGettingIn(
            sessionState: 1, laps: [-1, 0, -1, -1, 0], pcts: [-1f, 0.95f, -1f, -1f, 0.96f], official: [0, 0, 0, 0, 0]);
        session.DriverInfo!.DriverCarIdx = 1;
        PreGreenGrid? reported = null;

        var rows = StandingsBuilder.BuildStandings(snapshot, session, new SessionBestLapTracker(), onPreGreenGrid: g => reported = g);

        Assert.Equal([0, 2, 4, 1], rows.Select(r => r.CarIdx));
        Assert.Equal(4, rows.Single(r => r.IsPlayer).Position);
        Assert.Equal("—", rows[0].LapDisplay);
        Assert.Equal(new PreGreenGrid(Gridded: 5, InRoster: 4, InTheWorld: 2), reported);
        Assert.Equal(1, reported!.Value.MissingFromRoster);
    }

    [Fact]
    public void BuildStandings_AfterTheGreen_AGriddedCarThatNeverCameOutDropsOut()
    {
        var (snapshot, session) = DriversGettingIn(
            sessionState: 4, laps: [1, 1, -1, 1, 1], pcts: [0.05f, 0.02f, -1f, 0.01f, 0.04f], official: [1, 3, 0, 4, 2]);
        PreGreenGrid? reported = null;

        var rows = StandingsBuilder.BuildStandings(snapshot, session, new SessionBestLapTracker(), onPreGreenGrid: g => reported = g);

        Assert.Equal([0, 4, 1, 3], rows.Select(r => r.CarIdx));
        Assert.Null(reported);
    }

    [Fact]
    public void BuildStandings_LiveStateUpdatesBetweenCrossings()
    {
        // Pit road is live: it shows the moment the rival turns in, though its gap waits for the line.
        var race = new Race(LeaderAndRival(), cars: 2)
            .Drive(95.03, 102, t => [t / 100, (t - 1.5) / 100], official: [1, 2])
            .Tick(130, [1.30, 1.285], official: [1, 2], onPitRoad: [false, true]);

        var rival = race.Standings()[1];
        Assert.True(rival.OnPitRoad);
        Assert.Equal("+1.5", rival.GapDisplay);
    }

    [Fact]
    public void BuildStandings_LappedCar_ShowsLapsDown()
    {
        // The rival completes lap 1 at 205s, after the leader has completed lap 2.
        var race = new Race(LeaderAndRival(), cars: 2)
            .Drive(0.5, 206, t => [t / 100, t / 205], official: [1, 2]);

        var rival = race.Standings()[1];
        Assert.Equal(1, rival.LapsDown);
        Assert.Equal("+1L", rival.GapDisplay);
    }

    [Fact]
    public void BuildStandings_AttachedMidRace_GapStaysBlankUntilALapIsSeenWhole()
    {
        // Opened with the leader already past the line on lap 2: when the rival completes lap 2 at
        // 210s, the leader's own crossing of it went unseen, so there is no gap to give. From lap 3,
        // which both are seen completing, there is.
        var race = new Race(LeaderAndRival(), cars: 2)
            .Drive(205.03, 211, t => [t / 100, (t - 10) / 100], official: [1, 2]);
        Assert.Equal("—", race.Standings()[1].GapDisplay);

        race.Drive(295.03, 311, t => [t / 100, (t - 10) / 100], official: [1, 2]);
        Assert.Equal("+10.0", race.Standings()[1].GapDisplay);
    }

    [Fact]
    public void BuildStandings_IncludesIRatingAndLicenseFromDriverInfo()
    {
        var builder = StandingsVars();
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxLap", [1, 0, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.01f, 0, 0, 0]);
        });

        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers = [new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7", IRating = 3250, LicString = "A 4.32" }],
            },
        };

        var row = Assert.Single(StandingsBuilder.BuildStandings(snapshot, session));

        Assert.Equal(3250, row.IRating);
        Assert.Equal("3.3k", row.IRatingDisplay);
        Assert.Equal("A 4.32", row.LicStringDisplay);
    }

    [Fact]
    public void BuildStandings_TiedTrackPositionAtRaceStart_OrdersByOfficialGridPosition()
    {
        // Regression test for what live testing surfaced: right at a race's start, every car can
        // have identical (Lap 0, same LapDistPct) track position — a genuine driver who started last in
        // their class was showing ahead of faster-starting classmates purely because
        // OrderByDescending's stable-sort tie-break fell back to DriverInfo's roster order, which has
        // nothing to do with the actual starting grid. Official CarIdxPosition — assigned at grid
        // formation, before any lap timing exists — must break the tie correctly instead.
        var builder = StandingsVars();
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxPosition", [3, 1, 2, 0]); // player is officially last of the three
            w.SetIntArray("CarIdxLap", [0, 0, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0, 0, 0, 0]); // identical track position for everyone
        });

        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers =
                [
                    // Roster order deliberately puts the player first — the bug used to let this
                    // roster order leak through as race order despite the player starting last.
                    new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7" },
                    new DriverEntry { CarIdx = 1, UserName = "PoleSitter", CarNumber = "1" },
                    new DriverEntry { CarIdx = 2, UserName = "SecondPlace", CarNumber = "2" },
                ],
            },
        };

        var rows = StandingsBuilder.BuildStandings(snapshot, session);

        Assert.Equal(3, rows.Single(r => r.CarIdx == 0).Position); // player last
        Assert.Equal(1, rows.Single(r => r.CarIdx == 1).Position);
        Assert.Equal(2, rows.Single(r => r.CarIdx == 2).Position);
    }

    [Fact]
    public void BuildStandings_MarksSessionFastestLapAcrossAllCars_NotJustLeader()
    {
        var builder = StandingsVars();
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxLap", [10, 10, 10, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.3f, 0.2f, 0.1f, 0]); // car 0 leads on track
            // Car 2 (running P3) actually set the fastest lap of the session, not the leader.
            w.SetFloatArray("CarIdxBestLapTime", [92.0f, 91.0f, 89.5f, 0]);
        });

        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers =
                [
                    new DriverEntry { CarIdx = 0, UserName = "Leader", CarNumber = "1" },
                    new DriverEntry { CarIdx = 1, UserName = "Second", CarNumber = "2" },
                    new DriverEntry { CarIdx = 2, UserName = "FastestLap", CarNumber = "3" },
                ],
            },
        };

        var rows = StandingsBuilder.BuildStandings(snapshot, session);

        Assert.True(rows.Single(r => r.CarIdx == 2).IsSessionFastestLap);
        Assert.False(rows.Single(r => r.CarIdx == 0).IsSessionFastestLap);
        Assert.False(rows.Single(r => r.CarIdx == 1).IsSessionFastestLap);
    }

    private static IracingSessionInfo QualifyingSession(DriverInfoSection driverInfo) => new()
    {
        DriverInfo = driverInfo,
        SessionInfo = new SessionInfoSection
        {
            CurrentSessionNum = 0,
            Sessions = [new SessionEntry { SessionNum = 0, SessionType = "Lone Qualify" }],
        },
    };

    private static IracingSessionInfo PracticeSession(DriverInfoSection driverInfo) => new()
    {
        DriverInfo = driverInfo,
        SessionInfo = new SessionInfoSection
        {
            CurrentSessionNum = 0,
            Sessions = [new SessionEntry { SessionNum = 0, SessionType = "Practice" }],
        },
    };

    [Fact]
    public void BuildStandings_Qualifying_IncludesDriverParkedInPitsWithATime()
    {
        // Regression test for the reported bug: once a driver finishes their timed qualifying lap
        // and parks back in their pit stall, iRacing can report their CarIdxLap back at the "never
        // left the garage" sentinel (-1) — the normal race eligibility check would exclude them
        // entirely even though they've genuinely set a lap time and belong on the grid.
        var builder = StandingsVars();
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxPosition", [0, 0, 0, 0]);
            w.SetIntArray("CarIdxLap", [2, -1, 0, 0]); // car 1 parked back in the pits, "reset" to -1
            w.SetFloatArray("CarIdxLapDistPct", [0.15f, 0, 0, 0]);
            w.SetFloatArray("CarIdxBestLapTime", [92.0f, 90.5f, 0, 0]); // car 1 is actually faster
        });

        var driverInfo = new DriverInfoSection
        {
            DriverCarIdx = 0,
            Drivers =
            [
                new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7" },
                new DriverEntry { CarIdx = 1, UserName = "ParkedInPits", CarNumber = "9" },
            ],
        };

        var rows = StandingsBuilder.BuildStandings(snapshot, QualifyingSession(driverInfo));

        Assert.Equal(2, rows.Count);
        var parked = rows.Single(r => r.CarIdx == 1);
        var player = rows.Single(r => r.CarIdx == 0);
        Assert.Equal(1, parked.Position); // faster lap -> P1 despite being parked
        Assert.Equal(2, player.Position);
    }

    [Fact]
    public void BuildStandings_Qualifying_DriverWithNoTimeYetSortsLastButStillAppears()
    {
        var builder = StandingsVars();
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxLap", [1, 0, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.05f, 0, 0, 0]);
            w.SetFloatArray("CarIdxBestLapTime", [90.0f, 0, 0, 0]); // car 1 hasn't set a time yet
        });

        var driverInfo = new DriverInfoSection
        {
            DriverCarIdx = 0,
            Drivers =
            [
                new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7" },
                new DriverEntry { CarIdx = 1, UserName = "NoTimeYet", CarNumber = "9" },
            ],
        };

        var rows = StandingsBuilder.BuildStandings(snapshot, QualifyingSession(driverInfo));

        Assert.Equal(2, rows.Count);
        Assert.Equal(1, rows.Single(r => r.CarIdx == 0).Position);
        Assert.Equal(2, rows.Single(r => r.CarIdx == 1).Position);
    }

    [Fact]
    public void BuildStandings_Qualifying_ParkedDriverKeepsTimeAcrossTicksEvenWhenTelemetryZeroesOut()
    {
        // Regression test for what live testing surfaced even after the previous fix: iRacing doesn't
        // just reset a parked car's CarIdxLap — it can drop CarIdxBestLapTime/CarIdxLastLapTime back
        // to 0 for that car too, on a *later* tick, well after the fast lap was genuinely recorded.
        // Reading only the current tick can't tell "never set a time" apart from "set a time, now
        // parked" — the tracker must remember the real number across ticks.
        var builder = StandingsVars();
        var driverInfo = new DriverInfoSection
        {
            DriverCarIdx = 0,
            Drivers =
            [
                new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7" },
                new DriverEntry { CarIdx = 1, UserName = "ParkedLater", CarNumber = "9" },
            ],
        };
        var session = QualifyingSession(driverInfo);
        var tracker = new SessionBestLapTracker();

        var duringHotLap = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxLap", [1, 2, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.05f, 0.05f, 0, 0]);
            w.SetFloatArray("CarIdxBestLapTime", [95.0f, 90.5f, 0, 0]); // car 1 sets a fast lap
        });
        StandingsBuilder.BuildStandings(duringHotLap, session, tracker);

        var parkedInPits = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxLap", [1, -1, 0, 0]); // car 1 now parked, lap reset
            w.SetFloatArray("CarIdxLapDistPct", [0.08f, 0, 0, 0]);
            w.SetFloatArray("CarIdxBestLapTime", [95.0f, 0, 0, 0]); // and its best lap telemetry zeroed out
        });

        var rows = StandingsBuilder.BuildStandings(parkedInPits, session, tracker);

        Assert.Equal(2, rows.Count);
        var parked = rows.Single(r => r.CarIdx == 1);
        Assert.Equal(1, parked.Position); // still ranked on its earlier, now-cached fast lap
        Assert.Equal(90.5, parked.BestLapTime, precision: 3);
    }

    [Fact]
    public void BuildStandings_Practice_RanksByFastestLapLikeQualifying()
    {
        var builder = StandingsVars();
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxLap", [3, -1, 0, 0]); // car 1 parked after a fast lap
            w.SetFloatArray("CarIdxLapDistPct", [0.1f, 0, 0, 0]);
            w.SetFloatArray("CarIdxBestLapTime", [92.0f, 89.0f, 0, 0]);
        });

        var driverInfo = new DriverInfoSection
        {
            DriverCarIdx = 0,
            Drivers =
            [
                new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7" },
                new DriverEntry { CarIdx = 1, UserName = "FastInPits", CarNumber = "9" },
            ],
        };

        var rows = StandingsBuilder.BuildStandings(snapshot, PracticeSession(driverInfo));

        Assert.Equal(2, rows.Count);
        Assert.Equal(1, rows.Single(r => r.CarIdx == 1).Position);
        Assert.Equal(2, rows.Single(r => r.CarIdx == 0).Position);
    }

    [Fact]
    public void BuildStandings_IRatingEstimate_MatchesARealRaceResult()
    {
        // A real 6-car Kia cross car race: finishing order and iRatings from the session, and the
        // official changes iRacing awarded were +68, +22, +9, -1, -33, -65.
        var builder = StandingsVars(carCount: 6);
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxLap", [5, 5, 5, 5, 5, 5]);
            w.SetFloatArray("CarIdxLapDistPct", [0.6f, 0.5f, 0.4f, 0.3f, 0.2f, 0.1f]);
        });

        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 2,
                Drivers =
                [
                    new DriverEntry { CarIdx = 0, UserName = "P1", CarNumber = "1", IRating = 2371 },
                    new DriverEntry { CarIdx = 1, UserName = "P2", CarNumber = "2", IRating = 2794 },
                    new DriverEntry { CarIdx = 2, UserName = "Me", CarNumber = "3", IRating = 2167 },
                    new DriverEntry { CarIdx = 3, UserName = "P4", CarNumber = "4", IRating = 1550 },
                    new DriverEntry { CarIdx = 4, UserName = "P5", CarNumber = "5", IRating = 1544 },
                    new DriverEntry { CarIdx = 5, UserName = "P6", CarNumber = "6", IRating = 1513 },
                ],
            },
        };

        var rows = StandingsBuilder.BuildStandings(snapshot, session);

        Assert.Equal([0, 1, 2, 3, 4, 5], rows.Select(r => r.CarIdx));
        int[] official = [68, 22, 9, -1, -33, -65];
        for (var i = 0; i < official.Length; i++)
        {
            Assert.InRange(rows[i].IRatingDelta, official[i] - 1.5, official[i] + 1.5);
        }
    }

    [Fact]
    public void ComputeStrengthOfField_CountsEveryDriverInRosterRegardlessOfTrackStatus()
    {
        // SOF describes the whole lobby, not just whoever's currently on track — a driver sitting in
        // the pits (or one who hasn't yet been marked "started" by BuildStandings' own eligibility
        // logic) must still count, since iRating is a per-driver roster fact, not live telemetry.
        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers =
                [
                    new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7", IRating = 2500 },
                    new DriverEntry { CarIdx = 1, UserName = "InPits", CarNumber = "9", IRating = 2500 },
                    new DriverEntry { CarIdx = 2, UserName = "PaceCar", CarIsPaceCar = 1, IRating = 9999 },
                ],
            },
        };

        var sof = StandingsBuilder.ComputeStrengthOfField(session);

        Assert.Equal(2500, sof, precision: 3);
    }

    [Fact]
    public void BuildStandings_JoiningMidRaceWithNoLapTimeOfOwn_StillRanksLapsAheadFirst()
    {
        // Regression test for "open the overlay after the race started and the order is nonsense".
        // The player (idx 0) has just joined: no last lap, no best lap, still on lap 0. The other
        // three have been racing for laps. The order used to be laps * referenceLapTime + estTime,
        // and with the player having no lap time of their own the reference fell back to an
        // arbitrary car in the array — here car 3's quick 60s lap. That made 8 * 60 + 0 = 480 for
        // the leader rank below 7 * 60 + 95 = 515 for the car a lap down, flipping them.
        var builder = StandingsVars();
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxPosition", [0, 0, 0, 0]);
            w.SetIntArray("CarIdxLap", [0, 8, 7, 7]);
            // Car 1 has just crossed the line onto lap 8; car 2 is nearly all the way round lap 7.
            w.SetFloatArray("CarIdxLapDistPct", [0f, 0.01f, 0.95f, 0.4f]);
            w.SetFloatArray("CarIdxLastLapTime", [0f, 100.0f, 98.0f, 60.0f]);
            w.SetFloatArray("CarIdxBestLapTime", [0f, 99.0f, 97.0f, 60.0f]);
        });

        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers =
                [
                    new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7" },
                    new DriverEntry { CarIdx = 1, UserName = "Leader", CarNumber = "1" },
                    new DriverEntry { CarIdx = 2, UserName = "Second", CarNumber = "2" },
                    new DriverEntry { CarIdx = 3, UserName = "Third", CarNumber = "3" },
                ],
            },
        };

        var rows = StandingsBuilder.BuildStandings(snapshot, session);

        // Lap 8 outranks lap 7 no matter how far round lap 7 the next car is, and the late-joining
        // player on lap 0 is last.
        Assert.Equal([1, 2, 3, 0], rows.Select(r => r.CarIdx));
    }

    [Fact]
    public void BuildStandings_NoLapTimesAnywhereYet_StillRanksLapsAheadFirst()
    {
        // The degenerate version of the same bug: with no recorded lap time anywhere the reference
        // was zero, which collapsed the sort to within-lap position only — laps stopped counting
        // entirely, so a car on lap 1 that was further round the track outranked the lap-4 leader.
        var builder = StandingsVars();
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxPosition", [0, 0, 0, 0]);
            w.SetIntArray("CarIdxLap", [4, 1, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.05f, 0.8f, 0, 0]);
            w.SetFloatArray("CarIdxLastLapTime", [0f, 0f, 0f, 0f]);
            w.SetFloatArray("CarIdxBestLapTime", [0f, 0f, 0f, 0f]);
        });

        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers =
                [
                    new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7" },
                    new DriverEntry { CarIdx = 1, UserName = "Rival", CarNumber = "42" },
                ],
            },
        };

        var rows = StandingsBuilder.BuildStandings(snapshot, session);

        Assert.Equal([0, 1], rows.Select(r => r.CarIdx));
    }

    [Fact]
    public void BuildStandings_BeforeAnyoneCrossesTheLine_GapIsBlankRatherThanZero()
    {
        var snapshot = TestSnapshotFactory.Build(StandingsVars(), w =>
        {
            w.SetIntArray("CarIdxPosition", [1, 2, 0, 0]);
            w.SetIntArray("CarIdxLap", [0, 0, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.98f, 0.97f, 0, 0]);
        });

        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers =
                [
                    new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7" },
                    new DriverEntry { CarIdx = 1, UserName = "Rival", CarNumber = "42" },
                ],
            },
        };

        var rows = StandingsBuilder.BuildStandings(snapshot, session, crossings: new LineCrossingTracker());

        Assert.Equal([0, 1], rows.Select(r => r.CarIdx));
        Assert.Equal("—", rows.Single(r => r.CarIdx == 1).GapDisplay);
    }

    [Fact]
    public void BuildStandings_ClassifiedCarOutOfTheWorld_KeepsItsPlace()
    {
        // Being towed, or disconnected, CarIdxLap reads -1 — but a car that has raced and holds an
        // official position stays in the classification.
        var snapshot = TestSnapshotFactory.Build(StandingsVars(), w =>
        {
            w.SetIntArray("CarIdxPosition", [1, 2, 3, 0]);
            w.SetIntArray("CarIdxLap", [5, -1, 5, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.5f, -1f, 0.3f, 0]);
        });

        var rows = StandingsBuilder.BuildStandings(snapshot, SessionWithScoring("Race",
        [
            new SessionResultPosition { CarIdx = 1, Position = 2, LapsComplete = 4 },
        ]));

        Assert.Equal([0, 1, 2], rows.Select(r => r.CarIdx));
    }

    [Fact]
    public void BuildStandings_CarDropsOutOfTelemetry_KeepsTheLapItWasOn()
    {
        // Seen live spectating: a car this client stops receiving reads CarIdxLap -1, and the count
        // fell back to the scoring table's laps completed — one fewer than the lap it was on, so the
        // leader read 2 while the cars behind it read 3.
        var session = LeaderAndRival();
        session.SessionInfo!.Sessions[0].ResultsPositions =
        [
            new SessionResultPosition { CarIdx = 0, Position = 1, LapsComplete = 2 },
            new SessionResultPosition { CarIdx = 1, Position = 2, LapsComplete = 2 },
        ];
        var race = new Race(session, cars: 2)
            .Tick(100.0, [2.5, 2.4], official: [1, 2])
            .Tick(100.1, [-1, 2.41], official: [1, 2]);

        var rows = StandingsBuilder.BuildStandings(race.Latest, session, crossings: race.Crossings);

        Assert.Equal([3, 3], rows.Select(r => r.CurrentLap));
    }

    [Fact]
    public void BuildStandings_MultiClass_FasterClassLapTimeDoesNotOutrankACarALapAhead()
    {
        // Same root cause, permanent rather than transient: in multiclass the reference lap time can
        // legitimately be far shorter than a slower class's lap, so laps * reference stopped
        // dominating even once the player had a lap time of their own.
        var builder = StandingsVars();
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxPosition", [0, 0, 0, 0]);
            w.SetIntArray("CarIdxLap", [10, 9, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.02f, 0.95f, 0, 0]);
            // Player runs the fast class (90s); the car a lap down runs a 115s class.
            w.SetFloatArray("CarIdxLastLapTime", [90.0f, 115.0f, 0f, 0f]);
            w.SetFloatArray("CarIdxBestLapTime", [90.0f, 115.0f, 0f, 0f]);
        });

        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers =
                [
                    new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7", CarClassID = 100 },
                    new DriverEntry { CarIdx = 1, UserName = "Slower", CarNumber = "42", CarClassID = 200 },
                ],
            },
        };

        var rows = StandingsBuilder.BuildStandings(snapshot, session);

        Assert.Equal([0, 1], rows.Select(r => r.CarIdx));
    }

    private static SyntheticMemoryBuilder WeekendVars()
    {
        var builder = new SyntheticMemoryBuilder();
        builder.AddVar("SessionNum", IrsdkVarType.Int);
        builder.AddVar("CarIdxPosition", IrsdkVarType.Int, count: 4);
        builder.AddVar("CarIdxLap", IrsdkVarType.Int, count: 4);
        builder.AddVar("CarIdxLapDistPct", IrsdkVarType.Float, count: 4);
        builder.AddVar("CarIdxLastLapTime", IrsdkVarType.Float, count: 4);
        builder.AddVar("CarIdxBestLapTime", IrsdkVarType.Float, count: 4);
        builder.AddVar("CarIdxOnPitRoad", IrsdkVarType.Bool, count: 4);
        return builder;
    }

    /// <summary>A normal race weekend: Practice is session 0, Qualify 1, Race 2.</summary>
    private static IracingSessionInfo Weekend() => new()
    {
        SessionInfo = new SessionInfoSection
        {
            Sessions =
            [
                new SessionEntry { SessionNum = 0, SessionType = "Open Practice", SessionName = "PRACTICE" },
                new SessionEntry { SessionNum = 1, SessionType = "Open Qualify", SessionName = "QUALIFY" },
                new SessionEntry { SessionNum = 2, SessionType = "Race", SessionName = "RACE" },
            ],
        },
        DriverInfo = new DriverInfoSection
        {
            DriverCarIdx = 0,
            Drivers =
            [
                new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7" },
                new DriverEntry { CarIdx = 1, UserName = "Leader", CarNumber = "1" },
                new DriverEntry { CarIdx = 2, UserName = "Second", CarNumber = "2" },
                new DriverEntry { CarIdx = 3, UserName = "InGarage", CarNumber = "3" },
            ],
        },
    };

    [Fact]
    public void BuildStandings_InTheRaceOfAWeekendThatOpensWithPractice_UsesRaceOrderNotFastestLap()
    {
        // Regression test for "no BEST for anyone and the list is just in lobby order". The current
        // session used to be read from SessionInfo.CurrentSessionNum, a field iRacing never writes —
        // its own SDK docs state SessionInfo has a single child parameter, Sessions — so it stayed 0
        // and every lookup landed on session 0, Practice. The race therefore ran the qualifying-style
        // fastest-lap ranking, and since CarIdxBestLapTime resets per session nobody had a time yet,
        // which collapsed the whole thing to roster order.
        var snapshot = TestSnapshotFactory.Build(WeekendVars(), w =>
        {
            w.SetInt("SessionNum", 2); // the race
            w.SetIntArray("CarIdxPosition", [3, 1, 2, 0]);
            w.SetIntArray("CarIdxLap", [2, 3, 3, -1]); // car 3 never left the garage
            w.SetFloatArray("CarIdxLapDistPct", [0.4f, 0.1f, 0.05f, 0f]);
            w.SetFloatArray("CarIdxLastLapTime", [-1f, -1f, -1f, -1f]);
            w.SetFloatArray("CarIdxBestLapTime", [-1f, -1f, -1f, -1f]);
        });

        var rows = StandingsBuilder.BuildStandings(snapshot, Weekend(), new SessionBestLapTracker());

        Assert.Equal([1, 2, 0], rows.Select(r => r.CarIdx));
        Assert.DoesNotContain(rows, r => r.CarIdx == 3);
    }

    [Theory]
    [InlineData(2, true)]   // the race
    [InlineData(0, false)]  // practice: people come and go all the time, nothing to flag
    [InlineData(1, false)]  // qualifying
    public void BuildStandings_CarOutOfTheRace_IsMarkedAbsentOnlyInARace(int sessionNum, bool absent)
    {
        var snapshot = TestSnapshotFactory.Build(WeekendVars(), w =>
        {
            w.SetInt("SessionNum", sessionNum);
            w.SetIntArray("CarIdxPosition", [3, 1, 2, 0]);
            w.SetIntArray("CarIdxLap", [4, 4, 4, -1]);
            w.SetFloatArray("CarIdxLapDistPct", [0.4f, 0.6f, 0.5f, 0f]);
            w.SetFloatArray("CarIdxLastLapTime", [91f, 90f, 90.5f, -1f]);
            w.SetFloatArray("CarIdxBestLapTime", [91f, 90f, 90.5f, -1f]);
        });

        var rows = StandingsBuilder.BuildStandings(snapshot, Weekend(), new SessionBestLapTracker(), inGarage: new HashSet<int> { 2 });

        Assert.Equal(absent, rows.Single(r => r.CarIdx == 2).InGarage);
        Assert.DoesNotContain(rows, r => r.CarIdx != 2 && r.InGarage);
    }

    [Fact]
    public void BuildStandings_InTheRace_ShowsBestLapStraightFromTelemetry()
    {
        var snapshot = TestSnapshotFactory.Build(WeekendVars(), w =>
        {
            w.SetInt("SessionNum", 2);
            w.SetIntArray("CarIdxPosition", [3, 1, 2, 0]);
            w.SetIntArray("CarIdxLap", [8, 9, 9, -1]);
            w.SetFloatArray("CarIdxLapDistPct", [0.4f, 0.1f, 0.05f, 0f]);
            w.SetFloatArray("CarIdxLastLapTime", [93.5f, 91.2f, 92.0f, -1f]);
            w.SetFloatArray("CarIdxBestLapTime", [93.0f, 90.4f, 91.5f, -1f]);
        });

        var leader = StandingsBuilder.BuildStandings(snapshot, Weekend(), new SessionBestLapTracker())
            .Single(r => r.CarIdx == 1);

        Assert.Equal(90.4, leader.BestLapTime, precision: 2);
        Assert.True(leader.IsSessionFastestLap);
    }

    [Theory]
    [InlineData(0)] // Practice
    [InlineData(1)] // Qualify
    public void BuildStandings_InPracticeOrQualifyingOfTheSameWeekend_StillRanksByFastestLap(int sessionNum)
    {
        var snapshot = TestSnapshotFactory.Build(WeekendVars(), w =>
        {
            w.SetInt("SessionNum", sessionNum);
            w.SetIntArray("CarIdxLap", [5, 6, 7, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.4f, 0.1f, 0.05f, 0f]);
            w.SetFloatArray("CarIdxLastLapTime", [93.5f, 91.2f, 92.0f, -1f]);
            w.SetFloatArray("CarIdxBestLapTime", [93.0f, 90.4f, 91.5f, -1f]);
        });

        var rows = StandingsBuilder.BuildStandings(snapshot, Weekend(), new SessionBestLapTracker());

        // Fastest first, and the driver with no time at all sorts last but still appears.
        Assert.Equal([1, 2, 0, 3], rows.Select(r => r.CarIdx));
    }

    /// <summary>The session's scoring table as iRacing publishes it, carrying times set before the
    /// overlay ever connected.</summary>
    private static List<SessionResultPosition> ScoringTable() =>
    [
        new SessionResultPosition { CarIdx = 1, Position = 1, ClassPosition = 1, LapsComplete = 9, FastestTime = 90.4, LastTime = 91.2 },
        new SessionResultPosition { CarIdx = 2, Position = 2, ClassPosition = 2, LapsComplete = 8, FastestTime = 91.5, LastTime = 92.0 },
        new SessionResultPosition { CarIdx = 0, Position = 3, ClassPosition = 3, LapsComplete = 7, FastestTime = 93.0, LastTime = 93.5 },
        new SessionResultPosition { CarIdx = 3, Position = 4, ClassPosition = 4, LapsComplete = 0, FastestTime = -1, LastTime = -1 },
    ];

    private static IracingSessionInfo SessionWithScoring(string sessionType, List<SessionResultPosition> results) => new()
    {
        SessionInfo = new SessionInfoSection
        {
            Sessions = [new SessionEntry { SessionNum = 0, SessionType = sessionType, ResultsPositions = results }],
        },
        DriverInfo = new DriverInfoSection
        {
            DriverCarIdx = 0,
            Drivers =
            [
                new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7" },
                new DriverEntry { CarIdx = 1, UserName = "Fast", CarNumber = "1" },
                new DriverEntry { CarIdx = 2, UserName = "Mid", CarNumber = "2" },
                new DriverEntry { CarIdx = 3, UserName = "NoTime", CarNumber = "3" },
            ],
        },
    };

    /// <summary>The overlay attaching to a session already underway: this client has not witnessed
    /// anyone cross the line, so every CarIdx* lap-time entry is still iRacing's -1 sentinel.</summary>
    private static TelemetrySnapshot JustAttachedMidSession() =>
        TestSnapshotFactory.Build(WeekendVars(), w =>
        {
            w.SetInt("SessionNum", 0);
            w.SetIntArray("CarIdxPosition", [3, 1, 2, 0]);
            w.SetIntArray("CarIdxLap", [7, 9, 8, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.1f, 0.2f, 0.3f, 0f]);
            w.SetFloatArray("CarIdxLastLapTime", [-1f, -1f, -1f, -1f]);
            w.SetFloatArray("CarIdxBestLapTime", [-1f, -1f, -1f, -1f]);
        });

    [Fact]
    public void BuildStandings_OpenedMidSession_TakesLapTimesFromTheScoringTable()
    {
        // Regression test for "I open the overlay and nobody has a BEST unless someone sets a new
        // lap". The CarIdx* lap-time arrays are event-driven — they only carry a time once this
        // client has seen that car cross the line — so on attach they are all -1 and reading them
        // alone showed an empty column. iRacing's own ResultsPositions table already holds the whole
        // session's history at that point.
        var rows = StandingsBuilder.BuildStandings(
            JustAttachedMidSession(), SessionWithScoring("Open Practice", ScoringTable()), new SessionBestLapTracker());

        Assert.Equal(90.4, rows.Single(r => r.CarIdx == 1).BestLapTime, precision: 2);
        Assert.Equal(91.2, rows.Single(r => r.CarIdx == 1).LastLapTime, precision: 2);
        Assert.True(rows.Single(r => r.CarIdx == 1).IsSessionFastestLap);
    }

    /// <summary>The grid as iRacing writes it: 0-based, car 0 on pole, car 1 third.</summary>
    private static QualifyResultsInfoSection Grid() => new()
    {
        Results =
        [
            new QualifyResult { CarIdx = 0, Position = 0, ClassPosition = 0 },
            new QualifyResult { CarIdx = 2, Position = 1, ClassPosition = 1 },
            new QualifyResult { CarIdx = 1, Position = 2, ClassPosition = 2 },
        ],
    };

    [Fact]
    public void BuildStandings_InARace_CarriesEachCarsGridSlot()
    {
        var session = SessionWithScoring("Race", ScoringTable());
        session.QualifyResultsInfo = Grid();

        var rows = StandingsBuilder.BuildStandings(JustAttachedMidSession(), session);

        var pole = rows.Single(r => r.CarIdx == 0);
        Assert.Equal(1, pole.StartPosition);
        Assert.Equal(3, pole.Position);
        Assert.Equal(-2, pole.PlacesGained);
        Assert.Equal(2, rows.Single(r => r.CarIdx == 1).PlacesGained);
    }

    [Fact]
    public void BuildStandings_OutsideARace_HasNoGridSlots()
    {
        // The grid block stays in the YAML through practice; a place count there would be noise.
        var session = SessionWithScoring("Open Practice", ScoringTable());
        session.QualifyResultsInfo = Grid();

        var rows = StandingsBuilder.BuildStandings(JustAttachedMidSession(), session, new SessionBestLapTracker());

        Assert.All(rows, r => Assert.Equal("", r.PlacesGainedDisplay));
    }

    [Fact]
    public void BuildStandings_OpenedMidSession_RanksByScoredTimesInsteadOfRosterOrder()
    {
        var rows = StandingsBuilder.BuildStandings(
            JustAttachedMidSession(), SessionWithScoring("Open Practice", ScoringTable()), new SessionBestLapTracker());

        // Fastest first; the driver who never set a time still appears, at the bottom.
        Assert.Equal([1, 2, 0, 3], rows.Select(r => r.CarIdx));
        Assert.Equal("—", rows.Last().BestLapDisplay);
    }

    [Fact]
    public void BuildStandings_LiveLapBeatsTheScoredOne()
    {
        // Once the client does witness a lap, live telemetry is the fresher of the two.
        var snapshot = TestSnapshotFactory.Build(WeekendVars(), w =>
        {
            w.SetInt("SessionNum", 0);
            w.SetIntArray("CarIdxLap", [7, 9, 8, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.1f, 0.2f, 0.3f, 0f]);
            w.SetFloatArray("CarIdxLastLapTime", [-1f, 89.0f, -1f, -1f]);
            w.SetFloatArray("CarIdxBestLapTime", [-1f, 89.0f, -1f, -1f]);
        });

        var rows = StandingsBuilder.BuildStandings(
            snapshot, SessionWithScoring("Open Practice", ScoringTable()), new SessionBestLapTracker());

        Assert.Equal(89.0, rows.Single(r => r.CarIdx == 1).BestLapTime, precision: 2);
    }

    [Fact]
    public void BuildStandings_NoScoringTableYet_StillWorksFromTelemetryAlone()
    {
        var snapshot = TestSnapshotFactory.Build(WeekendVars(), w =>
        {
            w.SetInt("SessionNum", 0);
            w.SetIntArray("CarIdxLap", [7, 9, 8, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.1f, 0.2f, 0.3f, 0f]);
            w.SetFloatArray("CarIdxLastLapTime", [93.5f, 91.2f, 92.0f, -1f]);
            w.SetFloatArray("CarIdxBestLapTime", [93.0f, 90.4f, 91.5f, -1f]);
        });

        var rows = StandingsBuilder.BuildStandings(
            snapshot, SessionWithScoring("Open Practice", []), new SessionBestLapTracker());

        Assert.Equal([1, 2, 0, 3], rows.Select(r => r.CarIdx));
        Assert.Equal(90.4, rows.Single(r => r.CarIdx == 1).BestLapTime, precision: 2);
    }

    [Fact]
    public void BuildRelative_OpenedMidSession_KeepsCarsOnOtherLapNumbers()
    {
        // Same root cause as the standings BEST column, different symptom. In an open practice,
        // where everyone joined at a different time, lap counts differ wildly while the cars run
        // close together, and on a mid-session attach every telemetry lap time is still -1. Neither
        // matters: the gaps come from iRacing's estimate of where each car is.
        var builder = RelativeVars();
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxLap", [8, 20, 12, 0]); // wildly different lap counts...
            w.SetFloatArray("CarIdxLapDistPct", [0.44f, 0.5f, 0.4f, 0f]); // ...but all close on track
            w.SetFloatArray("CarIdxEstTime", [33.2f, 37.7f, 30.16f, 0f]);
            w.SetFloatArray("CarIdxLastLapTime", [-1f, -1f, -1f, -1f]);
            w.SetFloatArray("CarIdxBestLapTime", [-1f, -1f, -1f, -1f]);
        });

        var session = new IracingSessionInfo
        {
            SessionInfo = new SessionInfoSection
            {
                Sessions =
                [
                    new SessionEntry
                    {
                        SessionNum = 0,
                        SessionType = "Open Practice",
                        ResultsPositions =
                        [
                            new SessionResultPosition { CarIdx = 0, LapsComplete = 8, FastestTime = 94.0, LastTime = 95.0 },
                            new SessionResultPosition { CarIdx = 1, LapsComplete = 20, FastestTime = 90.0, LastTime = 91.0 },
                            new SessionResultPosition { CarIdx = 2, LapsComplete = 12, FastestTime = 92.0, LastTime = 93.0 },
                        ],
                    },
                ],
            },
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers = [Me(), Car(1, "Ahead"), Car(2, "Behind")],
            },
        };

        var rows = RelativeRows(snapshot, session);

        Assert.Equal([1, 0, 2], rows.Select(r => r.CarIdx));
        Assert.Equal([-4.5, 0.0, 3.04], rows.Select(r => Math.Round(r.GapSeconds, 2)));
    }

    /// <summary>Overall order with mixed classes, exactly the shape BuildStandings emits.</summary>
    private static List<StandingsRow> MixedField(params (int carIdx, int classId, string className, bool isPlayer)[] specs)
    {
        var classRank = new Dictionary<int, int>();
        var rows = new List<StandingsRow>();
        for (var i = 0; i < specs.Length; i++)
        {
            var spec = specs[i];
            classRank.TryGetValue(spec.classId, out var rank);
            rank++;
            classRank[spec.classId] = rank;

            rows.Add(new StandingsRow
            {
                CarIdx = spec.carIdx,
                Position = i + 1,
                ClassPosition = rank,
                Name = $"Driver {spec.carIdx}",
                CarNumber = spec.carIdx.ToString(),
                IsPlayer = spec.isPlayer,
                OnPitRoad = false,
                CurrentLap = 10,
                GapToLeaderSeconds = i,
                LastLapTime = 0,
                BestLapTime = 0,
                IsMultiClass = true,
                IRating = 0,
                LicString = "",
                IRatingDelta = 0,
                IsSessionFastestLap = false,
                CarClassID = spec.classId,
                CarClassName = spec.className,
            });
        }

        return rows;
    }

    private static List<StandingsRow> ThreeClassField() => MixedField(
        (100, 1, "GTP", false), (101, 1, "GTP", false), (102, 1, "GTP", false), (103, 1, "GTP", false),
        (200, 2, "LMP2", false), (201, 2, "LMP2", false), (202, 2, "LMP2", false),
        (300, 3, "GT3", false), (301, 3, "GT3", false), (302, 3, "GT3", false), (303, 3, "GT3", false),
        (304, 3, "GT3", false), (305, 3, "GT3", false), (306, 3, "GT3", false), (307, 3, "GT3", true),
        (308, 3, "GT3", false), (309, 3, "GT3", false));

    [Fact]
    public void BuildMulticlassView_GivesEveryClassAHeaderAndItsOwnPodium()
    {
        var display = StandingsBuilder.BuildMulticlassView(ThreeClassField(), maxDynamicDrivers: 5);

        var headers = display.OfType<StandingsHeaderRow>().Select(h => h.ClassName).ToList();
        Assert.Equal(["GT3", "GTP", "LMP2"], headers); // player's class first, then by leader's overall position
        Assert.Equal([100, 101, 102], display.OfType<StandingsRow>().Where(r => r.CarClassID == 1).Select(r => r.CarIdx));
        Assert.Equal([200, 201, 202], display.OfType<StandingsRow>().Where(r => r.CarClassID == 2).Select(r => r.CarIdx));
    }

    [Fact]
    public void BuildMulticlassView_PlayerClassKeepsThePodiumAndTheBlockAroundThePlayer()
    {
        var display = StandingsBuilder.BuildMulticlassView(ThreeClassField(), maxDynamicDrivers: 4);

        // Class podium, then the window centred on the player — positions within the class, not overall.
        Assert.Equal(
            [300, 301, 302, 305, 306, 307, 308, 309],
            display.OfType<StandingsRow>().Where(r => r.CarClassID == 3).Select(r => r.CarIdx));
        Assert.Single(display.OfType<StandingsSeparatorRow>());
    }

    [Fact]
    public void BuildMulticlassView_NeverRepeatsADriver()
    {
        // The player sitting inside their own class podium is the case that would duplicate.
        var field = MixedField(
            (100, 1, "GTP", false), (101, 1, "GTP", false),
            (300, 3, "GT3", true), (301, 3, "GT3", false), (302, 3, "GT3", false),
            (303, 3, "GT3", false), (304, 3, "GT3", false), (305, 3, "GT3", false));

        var carIdxs = StandingsBuilder.BuildMulticlassView(field, maxDynamicDrivers: 3)
            .OfType<StandingsRow>().Select(r => r.CarIdx).ToList();

        Assert.Equal(carIdxs.Distinct(), carIdxs);
        Assert.Equal([300, 301, 302, 303, 304, 305], carIdxs.Where(i => i >= 300));
    }

    [Fact]
    public void BuildMulticlassView_ClassWithFewerDriversThanThePodium_ContributesOnlyWhatExists()
    {
        var field = MixedField((100, 1, "GTP", false), (300, 3, "GT3", true), (301, 3, "GT3", false));

        var display = StandingsBuilder.BuildMulticlassView(field, maxDynamicDrivers: 7);

        Assert.Equal([300, 301, 100], display.OfType<StandingsRow>().Select(r => r.CarIdx));
        Assert.Empty(display.OfType<StandingsSeparatorRow>());
    }

    [Fact]
    public void BuildMulticlassView_SingleClassSession_FallsThroughWithNoClassHeader()
    {
        var rows = MakeField(10, playerPosition: 6);

        var display = StandingsBuilder.BuildMulticlassView(rows, maxDynamicDrivers: 5);

        Assert.Empty(display.OfType<StandingsHeaderRow>());
        Assert.Equal(
            StandingsBuilder.BuildFocusedView(rows, 5).OfType<StandingsRow>().Select(r => r.CarIdx),
            display.OfType<StandingsRow>().Select(r => r.CarIdx));
    }

    [Fact]
    public void BuildMulticlassView_RowCountStaysConstantAsThePlayerMovesThroughTheirClass()
    {
        var counts = Enumerable.Range(0, 10)
            .Select(playerIdx => StandingsBuilder.BuildMulticlassView(
                MixedField(Enumerable.Range(0, 10)
                    .Select(i => (carIdx: 300 + i, classId: 3, className: "GT3", isPlayer: i == playerIdx))
                    .Concat(Enumerable.Range(0, 4).Select(i => (carIdx: 100 + i, classId: 1, className: "GTP", isPlayer: false)))
                    .ToArray()),
                maxDynamicDrivers: 5).Count)
            .Distinct();

        Assert.Single(counts);
    }

    [Fact]
    public void BuildFocusedView_MulticlassSession_PinsThePlayersClassPodiumNotTheOverallOne()
    {
        // With the multiclass layout switched off the widget is a single block, and that block is
        // the player's own class: the overall podium belongs to whichever category is quickest, a
        // race the player can never be classified against.
        var display = StandingsBuilder.BuildFocusedView(ThreeClassField(), maxDynamicDrivers: 5);

        var rows = display.OfType<StandingsRow>().ToList();
        Assert.All(rows, r => Assert.Equal(3, r.CarClassID));
        Assert.Equal([300, 301, 302], rows.Take(3).Select(r => r.CarIdx));
        Assert.Contains(rows, r => r.IsPlayer);
        Assert.Empty(display.OfType<StandingsHeaderRow>());
    }

    [Fact]
    public void BuildFocusedView_MulticlassSession_CountsOnlyOwnClassCarsAsSkipped()
    {
        var separator = StandingsBuilder.BuildFocusedView(ThreeClassField(), maxDynamicDrivers: 4)
            .OfType<StandingsSeparatorRow>().Single();

        // GT3 P4 and P5 are the only cars between the class podium and the block — cars from the
        // other classes are not part of this list at all.
        Assert.Equal(2, separator.SkippedCount);
    }

    [Fact]
    public void BuildFocusedView_SpectatingMulticlass_FallsBackToTheLeadingClass()
    {
        var field = MixedField(
            (100, 1, "GTP", false), (101, 1, "GTP", false), (102, 1, "GTP", false), (103, 1, "GTP", false),
            (300, 3, "GT3", false), (301, 3, "GT3", false));

        var rows = StandingsBuilder.BuildFocusedView(field, maxDynamicDrivers: 3)
            .OfType<StandingsRow>().ToList();

        Assert.All(rows, r => Assert.Equal(1, r.CarClassID));
        Assert.Equal(4, rows.Count);
    }

    private static IracingSessionInfo TwoClassSession(string sessionType) => new()
    {
        SessionInfo = new SessionInfoSection { Sessions = [new SessionEntry { SessionNum = 0, SessionType = sessionType }] },
        DriverInfo = new DriverInfoSection
        {
            DriverCarIdx = 3,
            Drivers =
            [
                new DriverEntry { CarIdx = 0, UserName = "GTP Leader", CarNumber = "1", CarClassID = 1, CarClassShortName = "GTP" },
                new DriverEntry { CarIdx = 1, UserName = "GTP Second", CarNumber = "2", CarClassID = 1, CarClassShortName = "GTP" },
                new DriverEntry { CarIdx = 2, UserName = "GT3 Leader", CarNumber = "3", CarClassID = 3, CarClassShortName = "GT3" },
                new DriverEntry { CarIdx = 3, UserName = "Me", CarNumber = "4", CarClassID = 3, CarClassShortName = "GT3" },
                new DriverEntry { CarIdx = 4, UserName = "GT3 Third", CarNumber = "5", CarClassID = 3, CarClassShortName = "GT3" },
            ],
        },
    };

    [Fact]
    public void BuildStandings_Multiclass_GapIsMeasuredAgainstTheClassLeader()
    {
        // Lap 1 completed by the GTPs at 100.0s and 101.0s, the GT3s at 103.0, 104.2 and 105.0s. A
        // GT3 driver being told they are 4s behind a prototype is a number they can do nothing with.
        var race = new Race(TwoClassSession("Race"), cars: 5)
            .Drive(95.03, 106, t => [(t - 10) / 90, (t - 11) / 90, (t - 3) / 100, (t - 4.2) / 100, (t - 5) / 100],
                official: [1, 2, 3, 4, 5]);

        var rows = race.Standings();
        Assert.Equal("Leader", rows[0].GapDisplay); // GTP leader
        Assert.Equal("Leader", rows[2].GapDisplay); // GT3 leader
        Assert.Equal("+1.0", rows[1].GapDisplay);   // behind the GTP leader
        Assert.Equal("+1.2", rows[3].GapDisplay);   // behind the GT3 leader
        Assert.Equal("+2.0", rows[4].GapDisplay);
    }

    [Fact]
    public void BuildStandings_MulticlassQualifying_GapIsMeasuredAgainstTheClassPole()
    {
        var snapshot = TestSnapshotFactory.Build(WeekendVars(), w =>
        {
            w.SetInt("SessionNum", 0);
            w.SetIntArray("CarIdxLap", [10, 10, 10, 10]);
            w.SetFloatArray("CarIdxLapDistPct", [0.9f, 0.8f, 0.5f, 0.44f]);
            w.SetFloatArray("CarIdxLastLapTime", [90f, 91f, 100f, 101.5f]);
            w.SetFloatArray("CarIdxBestLapTime", [90f, 91f, 100f, 101.5f]);
        });

        var rows = StandingsBuilder.BuildStandings(snapshot, TwoClassSession("Open Qualify"), new SessionBestLapTracker());

        Assert.Equal("Leader", rows.Single(r => r.CarIdx == 2).GapDisplay); // GT3 pole
        Assert.Equal("+1.5", rows.Single(r => r.CarIdx == 3).GapDisplay);
        Assert.Equal("+1.0", rows.Single(r => r.CarIdx == 1).GapDisplay);
    }

    /// <summary>GTP's fastest lap is car 1; GT3's is car 3 (the player), slower than any GTP lap.</summary>
    private static TelemetrySnapshot TwoClassLapTimes() =>
        TestSnapshotFactory.Build(WeekendVars(), w =>
        {
            w.SetInt("SessionNum", 0);
            w.SetIntArray("CarIdxLap", [10, 10, 10, 10]);
            w.SetFloatArray("CarIdxLapDistPct", [0.9f, 0.8f, 0.5f, 0.44f]);
            w.SetFloatArray("CarIdxLastLapTime", [95f, 94f, 101f, 100f]);
            w.SetFloatArray("CarIdxBestLapTime", [94f, 93f, 100.5f, 99.8f]);
        });

    [Theory]
    [InlineData("Race")]
    [InlineData("Open Qualify")]
    public void BuildStandings_Multiclass_MarksTheFastestLapOfEachClass(string sessionType)
    {
        // Regression test for "only the overall fastest lap goes purple in multiclass".
        var rows = StandingsBuilder.BuildStandings(TwoClassLapTimes(), TwoClassSession(sessionType), new SessionBestLapTracker());

        Assert.Equal([1, 3], rows.Where(r => r.IsSessionFastestLap).Select(r => r.CarIdx).Order());
    }

    [Fact]
    public void BuildRelative_Multiclass_MarksTheFastestLapOfEachClass()
    {
        var rows = RelativeRows(TwoClassLapTimes(), TwoClassSession("Race"));

        Assert.Equal([1, 3], rows.Where(r => r.IsSessionFastestLap).Select(r => r.CarIdx).Order());
    }

    [Fact]
    public void BuildStandings_CarNotOnTrack_ShowsScoredLapsInsteadOfIracingsMinusOneSentinel()
    {
        // CarIdxLap is -1 for any car that isn't on track — in the garage, or back in the pit stall
        // after a run — which says nothing about how many laps it ran. Car 1 did 10 laps and parked;
        // car 3 has genuinely never been out.
        var snapshot = TestSnapshotFactory.Build(WeekendVars(), w =>
        {
            w.SetInt("SessionNum", 0);
            w.SetIntArray("CarIdxLap", [-1, -1, 4, -1]);
            w.SetFloatArray("CarIdxLapDistPct", [0f, 0f, 0.3f, 0f]);
            w.SetFloatArray("CarIdxLastLapTime", [-1f, -1f, 95f, -1f]);
            w.SetFloatArray("CarIdxBestLapTime", [-1f, -1f, 94f, -1f]);
        });

        var session = SessionWithScoring("Open Practice",
        [
            new SessionResultPosition { CarIdx = 1, Position = 1, LapsComplete = 10, FastestTime = 92.0, LastTime = 93.0 },
            new SessionResultPosition { CarIdx = 2, Position = 2, LapsComplete = 3, FastestTime = 94.0, LastTime = 95.0 },
        ]);

        var rows = StandingsBuilder.BuildStandings(snapshot, session, new SessionBestLapTracker());

        Assert.Equal("10L", rows.Single(r => r.CarIdx == 1).LapDisplay); // parked, but scored
        Assert.Equal("4L", rows.Single(r => r.CarIdx == 2).LapDisplay);  // live value wins
        Assert.Equal("—", rows.Single(r => r.CarIdx == 3).LapDisplay);  // never out
        Assert.All(rows, r => Assert.DoesNotContain("-", r.LapDisplay));
    }

    [Fact]
    public void BuildStandings_OnTheGrid_KeepsLapZeroAsARealValue()
    {
        // Zero is a genuine lap count before the start and must not be turned into a dash.
        var snapshot = TestSnapshotFactory.Build(WeekendVars(), w =>
        {
            w.SetInt("SessionNum", 0);
            w.SetIntArray("CarIdxPosition", [1, 2, 3, 0]);
            w.SetIntArray("CarIdxLap", [0, 0, 0, -1]);
            w.SetFloatArray("CarIdxLapDistPct", [0f, 0f, 0f, 0f]);
        });

        var rows = StandingsBuilder.BuildStandings(snapshot, SessionWithScoring("Race", []), new SessionBestLapTracker());

        Assert.All(rows, r => Assert.Equal("0L", r.LapDisplay));
        Assert.DoesNotContain(rows, r => r.CarIdx == 3);
    }

    private static SyntheticMemoryBuilder FieldVars(int cars)
    {
        var b = new SyntheticMemoryBuilder();
        b.AddVar("SessionNum", IrsdkVarType.Int);
        b.AddVar("CarIdxPosition", IrsdkVarType.Int, count: cars);
        b.AddVar("CarIdxLap", IrsdkVarType.Int, count: cars);
        b.AddVar("CarIdxLapDistPct", IrsdkVarType.Float, count: cars);
        b.AddVar("CarIdxLastLapTime", IrsdkVarType.Float, count: cars);
        b.AddVar("CarIdxBestLapTime", IrsdkVarType.Float, count: cars);
        b.AddVar("CarIdxOnPitRoad", IrsdkVarType.Bool, count: cars);
        return b;
    }

    private static IracingSessionInfo FieldOf(int cars, int playerCarIdx) => new()
    {
        SessionInfo = new SessionInfoSection { Sessions = [new SessionEntry { SessionNum = 0, SessionType = "Race" }] },
        DriverInfo = new DriverInfoSection
        {
            DriverCarIdx = playerCarIdx,
            Drivers = Enumerable.Range(0, cars).Select(i => new DriverEntry
            {
                CarIdx = i,
                UserName = $"Driver {i}",
                CarNumber = i.ToString(),
                CarID = 1,
                CarClassID = 100,
                CarClassEstLapTime = 90,
                IRating = 2000 + i,
                LicString = "A 3.50",
            }).ToList(),
        },
    };

    /// <summary>Nine cars strung out along the track, all on the same lap.</summary>
    private static TelemetrySnapshot NineCarsOnTrack() =>
        TestSnapshotFactory.Build(FieldVars(9), w =>
        {
            w.SetInt("SessionNum", 0);
            w.SetIntArray("CarIdxPosition", [1, 2, 3, 4, 5, 6, 7, 8, 9]);
            w.SetIntArray("CarIdxLap", [10, 10, 10, 10, 10, 10, 10, 10, 10]);
            w.SetFloatArray("CarIdxLapDistPct", [0.8f, 0.7f, 0.6f, 0.5f, 0.4f, 0.3f, 0.2f, 0.1f, 0.05f]);
            w.SetFloatArray("CarIdxLastLapTime", [95f, 95f, 95f, 95f, 95f, 95f, 95f, 95f, 95f]);
            w.SetFloatArray("CarIdxBestLapTime", [94f, 93f, 92f, 91f, 90f, 94f, 94f, 94f, 94f]);
        });

    [Theory]
    [InlineData(2, 5)]
    [InlineData(3, 7)]
    [InlineData(4, 9)]
    public void BuildRelative_ShowsTheConfiguredNumberOfDriversEachSide(int eachSide, int expectedRows)
    {
        var rows = StandingsBuilder.BuildRelative(NineCarsOnTrack(), FieldOf(9, 4), eachSide);

        Assert.Equal(expectedRows, rows.Count);
        Assert.True(rows.OfType<RelativeRow>().ToList()[eachSide].IsPlayer);
    }

    [Fact]
    public void BuildRelative_RowCountStaysConstantWhereverThePlayerRuns()
    {
        // The whole point of reserving slots: the widget must not resize mid-race as cars drift in
        // and out of the window.
        var counts = Enumerable.Range(0, 9)
            .Select(p => StandingsBuilder.BuildRelative(NineCarsOnTrack(), FieldOf(9, p), maxEachSide: 3).Count)
            .Distinct();

        Assert.Single(counts);
    }

    [Fact]
    public void BuildRelative_MostOfTheFieldInTheGarage_ReservesTheRemainingSlots()
    {
        var snapshot = TestSnapshotFactory.Build(FieldVars(9), w =>
        {
            w.SetInt("SessionNum", 0);
            w.SetIntArray("CarIdxLap", [10, 10, 10, -1, -1, -1, -1, -1, -1]);
            w.SetFloatArray("CarIdxLapDistPct", [0.6f, 0.5f, 0.4f, -1f, -1f, -1f, -1f, -1f, -1f]);
            w.SetFloatArray("CarIdxLastLapTime", [95f, 95f, 95f, -1f, -1f, -1f, -1f, -1f, -1f]);
            w.SetFloatArray("CarIdxBestLapTime", [94f, 93f, 92f, -1f, -1f, -1f, -1f, -1f, -1f]);
        });

        var rows = StandingsBuilder.BuildRelative(snapshot, FieldOf(9, 1), maxEachSide: 4);

        Assert.Equal(9, rows.Count);
        Assert.Equal(3, rows.OfType<RelativeRow>().Count());
        Assert.Equal(6, rows.OfType<RelativePlaceholderRow>().Count());
        Assert.True(Assert.IsType<RelativeRow>(rows[4]).IsPlayer); // still the middle row
    }

    [Fact]
    public void BuildRelative_FewCarsAhead_PlayerStaysInTheMiddleRow()
    {
        // One car ahead of the player (1), three behind, three slots each side: the two empty slots
        // go above, not below, so the player's row doesn't move up the table.
        var snapshot = TestSnapshotFactory.Build(FieldVars(5), w =>
        {
            w.SetInt("SessionNum", 0);
            w.SetIntArray("CarIdxLap", [10, 10, 10, 10, 10]);
            w.SetFloatArray("CarIdxLapDistPct", [0.60f, 0.55f, 0.50f, 0.45f, 0.40f]);
            w.SetFloatArray("CarIdxLastLapTime", [95f, 95f, 95f, 95f, 95f]);
        });

        var rows = StandingsBuilder.BuildRelative(snapshot, FieldOf(5, 1), maxEachSide: 3);

        Assert.Equal(7, rows.Count);
        Assert.IsType<RelativePlaceholderRow>(rows[0]);
        Assert.IsType<RelativePlaceholderRow>(rows[1]);
        Assert.Equal(0, Assert.IsType<RelativeRow>(rows[2]).CarIdx);
        Assert.True(Assert.IsType<RelativeRow>(rows[3]).IsPlayer);
        Assert.Equal([2, 3, 4], rows.Skip(4).Cast<RelativeRow>().Select(r => r.CarIdx));
    }

    [Fact]
    public void BuildRelative_SessionSmallerThanTheWindow_StillReservesEverySlot()
    {
        // A two-car session with four slots each side keeps the full nine rows, the player in the
        // middle: the widget holds the size it was laid out at, alone on track or not.
        var snapshot = TestSnapshotFactory.Build(FieldVars(9), w =>
        {
            w.SetInt("SessionNum", 0);
            w.SetIntArray("CarIdxLap", [10, 10, -1, -1, -1, -1, -1, -1, -1]);
            w.SetFloatArray("CarIdxLapDistPct", [0.5f, 0.4f, -1f, -1f, -1f, -1f, -1f, -1f, -1f]);
            w.SetFloatArray("CarIdxLastLapTime", [95f, 95f, -1f, -1f, -1f, -1f, -1f, -1f, -1f]);
            w.SetFloatArray("CarIdxBestLapTime", [94f, 93f, -1f, -1f, -1f, -1f, -1f, -1f, -1f]);
        });

        var rows = StandingsBuilder.BuildRelative(snapshot, FieldOf(2, 0), maxEachSide: 4);

        Assert.Equal(9, rows.Count);
        Assert.True(Assert.IsType<RelativeRow>(rows[4]).IsPlayer);
        Assert.Equal(1, Assert.IsType<RelativeRow>(rows[5]).CarIdx);
        Assert.Equal(7, rows.OfType<RelativePlaceholderRow>().Count());
    }

    [Fact]
    public void BuildRelative_AloneOnTrack_KeepsTheFullWindow()
    {
        var snapshot = TestSnapshotFactory.Build(FieldVars(1), w =>
        {
            w.SetInt("SessionNum", 0);
            w.SetIntArray("CarIdxLap", [10]);
            w.SetFloatArray("CarIdxLapDistPct", [0.5f]);
            w.SetFloatArray("CarIdxLastLapTime", [95f]);
        });

        var rows = StandingsBuilder.BuildRelative(snapshot, FieldOf(1, 0), maxEachSide: 3);

        Assert.Equal(7, rows.Count);
        Assert.True(Assert.IsType<RelativeRow>(rows[3]).IsPlayer);
        Assert.Equal(6, rows.OfType<RelativePlaceholderRow>().Count());
    }

    [Fact]
    public void BuildRelative_CarriesEveryColumnStandingsDoes()
    {
        var me = StandingsBuilder.BuildRelative(NineCarsOnTrack(), FieldOf(9, 4), maxEachSide: 2)
            .OfType<RelativeRow>().Single(r => r.IsPlayer);

        Assert.Equal(2004, me.IRating);
        Assert.Equal("A 3.50", me.LicStringDisplay);
        Assert.Equal("10L", me.LapDisplay);
        Assert.Equal("1:30.000", me.BestLapDisplay);
        Assert.Equal("1:35.000", me.LastLapDisplay);
        Assert.Equal("Driver 4", me.Name);
        Assert.True(me.IsSessionFastestLap);
        Assert.Equal("0.0", me.GapDisplay); // the player's own gap to themselves: the reference point
    }

    [Theory]
    [InlineData("Open Practice")]
    [InlineData("Race")]
    public void BuildRelative_TakesPositionFromTheStandingsOrder(string sessionType)
    {
        // Regression test for "POS reads 0 in Relative but is right in Standings". iRacing only
        // assigns CarIdxPosition in scored sessions — it stays at 0 right through practice — while
        // Standings computes its own running order. Relative now shares that order, which also
        // stops the two widgets ever disagreeing about the same driver.
        var snapshot = TestSnapshotFactory.Build(FieldVars(5), w =>
        {
            w.SetInt("SessionNum", 0);
            w.SetIntArray("CarIdxPosition", [0, 0, 0, 0, 0]); // unscored, exactly as practice reports
            w.SetIntArray("CarIdxLap", [10, 10, 10, 10, 10]);
            w.SetFloatArray("CarIdxLapDistPct", [0.8f, 0.6f, 0.4f, 0.2f, 0.1f]);
            w.SetFloatArray("CarIdxLastLapTime", [95f, 96f, 97f, 98f, 99f]);
            w.SetFloatArray("CarIdxBestLapTime", [90f, 91f, 92f, 93f, 94f]);
        });

        var session = FieldOf(5, playerCarIdx: 2);
        session.SessionInfo!.Sessions[0].SessionType = sessionType;

        var standings = StandingsBuilder.BuildStandings(snapshot, session, new SessionBestLapTracker());
        var relative = StandingsBuilder.BuildRelative(snapshot, session, maxEachSide: 4, standings)
            .OfType<RelativeRow>().ToList();

        Assert.DoesNotContain(relative, r => r.PositionDisplay == "0");
        foreach (var row in relative)
        {
            Assert.Equal(standings.Single(s => s.CarIdx == row.CarIdx).PositionDisplay, row.PositionDisplay);
        }
    }

    [Fact]
    public void BuildRelative_OutsideARaceWithNoStandingsOrderYet_FallsBackToIracingsOwnPosition()
    {
        // In a race Relative works the order out itself; in qualifying it is the fastest-lap ranking,
        // which only Standings has, so before its first rebuild iRacing's own figure stands in.
        var snapshot = TestSnapshotFactory.Build(FieldVars(5), w =>
        {
            w.SetInt("SessionNum", 0);
            w.SetIntArray("CarIdxPosition", [3, 1, 2, 4, 5]);
            w.SetIntArray("CarIdxLap", [10, 10, 10, 10, 10]);
            w.SetFloatArray("CarIdxLapDistPct", [0.8f, 0.6f, 0.4f, 0.2f, 0.1f]);
            w.SetFloatArray("CarIdxLastLapTime", [95f, 96f, 97f, 98f, 99f]);
            w.SetFloatArray("CarIdxBestLapTime", [90f, 91f, 92f, 93f, 94f]);
        });

        var session = FieldOf(5, 2);
        session.SessionInfo!.Sessions[0].SessionType = "Lone Qualify";

        var relative = StandingsBuilder.BuildRelative(snapshot, session, maxEachSide: 4)
            .OfType<RelativeRow>().ToList();

        Assert.Equal("1", relative.Single(r => r.CarIdx == 1).PositionDisplay);
    }

    private static TelemetrySnapshot LappingTraffic() =>
        TestSnapshotFactory.Build(FieldVars(5), w =>
        {
            // Player (2) is at 10.5 laps. Race distance, not track order, decides the relation.
            w.SetInt("SessionNum", 0);
            w.SetIntArray("CarIdxLap", [11, 10, 10, 9, 10]);
            w.SetFloatArray("CarIdxLapDistPct", [0.3f, 0.9f, 0.5f, 0.8f, 0.1f]);
            w.SetFloatArray("CarIdxLastLapTime", [90f, 90f, 90f, 90f, 90f]);
            w.SetFloatArray("CarIdxBestLapTime", [90f, 90f, 90f, 90f, 90f]);
        });

    [Fact]
    public void BuildRelative_Race_MarksLappedAndLappingCarsByRaceDistance()
    {
        var relative = StandingsBuilder.BuildRelative(LappingTraffic(), FieldOf(5, 2), maxEachSide: 4)
            .OfType<RelativeRow>().ToDictionary(r => r.CarIdx, r => r.LapRelation);

        Assert.Equal(LapRelation.Lapping, relative[0]); // +0.8: behind on track, about to lap the player
        Assert.Equal(LapRelation.SameLap, relative[1]); // +0.4
        Assert.Equal(LapRelation.SameLap, relative[2]); // the player
        Assert.Equal(LapRelation.Lapped, relative[3]);  // -0.7: up the road, a lap down
        Assert.Equal(LapRelation.SameLap, relative[4]); // -0.4
    }

    [Fact]
    public void BuildRelative_LappedCarRightBehind_SitsBehindOnTheRoadButALapDownInTheRace()
    {
        // Car 1 is 2% of a lap behind the player on the road, a lap down. The fold puts it right
        // behind; the lap relation comes from race distance and the position from the
        // classification, where it is last.
        var snapshot = TestSnapshotFactory.Build(FieldVars(3), w =>
        {
            w.SetInt("SessionNum", 0);
            w.SetIntArray("CarIdxPosition", [1, 3, 2]);
            w.SetIntArray("CarIdxLap", [10, 9, 10]);
            w.SetFloatArray("CarIdxLapDistPct", [0.50f, 0.48f, 0.20f]);
            w.SetFloatArray("CarIdxLastLapTime", [90f, 90f, 90f]);
        });
        var session = FieldOf(3, playerCarIdx: 0);
        var standings = StandingsBuilder.BuildStandings(snapshot, session, new SessionBestLapTracker());

        var relative = StandingsBuilder.BuildRelative(snapshot, session, maxEachSide: 4, standings)
            .OfType<RelativeRow>().ToDictionary(r => r.CarIdx);

        Assert.Equal(1.8, relative[1].GapSeconds, precision: 3); // just behind on the road
        Assert.Equal(LapRelation.Lapped, relative[1].LapRelation);
        Assert.Equal(3, relative[1].Position);
        Assert.Equal(2, relative[2].Position);
    }

    /// <summary>The player (0) has just passed car 1 mid-lap; car 2, another class, leads. iRacing's
    /// official order still has the player behind car 1 until the line.</summary>
    private static TelemetrySnapshot PassBeforeTheLine(int sessionState)
    {
        var builder = FieldVars(3);
        builder.AddVar("SessionState", IrsdkVarType.Int);
        return TestSnapshotFactory.Build(builder, w =>
        {
            w.SetInt("SessionNum", 0);
            w.SetInt("SessionState", sessionState);
            w.SetIntArray("CarIdxPosition", [3, 2, 1]);
            w.SetIntArray("CarIdxLap", [10, 10, 10]);
            w.SetFloatArray("CarIdxLapDistPct", [0.53f, 0.52f, 0.80f]);
        });
    }

    private static IracingSessionInfo PassSession()
    {
        var session = FieldOf(3, playerCarIdx: 0);
        session.DriverInfo!.Drivers[2].CarClassID = 200;
        return session;
    }

    [Fact]
    public void BuildRelative_WhileRacing_PositionFollowsAPassBeforeTheLine()
    {
        var snapshot = PassBeforeTheLine(sessionState: 4);
        var session = PassSession();
        var standings = StandingsBuilder.BuildStandings(snapshot, session, new SessionBestLapTracker());

        var relative = StandingsBuilder.BuildRelative(snapshot, session, maxEachSide: 4, standings)
            .OfType<RelativeRow>().ToDictionary(r => r.CarIdx);

        Assert.Equal((2, 1), (relative[0].Position, relative[0].ClassPosition));
        Assert.Equal((3, 2), (relative[1].Position, relative[1].ClassPosition));
        Assert.Equal((1, 1), (relative[2].Position, relative[2].ClassPosition));
        // Standings keeps the official order until the line.
        Assert.Equal([2, 1, 0], standings.Select(s => s.CarIdx));
    }

    [Theory]
    [InlineData(3)] // formation lap
    [InlineData(5)] // chequered flag
    public void BuildRelative_OutsideRacing_PositionIsTheOfficialOne(int sessionState)
    {
        var snapshot = PassBeforeTheLine(sessionState);
        var session = PassSession();
        var standings = StandingsBuilder.BuildStandings(snapshot, session, new SessionBestLapTracker());

        var relative = StandingsBuilder.BuildRelative(snapshot, session, maxEachSide: 4, standings)
            .OfType<RelativeRow>().ToDictionary(r => r.CarIdx);

        Assert.Equal(3, relative[0].Position);
        Assert.Equal(2, relative[1].Position);
    }

    [Fact]
    public void BuildRelative_OutsideARace_MarksNobodyAsLapped()
    {
        var session = FieldOf(5, 2);
        session.SessionInfo!.Sessions[0].SessionType = "Open Practice";

        var relative = StandingsBuilder.BuildRelative(LappingTraffic(), session, maxEachSide: 4).OfType<RelativeRow>();

        Assert.All(relative, r => Assert.Equal(LapRelation.SameLap, r.LapRelation));
    }

    private static TelemetrySnapshot RaceAt(int[] laps, float[] pcts) =>
        TestSnapshotFactory.Build(FieldVars(laps.Length), w =>
        {
            w.SetInt("SessionNum", 0);
            w.SetIntArray("CarIdxLap", laps);
            w.SetFloatArray("CarIdxLapDistPct", pcts);
            w.SetFloatArray("CarIdxLastLapTime", laps.Select(_ => 50f).ToArray());
        });

    [Fact]
    public void BuildRelative_OpeningLap_WholeFieldLappedAtOnce_IsTakenForAMiscountedLap()
    {
        // Rallycross start: iRacing counts the player (0) a lap too many, so the cars bunched up
        // around them all read a lap down. Nobody is marked: it was the whole Relative in blue.
        var snapshot = RaceAt([2, 0, 1, 1], [0.05f, 0.98f, 0.10f, 0.02f]);
        OpeningLapLapped? reported = null;

        var relative = StandingsBuilder.BuildRelative(snapshot, FieldOf(4, 0), maxEachSide: 4, onOpeningLapLapped: l => reported = l)
            .OfType<RelativeRow>();

        Assert.All(relative, r => Assert.Equal(LapRelation.SameLap, r.LapRelation));
        Assert.True(reported?.LapCountDoubted);
        Assert.Equal((3, 3), (reported!.Lapped, reported.OnTrack));
        Assert.Equal(3, reported.Cars.Count);
    }

    [Fact]
    public void BuildRelative_RallycrossStart_CarsStillOnTheGridAreNotLapped()
    {
        // Logged live at Phoenix rallycross (2026-11-09): the player (2) has just crossed onto lap 1.
        // Car 1 is still on the off-track grid, which iRacing reads at ~0.5 of lap 0; car 4 is about
        // to cross; car 5 has crossed but still reads lap 0.
        var snapshot = RaceAt([1, 0, 1, 1, 0, 0], [0.010f, 0.505f, 0.040f, 0.002f, 0.999f, 0.008f]);
        OpeningLapLapped? reported = null;

        var relative = StandingsBuilder.BuildRelative(snapshot, FieldOf(6, 2), maxEachSide: 5, onOpeningLapLapped: l => reported = l)
            .OfType<RelativeRow>();

        Assert.All(relative, r => Assert.Equal(LapRelation.SameLap, r.LapRelation));
        Assert.Null(reported);
    }

    [Fact]
    public void BuildRelative_PaceLaps_LapCountFlippingAtTheLine_MarksNobody()
    {
        // Lanier pace laps (.ibt 2026-11-09): crossing the line sets the lap to 1 and it drops back to
        // 0 some 5 s later, around 0.1–0.16. The player (0) on pole has just dropped back; the cars
        // behind have just crossed and read lap 1, which made them look about to lap the player.
        var snapshot = RaceAt([0, 1, 1, 0], [0.12f, 0.06f, 0.01f, 0.95f]);

        var relative = StandingsBuilder.BuildRelative(snapshot, FieldOf(4, 0), maxEachSide: 4)
            .OfType<RelativeRow>();

        Assert.All(relative, r => Assert.Equal(LapRelation.SameLap, r.LapRelation));
    }

    [Fact]
    public void BuildRelative_CarThatNeverLeftTheGrid_IsLappedOnceThePlayerIsALapUp()
    {
        var snapshot = RaceAt([2, 0], [0.30f, 0.505f]);

        var relative = StandingsBuilder.BuildRelative(snapshot, FieldOf(2, 0), maxEachSide: 4)
            .OfType<RelativeRow>().ToDictionary(r => r.CarIdx, r => r.LapRelation);

        Assert.Equal(LapRelation.Lapped, relative[1]);
    }

    [Fact]
    public void BuildRelative_OpeningLaps_ACarLappedForRealIsStillMarked()
    {
        // Lap 2: car 3 was towed on lap 1 and sits at 0.6 laps; the others are racing the player.
        var snapshot = RaceAt([2, 2, 2, 0], [0.70f, 0.65f, 0.60f, 0.60f]);
        OpeningLapLapped? reported = null;

        var relative = StandingsBuilder.BuildRelative(snapshot, FieldOf(4, 0), maxEachSide: 4, onOpeningLapLapped: l => reported = l)
            .OfType<RelativeRow>().ToDictionary(r => r.CarIdx, r => r.LapRelation);

        Assert.Equal(LapRelation.Lapped, relative[3]);
        Assert.Equal(LapRelation.SameLap, relative[1]);
        Assert.False(reported?.LapCountDoubted);
    }

    [Fact]
    public void BuildRelative_OpeningLaps_PlayerTowedOnLapOne_StillSeesTheCarsLappingThem()
    {
        // The player (0) rejoins at 1.3 laps; the leaders are on lap 2 and 3, car 3 is another
        // straggler just ahead on the road.
        var snapshot = RaceAt([1, 2, 3, 1], [0.30f, 0.90f, 0.20f, 0.50f]);
        OpeningLapLapped? reported = null;

        var relative = StandingsBuilder.BuildRelative(snapshot, FieldOf(4, 0), maxEachSide: 4, onOpeningLapLapped: l => reported = l)
            .OfType<RelativeRow>().ToDictionary(r => r.CarIdx, r => r.LapRelation);

        Assert.Equal(LapRelation.Lapping, relative[1]); // 2.9: 1.6 laps up
        Assert.Equal(LapRelation.Lapping, relative[2]);
        Assert.Equal(LapRelation.SameLap, relative[3]); // 2.1: 0.8 up, but...
        Assert.Null(reported); // nobody reads as lapped by the player
    }

    [Fact]
    public void BuildRelative_PastTheOpeningLaps_WholeFieldLappedIsMarked()
    {
        // A small field the player has lapped entirely by lap 9.
        var snapshot = RaceAt([9, 8, 8], [0.50f, 0.40f, 0.20f]);

        var relative = StandingsBuilder.BuildRelative(snapshot, FieldOf(3, 0), maxEachSide: 4)
            .OfType<RelativeRow>().ToDictionary(r => r.CarIdx, r => r.LapRelation);

        Assert.Equal(LapRelation.Lapped, relative[1]);
        Assert.Equal(LapRelation.Lapped, relative[2]);
    }

    private static List<StandingsRow> MakeRows(bool isMultiClass, params (int carIdx, bool isPlayer, int classId, string className, int position)[] specs) =>
    specs.Select(s => new StandingsRow
        {
            CarIdx = s.carIdx,
            Position = s.position,
            ClassPosition = 1,
            Name = $"Driver{s.carIdx}",
            CarNumber = s.carIdx.ToString(),
            IsPlayer = s.isPlayer,
            OnPitRoad = false,
            CurrentLap = 1,
            GapToLeaderSeconds = 0,
            LastLapTime = 0,
            BestLapTime = 0,
            IsMultiClass = isMultiClass,
            IRating = 0,
            LicString = "",
            IRatingDelta = 0,
            IsSessionFastestLap = false,
            CarClassID = s.classId,
            CarClassName = s.className,
        }).ToList();

    [Fact]
    public void GroupForDisplay_SingleClass_PassesThroughUnchanged()
    {
        var rows = MakeRows(isMultiClass: false, (0, true, 100, "GT3", 1), (1, false, 100, "GT3", 2));

        var display = StandingsBuilder.GroupForDisplay(rows);

        Assert.Equal(2, display.Count);
        Assert.All(display, item => Assert.IsType<StandingsRow>(item));
    }

    [Fact]
    public void GroupForDisplay_MultiClass_PlayerClassShowsAllRows_OthersCappedAtLimit()
    {
        var rows = MakeRows(
            isMultiClass: true,
            (0, true, 100, "GT3", 1),
            (1, false, 100, "GT3", 3),
            (2, false, 100, "GT3", 5),
            (3, false, 100, "GT3", 7),
            (4, false, 100, "GT3", 9),
            (5, false, 100, "GT3", 11),
            (6, false, 100, "GT3", 13), // player's class: 7 cars total, none capped
            (7, false, 200, "LMP2", 2),
            (8, false, 200, "LMP2", 4),
            (9, false, 200, "LMP2", 6),
            (10, false, 200, "LMP2", 8),
            (11, false, 200, "LMP2", 10),
            (12, false, 200, "LMP2", 12) // other class: 6 cars, should cap to 5
        );

        var display = StandingsBuilder.GroupForDisplay(rows, otherClassLimit: 5);

        var gt3Rows = display.OfType<StandingsRow>().Where(r => r.CarClassID == 100).ToList();
        var lmp2Rows = display.OfType<StandingsRow>().Where(r => r.CarClassID == 200).ToList();
        Assert.Equal(7, gt3Rows.Count);
        Assert.Equal(5, lmp2Rows.Count);

        var headers = display.OfType<StandingsHeaderRow>().ToList();
        Assert.Equal(2, headers.Count);
        Assert.Equal("GT3", headers[0].ClassName);
        Assert.Equal("LMP2", headers[1].ClassName);
    }

    [Fact]
    public void GroupForDisplay_PlayerClassBlockComesFirst_RegardlessOfOverallPosition()
    {
        // Player is in the slower class (running further back overall) — their class block should
        // still be the first thing shown, ahead of the other class that's actually leading the race.
        var rows = MakeRows(
            isMultiClass: true,
            (0, false, 200, "LMP2", 1),
            (1, true, 100, "GT3", 2),
            (2, false, 100, "GT3", 4)
        );

        var display = StandingsBuilder.GroupForDisplay(rows);

        var firstHeader = display.OfType<StandingsHeaderRow>().First();
        Assert.Equal("GT3", firstHeader.ClassName);
    }

    private static List<StandingsRow> MakeField(int size, int playerPosition) =>
        MakeRows(
            isMultiClass: false,
            Enumerable.Range(1, size)
                .Select(pos => (carIdx: pos, isPlayer: pos == playerPosition, classId: 100, className: "GT3", position: pos))
                .ToArray());

    [Fact]
    public void BuildFocusedView_MidfieldPlayer_PinsTopThreeAndCentresTheBlockOnThePlayer()
    {
        var display = StandingsBuilder.BuildFocusedView(MakeField(30, playerPosition: 15), maxDynamicDrivers: 4);

        // Top 3, a separator, then P13..P17 — four drivers around the player, two each side.
        Assert.Equal([1, 2, 3], display.OfType<StandingsRow>().Take(3).Select(r => r.Position));
        Assert.Single(display.OfType<StandingsSeparatorRow>());
        Assert.Equal([13, 14, 15, 16, 17], display.OfType<StandingsRow>().Skip(3).Select(r => r.Position));
    }

    [Fact]
    public void BuildFocusedView_OddCountAroundThePlayer_PutsTheExtraDriverBehind()
    {
        var display = StandingsBuilder.BuildFocusedView(MakeField(30, playerPosition: 15), maxDynamicDrivers: 5);

        Assert.Equal([13, 14, 15, 16, 17, 18], display.OfType<StandingsRow>().Skip(3).Select(r => r.Position));
    }

    [Fact]
    public void BuildFocusedView_SeparatorReportsHowManyCarsAreSkipped()
    {
        var display = StandingsBuilder.BuildFocusedView(MakeField(30, playerPosition: 15), maxDynamicDrivers: 5);

        // P4..P12 fall in the gap between the podium and the block starting at P13.
        Assert.Equal(9, display.OfType<StandingsSeparatorRow>().Single().SkippedCount);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    [InlineData(6, false)] // the block starts at P4
    [InlineData(7, false)] // at P5: P4 is listed rather than counted
    [InlineData(8, true)]  // at P6: P4 and P5 are skipped
    public void BuildFocusedView_BreaksAfterThePodium_OnlyWhenCarsAreSkipped(int playerPosition, bool breaks)
    {
        var display = StandingsBuilder.BuildFocusedView(MakeField(30, playerPosition), maxDynamicDrivers: 4);

        Assert.Equal(breaks, display.OfType<StandingsSeparatorRow>().Any());
        Assert.Equal(9, display.Count);
        var positions = display.OfType<StandingsRow>().Select(r => r.Position).ToList();
        Assert.Contains(playerPosition, positions);
        if (!breaks)
        {
            Assert.Equal(Enumerable.Range(1, 9), positions);
        }
    }

    [Fact]
    public void BuildFocusedView_PlayerInsideTopThree_ShowsNoDriverTwice()
    {
        var display = StandingsBuilder.BuildFocusedView(MakeField(30, playerPosition: 2), maxDynamicDrivers: 4);

        var positions = display.OfType<StandingsRow>().Select(r => r.Position).ToList();
        Assert.Equal(positions.Distinct(), positions);
        // The block can't reach above P4, so it simply continues from there, with no break: nobody
        // is skipped. The break's line goes to one more car.
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 9], positions);
        Assert.Empty(display.OfType<StandingsSeparatorRow>());
    }

    [Fact]
    public void BuildFocusedView_PlayerLast_SlidesTheBlockBackInsteadOfShrinkingIt()
    {
        var display = StandingsBuilder.BuildFocusedView(MakeField(30, playerPosition: 30), maxDynamicDrivers: 4);

        // Same row count as any other position — the widget must not change height just because the
        // window ran out of field behind the player.
        Assert.Equal([26, 27, 28, 29, 30], display.OfType<StandingsRow>().Skip(3).Select(r => r.Position));
    }

    [Fact]
    public void BuildFocusedView_FieldSmallerThanTheBlock_ListsEveryoneWithNothingPadded()
    {
        var display = StandingsBuilder.BuildFocusedView(MakeField(6, playerPosition: 5), maxDynamicDrivers: 9);

        Assert.Equal([1, 2, 3, 4, 5, 6], display.OfType<StandingsRow>().Select(r => r.Position));
        Assert.Empty(display.OfType<StandingsSeparatorRow>());
    }

    [Fact]
    public void BuildFocusedView_SingleDriverSession_IsExactlyOneRow()
    {
        var display = StandingsBuilder.BuildFocusedView(MakeField(1, playerPosition: 1), maxDynamicDrivers: 7);

        Assert.Equal(1, display.OfType<StandingsRow>().Single().Position);
        Assert.Empty(display.OfType<StandingsSeparatorRow>());
    }

    [Fact]
    public void BuildFocusedView_EmptyField_ReturnsNothing()
    {
        Assert.Empty(StandingsBuilder.BuildFocusedView([], maxDynamicDrivers: 7));
    }

    [Fact]
    public void BuildFocusedView_Spectating_FallsBackToTheCarsBehindThePodium()
    {
        // Nobody flagged as the player: still a usable view rather than an empty dynamic block.
        var display = StandingsBuilder.BuildFocusedView(MakeField(30, playerPosition: -1), maxDynamicDrivers: 3);

        Assert.Equal([4, 5, 6, 7, 8], display.OfType<StandingsRow>().Skip(3).Select(r => r.Position));
    }

    [Fact]
    public void BuildFocusedView_RowCountStaysConstantAcrossPlayerPositions()
    {
        // The whole point of sliding rather than shrinking the window: no size change as the player
        // moves up and down the order mid-race.
        var counts = Enumerable.Range(1, 30)
            .Select(pos => StandingsBuilder.BuildFocusedView(MakeField(30, pos), maxDynamicDrivers: 7).Count)
            .Distinct();

        Assert.Single(counts);
    }

    [Fact]
    public void ComputeStrengthOfField_UniformField_EqualsThatSharedIRating()
    {
        // Self-consistency check baked into iRacing's own published SOF formula: a field where
        // every driver carries the exact same iRating must produce that same number as the SOF.
        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers =
                [
                    new DriverEntry { CarIdx = 0, UserName = "Driver0", CarNumber = "0", IRating = 2500 },
                    new DriverEntry { CarIdx = 1, UserName = "Driver1", CarNumber = "1", IRating = 2500 },
                    new DriverEntry { CarIdx = 2, UserName = "Driver2", CarNumber = "2", IRating = 2500 },
                ],
            },
        };

        var sof = StandingsBuilder.ComputeStrengthOfField(session);

        Assert.Equal(2500, sof, precision: 3);
    }

    [Fact]
    public void ComputeStrengthOfField_NoRatedDrivers_ReturnsZero()
    {
        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers = [new DriverEntry { CarIdx = 0, UserName = "Driver0", CarNumber = "0" }],
            },
        };

        var sof = StandingsBuilder.ComputeStrengthOfField(session);

        Assert.Equal(0, sof);
    }

    [Fact]
    public void BuildStandings_HigherIRatingDriverFinishingAhead_GainsIRating()
    {
        // A lower-rated driver beating a field of higher-rated drivers should show a positive
        // delta; those higher-rated drivers they beat should show negative deltas.
        var builder = StandingsVars();
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxPosition", [1, 2, 3, 0]);
            w.SetIntArray("CarIdxLap", [5, 5, 5, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.3f, 0.2f, 0.1f, 0]);
            w.SetFloatArray("CarIdxLastLapTime", [90f, 90f, 90f, 0]);
        });

        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers =
                [
                    new DriverEntry { CarIdx = 0, UserName = "Underdog", CarNumber = "7", IRating = 1500 },
                    new DriverEntry { CarIdx = 1, UserName = "Mid", CarNumber = "8", IRating = 3000 },
                    new DriverEntry { CarIdx = 2, UserName = "Top", CarNumber = "9", IRating = 4500 },
                ],
            },
        };

        var rows = StandingsBuilder.BuildStandings(snapshot, session);

        var underdog = rows.Single(r => r.CarIdx == 0);
        var top = rows.Single(r => r.CarIdx == 2);
        Assert.Equal(1, underdog.Position); // furthest along -> leading
        Assert.True(underdog.IRatingDelta > 0, "lower-rated driver leading a stronger field should gain");
        Assert.True(top.IRatingDelta < 0, "higher-rated driver finishing last should lose");
    }

    [Fact]
    public void BuildStandings_UnratedDrivers_GetZeroIRatingDelta()
    {
        var builder = StandingsVars();
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxPosition", [1, 0, 0, 0]);
            w.SetIntArray("CarIdxLap", [5, 0, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.3f, 0, 0, 0]);
        });

        var session = new IracingSessionInfo
        {
            DriverInfo = new DriverInfoSection
            {
                DriverCarIdx = 0,
                Drivers = [new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7", IRating = 0 }],
            },
        };

        var rows = StandingsBuilder.BuildStandings(snapshot, session);

        Assert.Equal(0, Assert.Single(rows).IRatingDelta);
    }

    private const uint BlackFlagBit = 0x00010000;
    private const uint MeatballBit = 0x00100000;

    private static IracingSessionInfo PenaltySession() => new()
    {
        DriverInfo = new DriverInfoSection
        {
            DriverCarIdx = 0,
            Drivers =
            [
                new DriverEntry { CarIdx = 0, UserName = "Me", CarNumber = "7" },
                new DriverEntry { CarIdx = 1, UserName = "Black", CarNumber = "8" },
                new DriverEntry { CarIdx = 2, UserName = "Meatball", CarNumber = "9" },
                new DriverEntry { CarIdx = 3, UserName = "Both", CarNumber = "10" },
            ],
        },
    };

    private static TelemetrySnapshot PenaltySnapshot(SyntheticMemoryBuilder builder, uint ownFlags = 0)
    {
        builder.AddVar("CarIdxSessionFlags", IrsdkVarType.BitField, count: 4);
        builder.AddVar("SessionFlags", IrsdkVarType.BitField);
        return TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxLap", [5, 5, 5, 5]);
            w.SetFloatArray("CarIdxLapDistPct", [0.4f, 0.3f, 0.2f, 0.1f]);
            w.SetFloatArray("CarIdxLastLapTime", [90f, 90f, 90f, 90f]);
            w.SetIntArray("CarIdxSessionFlags", [0, unchecked((int)BlackFlagBit), unchecked((int)MeatballBit), unchecked((int)(BlackFlagBit | MeatballBit))]);
            w.SetBitField("SessionFlags", ownFlags);
        });
    }

    [Fact]
    public void BuildStandings_PerCarPenaltyFlags_ShowBlackAndMeatballIndependently()
    {
        var rows = StandingsBuilder.BuildStandings(PenaltySnapshot(StandingsVars()), PenaltySession());

        Assert.False(rows.Single(r => r.CarIdx == 0).HasBlackFlag);
        Assert.False(rows.Single(r => r.CarIdx == 0).HasMeatballFlag);
        Assert.True(rows.Single(r => r.CarIdx == 1).HasBlackFlag);
        Assert.False(rows.Single(r => r.CarIdx == 1).HasMeatballFlag);
        Assert.False(rows.Single(r => r.CarIdx == 2).HasBlackFlag);
        Assert.True(rows.Single(r => r.CarIdx == 2).HasMeatballFlag);
        Assert.True(rows.Single(r => r.CarIdx == 3).HasBlackFlag);
        Assert.True(rows.Single(r => r.CarIdx == 3).HasMeatballFlag);
    }

    [Fact]
    public void BuildRelative_PerCarPenaltyFlags_BothShowAtOnce()
    {
        var rows = RelativeRows(PenaltySnapshot(StandingsVars()), PenaltySession());

        var both = rows.Single(r => r.CarIdx == 3);
        Assert.True(both.HasBlackFlag);
        Assert.True(both.HasMeatballFlag);
        Assert.True(rows.Single(r => r.CarIdx == 1).HasBlackFlag);
        Assert.True(rows.Single(r => r.CarIdx == 2).HasMeatballFlag);
    }

    [Fact]
    public void BuildStandings_PlayersOwnSessionFlags_MarkThePlayerRow()
    {
        var rows = StandingsBuilder.BuildStandings(
            PenaltySnapshot(StandingsVars(), ownFlags: BlackFlagBit | MeatballBit), PenaltySession());

        var me = rows.Single(r => r.IsPlayer);
        Assert.True(me.HasBlackFlag);
        Assert.True(me.HasMeatballFlag);
        Assert.False(rows.Single(r => r.CarIdx == 2).HasBlackFlag);
    }

    [Fact]
    public void BuildStandings_NoFlagVariables_NoPenaltyBadges()
    {
        var snapshot = TestSnapshotFactory.Build(StandingsVars(), w =>
        {
            w.SetIntArray("CarIdxLap", [5, 0, 0, 0]);
            w.SetFloatArray("CarIdxLapDistPct", [0.3f, 0, 0, 0]);
        });

        var row = Assert.Single(StandingsBuilder.BuildStandings(snapshot, PenaltySession()));
        Assert.False(row.HasBlackFlag);
        Assert.False(row.HasMeatballFlag);
    }

    private const uint FurledFlagBit = 0x00080000;

    [Fact]
    public void BuildStandings_EachPenaltyBit_MapsToItsOwnFlag()
    {
        // A slow-down penalty raises the furled black flag, not the black one: the two are separate.
        var builder = StandingsVars();
        builder.AddVar("CarIdxSessionFlags", IrsdkVarType.BitField, count: 4);
        builder.AddVar("SessionFlags", IrsdkVarType.BitField);
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxLap", [5, 5, 5, 5]);
            w.SetFloatArray("CarIdxLapDistPct", [0.4f, 0.3f, 0.2f, 0.1f]);
            w.SetFloatArray("CarIdxLastLapTime", [90f, 90f, 90f, 90f]);
            w.SetIntArray("CarIdxSessionFlags",
            [
                0,
                unchecked((int)FurledFlagBit),
                unchecked((int)(BlackFlagBit | FurledFlagBit)),
                unchecked((int)(BlackFlagBit | FurledFlagBit | MeatballBit)),
            ]);
        });

        var rows = StandingsBuilder.BuildStandings(snapshot, PenaltySession()).ToDictionary(r => r.CarIdx);

        Assert.Equal((false, false, false), (rows[0].HasBlackFlag, rows[0].HasFurledFlag, rows[0].HasMeatballFlag));
        Assert.Equal((false, true, false), (rows[1].HasBlackFlag, rows[1].HasFurledFlag, rows[1].HasMeatballFlag));
        Assert.Equal((true, true, false), (rows[2].HasBlackFlag, rows[2].HasFurledFlag, rows[2].HasMeatballFlag));
        Assert.Equal((true, true, true), (rows[3].HasBlackFlag, rows[3].HasFurledFlag, rows[3].HasMeatballFlag));
    }

    [Fact]
    public void BuildRelative_PlayersOwnSlowDown_ShowsTheFurledFlag()
    {
        var builder = RelativeVars();
        builder.AddVar("SessionFlags", IrsdkVarType.BitField);
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxLap", [5, 5, 5, 5]);
            w.SetFloatArray("CarIdxLapDistPct", [0.4f, 0.3f, 0.2f, 0.1f]);
            w.SetFloatArray("CarIdxLastLapTime", [90f, 90f, 90f, 90f]);
            w.SetBitField("SessionFlags", FurledFlagBit);
        });

        var me = RelativeRows(snapshot, PenaltySession()).Single(r => r.IsPlayer);
        Assert.True(me.HasFurledFlag);
        Assert.False(me.HasBlackFlag);
    }

    [Fact]
    public void BuildRelative_LappedCarJustAhead_IsAboutToBeLapped()
    {
        // Player (2) at 10.5 laps. Car 1 is up the road by 3 s but almost a lap down: the player is
        // about to lap it. Car 3 is a lap down too, but 27 s up the road: just lapped traffic.
        var snapshot = TestSnapshotFactory.Build(FieldVars(5), w =>
        {
            w.SetInt("SessionNum", 0);
            w.SetIntArray("CarIdxLap", [10, 9, 10, 9, 10]);
            w.SetFloatArray("CarIdxLapDistPct", [0.45f, 0.53f, 0.5f, 0.8f, 0.1f]);
            w.SetFloatArray("CarIdxLastLapTime", [90f, 90f, 90f, 90f, 90f]);
            w.SetFloatArray("CarIdxBestLapTime", [90f, 90f, 90f, 90f, 90f]);
        });

        var relation = StandingsBuilder.BuildRelative(snapshot, FieldOf(5, 2), maxEachSide: 4)
            .OfType<RelativeRow>().ToDictionary(r => r.CarIdx, r => r.LapRelation);

        Assert.Equal(LapRelation.BeingLapped, relation[1]);
        Assert.Equal(LapRelation.Lapped, relation[3]);
        Assert.Equal(LapRelation.SameLap, relation[0]);
    }

    [Fact]
    public void BuildStandings_TireCompound_NamedFromTheSessionTable()
    {
        var builder = StandingsVars();
        builder.AddVar("CarIdxTireCompound", IrsdkVarType.Int, count: 4);
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxLap", [5, 5, 5, 5]);
            w.SetFloatArray("CarIdxLapDistPct", [0.4f, 0.3f, 0.2f, 0.1f]);
            w.SetIntArray("CarIdxTireCompound", [0, 1, 3, -1]);
        });
        var session = PenaltySession();
        session.DriverInfo!.DriverTires =
        [
            new DriverTireEntry { TireIndex = 0, TireCompoundType = "Hard" },
            new DriverTireEntry { TireIndex = 1, TireCompoundType = "Wet" },
        ];

        var rows = StandingsBuilder.BuildStandings(snapshot, session).ToDictionary(r => r.CarIdx);

        Assert.Equal("H", rows[0].TireCompoundLetter);
        Assert.Equal("W", rows[1].TireCompoundLetter);
        Assert.Equal("4", rows[2].TireCompoundLetter); // not in the player's table: the number, not a guess
        Assert.False(rows[3].HasTireCompound);
    }

    [Fact]
    public void BuildStandings_NoCompoundTable_ShowsNoTire()
    {
        var builder = StandingsVars();
        builder.AddVar("CarIdxTireCompound", IrsdkVarType.Int, count: 4);
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetIntArray("CarIdxLap", [5, 5, 5, 5]);
            w.SetFloatArray("CarIdxLapDistPct", [0.4f, 0.3f, 0.2f, 0.1f]);
            w.SetIntArray("CarIdxTireCompound", [0, 0, 0, 0]);
        });

        Assert.All(StandingsBuilder.BuildStandings(snapshot, PenaltySession()), r => Assert.False(r.HasTireCompound));
    }

    [Theory]
    [InlineData("Race", "RACE")]
    [InlineData("Open Qualify", "QUALIFYING")]
    [InlineData("Lone Qualify", "QUALIFYING")]
    [InlineData("Practice", "PRACTICE")]
    [InlineData("Offline Testing", "TESTING")]
    [InlineData("Warmup", "WARMUP")]
    [InlineData("Heat", "HEAT")]
    [InlineData(null, "")]
    public void SessionTypeLabel_NamesTheSessionForTheStandingsHeader(string? type, string expected)
    {
        Assert.Equal(expected, StandingsBuilder.SessionTypeLabel(type));
    }

    [Theory]
    [InlineData("GT3 Class", 1, "GT3")]
    [InlineData("LMP2", 2, "LMP2")]
    [InlineData("Class A", 3, "A")]
    [InlineData("classic cars", 4, "CLASSIC CARS")]
    [InlineData("Class", 5, "CLASS 5")]
    [InlineData("", 6, "CLASS 6")]
    public void ClassHeaderLabel_DropsTheWordClass(string name, int classId, string expected)
    {
        Assert.Equal(expected, StandingsBuilder.ClassHeaderLabel(name, classId));
    }
}
