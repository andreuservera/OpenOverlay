using System.IO;
using System.Windows.Media;
using IRacingOverlay.App.ViewModels;
using IRacingOverlay.App.Widgets.Cockpit;
using Xunit;

namespace IRacingOverlay.App.Tests;

/// <summary>The longest values a module usually shows fit its card without shrinking, so a figure
/// neither runs into the card's stripe nor changes size as digits come and go.</summary>
public class CockpitFiguresTests
{
    [Theory]
    [InlineData(CockpitModule.Speed, "342")]
    [InlineData(CockpitModule.Rpm, "15000")]
    [InlineData(CockpitModule.Abs, "12")]
    [InlineData(CockpitModule.Fuel, "104.6")]
    [InlineData(CockpitModule.WaterTemp, "250")]
    [InlineData(CockpitModule.OilTemp, "280")]
    [InlineData(CockpitModule.BrakeBias, "54.5")]
    [InlineData(CockpitModule.TractionControl, "12")]
    [InlineData(CockpitModule.Incidents, "15/17")]
    [InlineData(CockpitModule.Delta, "+1.245")]
    [InlineData(CockpitModule.Delta, "-12.48")]
    public void FitsAtFullSize_InItsOwnColumn(CockpitModule module, string value)
    {
        var spec = CockpitModules.Of(module);

        Assert.Equal(spec.FullSize, Fitted(value, spec.FullSize, spec.FullWidth));
    }

    [Theory]
    [InlineData(CockpitModule.Rpm, "15000")]
    [InlineData(CockpitModule.Fuel, "104.6")]
    [InlineData(CockpitModule.WaterTemp, "250")]
    [InlineData(CockpitModule.BrakeBias, "54.5")]
    [InlineData(CockpitModule.Incidents, "148/150")]
    [InlineData(CockpitModule.Delta, "+1.245")]
    public void FitsAtFullSize_InASharedColumn(CockpitModule module, string value) =>
        Assert.Equal(CockpitDashboard.SmallValueSize, Fitted(value, CockpitDashboard.SmallValueSize, CockpitModules.Of(module).Width));

    [Fact]
    public void AValueTooLongForItsCard_Shrinks() =>
        Assert.True(Fitted("148/150", 30, 98) < 30);

    [Theory]
    [InlineData(-0.184, "-0.184")]
    [InlineData(1.245, "+1.245")]
    [InlineData(9.9994, "+9.999")]
    [InlineData(9.9996, "+10.00")]
    [InlineData(-12.483, "-12.48")]
    [InlineData(99.996, "+100.0")]
    [InlineData(125.307, "+125.3")]
    public void Delta_KeepsFourFigures(double seconds, string expected)
    {
        var state = new CockpitState
        {
            Gear = "4",
            ShiftLightsLit = 0,
            ShiftBlink = false,
            AbsActive = false,
            SpeedKph = 0,
            Rpm = 0,
            LeftProximity = ProximitySide.None,
            RightProximity = ProximitySide.None,
            Delta = new DeltaState { DeltaSeconds = seconds, RateOfChange = 0, IsValid = true, ReferenceLabel = "" },
        };

        Assert.Equal(expected, CockpitModules.Of(CockpitModule.Delta).Read(state).Value);
    }

    private static double Fitted(string value, double size, double cardWidth) =>
        CockpitDashboard.FittedSize(Bold.Value, value, size, cardWidth - (2 * CockpitDashboard.Padding));

    private static readonly Lazy<GlyphTypeface> Bold = new(() => new GlyphTypeface(new Uri(FontPath())));

    private static string FontPath()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var path = Path.Combine(directory.FullName, "IRacingOverlay.App", "Assets", "Fonts", "BarlowSemiCondensed-Bold.ttf");
            if (File.Exists(path))
            {
                return path;
            }
        }

        throw new FileNotFoundException("BarlowSemiCondensed-Bold.ttf");
    }
}
