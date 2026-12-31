using IRacingOverlay.App.ViewModels;
using IRacingOverlay.Sdk;
using IRacingOverlay.Sdk.Interop;
using IRacingOverlay.Sdk.Tests;

namespace IRacingOverlay.App.Tests;

public class IncidentBuilderTests
{
    [Fact]
    public void Build_ReadsMyIncidentCount()
    {
        var builder = new SyntheticMemoryBuilder();
        builder.AddVar("PlayerCarMyIncidentCount", IrsdkVarType.Int);
        var snapshot = TestSnapshotFactory.Build(builder, w => w.SetInt("PlayerCarMyIncidentCount", 3));

        var state = IncidentBuilder.Build(snapshot);

        Assert.Equal(3, state.MyIncidentCount);
        Assert.Null(state.TeamIncidentCount);
    }

    [Fact]
    public void Build_TeamRace_ReadsBoth()
    {
        var state = IncidentBuilder.Build(Snapshot(mine: 2, team: 9), Session(teamRacing: 1, limit: "unlimited"));

        Assert.Equal(2, state.MyIncidentCount);
        Assert.Equal(9, state.TeamIncidentCount);
        Assert.Null(state.Limit);
    }

    [Fact]
    public void Build_SoloRace_IgnoresTheTeamVariable()
    {
        var state = IncidentBuilder.Build(Snapshot(mine: 2, team: 2), Session(teamRacing: 0, limit: "17"));

        Assert.Null(state.TeamIncidentCount);
        Assert.Equal(17, state.Limit);
    }

    [Theory]
    [InlineData(4, null, IncidentSeverity.Normal)]   // no limit: never coloured
    [InlineData(20, null, IncidentSeverity.Normal)]
    [InlineData(4, 17, IncidentSeverity.Normal)]
    [InlineData(9, 17, IncidentSeverity.Warning)]
    [InlineData(14, 17, IncidentSeverity.Critical)]
    public void Severity_FollowsTheIncidentLimit(int count, int? limit, IncidentSeverity expected)
    {
        var state = new IncidentState { MyIncidentCount = count, TeamIncidentCount = null, Limit = limit };

        Assert.Equal(expected, state.Severity);
    }

    // Spa 12 h (2026-11-28): first drive-through at 50, another every 20 more, disqualified at 150.
    [Theory]
    [InlineData(0, 50)]
    [InlineData(49, 50)]
    [InlineData(50, 70)]   // reaching a threshold serves it: the next one shows
    [InlineData(69, 70)]
    [InlineData(70, 90)]
    [InlineData(129, 130)]
    [InlineData(130, 150)] // no drive-through left before the disqualification
    [InlineData(149, 150)]
    [InlineData(160, 150)]
    public void NextLimit_IsTheNextDriveThroughThenTheDisqualification(int total, int expected)
    {
        var state = new IncidentState
        {
            MyIncidentCount = 0, TeamIncidentCount = total, Limit = 150, FirstDriveThroughAt = 50, DriveThroughEvery = 20,
        };

        Assert.Equal(expected, state.NextLimit);
    }

    [Theory]
    [InlineData(24, IncidentSeverity.Normal)]
    [InlineData(25, IncidentSeverity.Warning)]  // half of 0–50
    [InlineData(40, IncidentSeverity.Critical)] // 80% of 0–50
    [InlineData(50, IncidentSeverity.Normal)]   // the drive-through served: the 50–70 stretch starts afresh
    [InlineData(60, IncidentSeverity.Warning)]
    [InlineData(66, IncidentSeverity.Critical)]
    [InlineData(150, IncidentSeverity.Critical)] // disqualified: stays red, never back to calm
    [InlineData(160, IncidentSeverity.Critical)]
    public void Severity_RunsFromTheLastThresholdToTheNext(int total, IncidentSeverity expected)
    {
        var state = new IncidentState
        {
            MyIncidentCount = total, TeamIncidentCount = null, Limit = 150, FirstDriveThroughAt = 50, DriveThroughEvery = 20,
        };

        Assert.Equal(expected, state.Severity);
    }

    [Fact]
    public void OnlyAFirstDriveThrough_ThenTheDisqualificationIsNext()
    {
        var state = new IncidentState { MyIncidentCount = 30, TeamIncidentCount = null, Limit = 40, FirstDriveThroughAt = 25 };

        Assert.Equal(40, state.NextLimit);
        Assert.Equal(IncidentSeverity.Normal, state.Severity); // 5 of the 15 from 25 to 40
    }

    [Fact]
    public void DriveThroughsWithoutALimit_KeepComing()
    {
        var state = new IncidentState
        {
            MyIncidentCount = 95, TeamIncidentCount = null, FirstDriveThroughAt = 50, DriveThroughEvery = 20,
        };

        Assert.Equal(110, state.NextLimit);
    }

    [Fact]
    public void Build_ReadsTheDriveThroughThresholds()
    {
        var session = new IracingSessionInfo
        {
            WeekendInfo = new WeekendInfoSection
            {
                TeamRacing = 1,
                WeekendOptions = new WeekendOptionsSection
                {
                    IncidentLimit = "150", IncidentWarningInitialLimit = "50", IncidentWarningSubsequentLimit = "20",
                },
            },
        };

        var state = IncidentBuilder.Build(Snapshot(mine: 3, team: 13), session);

        Assert.Equal(150, state.Limit);
        Assert.Equal(50, state.NextLimit);
    }

    // Spa 12 h again: five drive-throughs (50, 70, 90, 110, 130) and the disqualification.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(49, 0)]
    [InlineData(50, 1)]
    [InlineData(89, 2)]
    [InlineData(130, 5)]
    [InlineData(150, 5)] // disqualified: still on the last stretch
    [InlineData(170, 5)]
    public void Stage_IsTheStretchBeingRun(int total, int expected)
    {
        var state = Spa(total);

        Assert.Equal(6, state.StageCount);
        Assert.Equal(expected, state.Stage);
    }

    [Theory]
    [InlineData(4, 17, null, null, 1, 0)]     // one limit: one stretch
    [InlineData(4, null, null, null, 0, 0)]   // no limit: none
    [InlineData(30, 40, 25, null, 2, 1)]      // one drive-through, then the disqualification
    [InlineData(30, 100, 50, 25, 3, 0)]       // 50, 75 and out at 100, not a drive-through there too
    [InlineData(80, null, 50, 25, 4, 2)]      // never out: the two served, this one and the next
    [InlineData(30, null, 25, null, 0, 0)]    // the only drive-through served: nothing ahead
    public void Stages_AreOnePerPenalty(int total, int? limit, int? first, int? every, int stages, int stage)
    {
        var state = new IncidentState
        {
            MyIncidentCount = total, TeamIncidentCount = null, Limit = limit, FirstDriveThroughAt = first, DriveThroughEvery = every,
        };

        Assert.Equal(stages, state.StageCount);
        Assert.Equal(stage, state.Stage);
    }

    [Theory]
    [InlineData(25, 0.5)]
    [InlineData(49, 0.98)]
    [InlineData(50, 0)]            // drive-through served: it cools down
    [InlineData(60, 0.5)]
    [InlineData(129, 0.95)]
    [InlineData(130, 130.0 / 150)] // only the disqualification left: the whole count weighs
    [InlineData(150, 1)]
    [InlineData(160, 1)]
    public void Heat_CoolsAfterADriveThrough_ButNotBeforeTheDisqualification(int total, double expected) =>
        Assert.Equal(expected, Spa(total).Heat, 3);

    [Fact]
    public void Heat_WithoutALimit_IsNone() =>
        Assert.Equal(0, new IncidentState { MyIncidentCount = 40, TeamIncidentCount = null }.Heat);

    private static IncidentState Spa(int total) => new()
    {
        MyIncidentCount = total, TeamIncidentCount = null, Limit = 150, FirstDriveThroughAt = 50, DriveThroughEvery = 20,
    };

    private static TelemetrySnapshot Snapshot(int mine, int team)
    {
        var builder = new SyntheticMemoryBuilder();
        builder.AddVar("PlayerCarMyIncidentCount", IrsdkVarType.Int);
        builder.AddVar("PlayerCarTeamIncidentCount", IrsdkVarType.Int);
        return TestSnapshotFactory.Build(builder, w =>
        {
            w.SetInt("PlayerCarMyIncidentCount", mine);
            w.SetInt("PlayerCarTeamIncidentCount", team);
        });
    }

    private static IracingSessionInfo Session(int teamRacing, string limit) => new()
    {
        WeekendInfo = new WeekendInfoSection
        {
            TeamRacing = teamRacing,
            WeekendOptions = new WeekendOptionsSection { IncidentLimit = limit },
        },
    };

    [Fact]
    public void Build_MissingVariable_ReturnsEmpty()
    {
        var builder = new SyntheticMemoryBuilder();
        builder.AddVar("Speed", IrsdkVarType.Float);
        var snapshot = TestSnapshotFactory.Build(builder, w => w.SetFloat("Speed", 10));

        var state = IncidentBuilder.Build(snapshot);

        Assert.Equal(0, state.MyIncidentCount);
        Assert.Null(state.TeamIncidentCount);
    }
}
