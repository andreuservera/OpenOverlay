using IRacingOverlay.App.ViewModels;
using IRacingOverlay.Sdk.Interop;
using IRacingOverlay.Sdk.Tests;

namespace IRacingOverlay.App.Tests;

public class DeltaBuilderTests
{
    [Fact]
    public void Build_SessionBest_ReadsCorrectVariable()
    {
        var builder = new SyntheticMemoryBuilder();
        builder.AddVar("LapDeltaToSessionBestLap", IrsdkVarType.Float);
        builder.AddVar("LapDeltaToBestLap", IrsdkVarType.Float);
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetFloat("LapDeltaToSessionBestLap", -0.512f);
            w.SetFloat("LapDeltaToBestLap", 1.234f);
        });

        var state = DeltaBuilder.Build(snapshot, DeltaReference.SessionBest);

        Assert.True(state.IsValid);
        Assert.Equal(-0.512, state.DeltaSeconds, precision: 3);
        Assert.Equal("VS SESSION BEST", state.ReferenceLabel);
    }

    [Fact]
    public void Build_PersonalBestAllTime_ReadsCorrectVariable()
    {
        var builder = new SyntheticMemoryBuilder();
        builder.AddVar("LapDeltaToSessionBestLap", IrsdkVarType.Float);
        builder.AddVar("LapDeltaToBestLap", IrsdkVarType.Float);
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetFloat("LapDeltaToSessionBestLap", -0.512f);
            w.SetFloat("LapDeltaToBestLap", 1.234f);
        });

        var state = DeltaBuilder.Build(snapshot, DeltaReference.PersonalBestAllTime);

        Assert.Equal(1.234, state.DeltaSeconds, precision: 3);
        Assert.Equal("VS ALL-TIME BEST", state.ReferenceLabel);
    }

    [Fact]
    public void Build_OptimalLap_ReadsCorrectVariable()
    {
        var builder = new SyntheticMemoryBuilder();
        builder.AddVar("LapDeltaToOptimalLap", IrsdkVarType.Float);
        var snapshot = TestSnapshotFactory.Build(builder, w => w.SetFloat("LapDeltaToOptimalLap", -1.5f));

        var state = DeltaBuilder.Build(snapshot, DeltaReference.OptimalLap);

        Assert.Equal(-1.5, state.DeltaSeconds, precision: 3);
        Assert.Equal("VS OPTIMAL LAP", state.ReferenceLabel);
    }

    [Fact]
    public void Build_MissingVariable_ReportsInvalid()
    {
        var builder = new SyntheticMemoryBuilder();
        builder.AddVar("Speed", IrsdkVarType.Float);
        var snapshot = TestSnapshotFactory.Build(builder, w => w.SetFloat("Speed", 10));

        var state = DeltaBuilder.Build(snapshot, DeltaReference.SessionBest);

        Assert.False(state.IsValid);
        Assert.Equal("—", state.Display);
    }

    [Fact]
    public void Build_OkCompanionFalse_ReportsInvalidEvenWithAZeroDelta()
    {
        var builder = new SyntheticMemoryBuilder();
        builder.AddVar("LapDeltaToSessionBestLap", IrsdkVarType.Float);
        builder.AddVar("LapDeltaToSessionBestLap_OK", IrsdkVarType.Bool);
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetFloat("LapDeltaToSessionBestLap", 0f);
            w.SetBool("LapDeltaToSessionBestLap_OK", false);
        });

        var state = DeltaBuilder.Build(snapshot, DeltaReference.SessionBest);

        Assert.False(state.IsValid);
    }

    [Fact]
    public void Display_NegativeDelta_ShowsMinusSign()
    {
        var builder = new SyntheticMemoryBuilder();
        builder.AddVar("LapDeltaToSessionBestLap", IrsdkVarType.Float);
        var snapshot = TestSnapshotFactory.Build(builder, w => w.SetFloat("LapDeltaToSessionBestLap", -0.256f));

        var state = DeltaBuilder.Build(snapshot, DeltaReference.SessionBest);

        Assert.Equal("\u22120.256", state.Display);
    }

    [Fact]
    public void Display_PositiveDelta_ShowsPlusSign()
    {
        var builder = new SyntheticMemoryBuilder();
        builder.AddVar("LapDeltaToSessionBestLap", IrsdkVarType.Float);
        var snapshot = TestSnapshotFactory.Build(builder, w => w.SetFloat("LapDeltaToSessionBestLap", 0.812f));

        var state = DeltaBuilder.Build(snapshot, DeltaReference.SessionBest);

        Assert.Equal("+0.812", state.Display);
    }

    [Theory]
    [InlineData(-1.0f, 0.4f, -1)] // ahead, though losing time right now: still green
    [InlineData(-1.0f, -0.4f, -1)]
    [InlineData(0.3f, -0.4f, 1)] // behind, though gaining: still red
    [InlineData(0.3f, 0.4f, 1)]
    [InlineData(0f, 0.4f, 0)]
    public void Standing_FollowsTheSignOfTheDelta_NotItsRateOfChange(float delta, float rate, int expected)
    {
        var builder = new SyntheticMemoryBuilder();
        builder.AddVar("LapDeltaToSessionBestLap", IrsdkVarType.Float);
        builder.AddVar("LapDeltaToSessionBestLap_DD", IrsdkVarType.Float);
        var snapshot = TestSnapshotFactory.Build(builder, w =>
        {
            w.SetFloat("LapDeltaToSessionBestLap", delta);
            w.SetFloat("LapDeltaToSessionBestLap_DD", rate);
        });

        Assert.Equal(expected, DeltaBuilder.Build(snapshot, DeltaReference.SessionBest).Standing);
    }

    [Fact]
    public void Standing_WithNoValidDelta_IsNeutral()
    {
        var state = new DeltaState { DeltaSeconds = -0.5, IsValid = false, ReferenceLabel = "" };

        Assert.Equal(0, state.Standing);
    }

    [Theory]
    [InlineData(-0.5, 1, 0.5)] // ahead: towards the right
    [InlineData(0.5, 1, -0.5)]
    [InlineData(-0.5, 2, 0.25)]
    [InlineData(-3, 1, 1)] // past the limit: full, no further
    [InlineData(3, 1, -1)]
    [InlineData(0, 1, 0)]
    public void BarFill_IsTheShareOfTheLimit_AndStopsAtIt(double delta, double limit, double expected)
    {
        var state = new DeltaState { DeltaSeconds = delta, IsValid = true, ReferenceLabel = "" };

        Assert.Equal(expected, state.BarFill(limit), precision: 6);
    }

    [Fact]
    public void BarFill_WithNoValidDelta_IsEmpty()
    {
        var state = new DeltaState { DeltaSeconds = -0.5, IsValid = false, ReferenceLabel = "" };

        Assert.Equal(0, state.BarFill(1));
    }

    [Theory]
    [InlineData(0, DeltaOptions.MinBarLimitSeconds)]
    [InlineData(2.5, 2.5)]
    [InlineData(500, DeltaOptions.MaxBarLimitSeconds)]
    public void BarLimit_StaysWithinItsRange(double set, double expected)
    {
        Assert.Equal(expected, new DeltaOptions { BarLimitSeconds = set }.BarLimitSeconds);
    }
}
