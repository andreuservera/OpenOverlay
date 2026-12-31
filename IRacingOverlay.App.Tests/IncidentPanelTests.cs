using IRacingOverlay.App.Overlay;
using IRacingOverlay.App.Widgets;

namespace IRacingOverlay.App.Tests;

public class IncidentPanelTests
{
    [Theory]
    [InlineData("OFF TRACK", "OFF\nTRACK")]
    [InlineData("CONTACTO CON COCHE", "CONTACTO\nCON COCHE")]
    [InlineData("PERDITA DI CONTROLLO", "PERDITA DI\nCONTROLLO")]
    [InlineData("KONTROLLVERLUST", "KONTROLLVERLUST")]
    public void InTwoLines_SplitsWhereItComesOutMostEven(string label, string expected) =>
        Assert.Equal(expected, IncidentPanel.InTwoLines(label));

    [Fact]
    public void Heat_GoesFromCalmToRed()
    {
        var calm = IncidentHeat.ColorOf(StatePalette.TextPrimary);

        Assert.Equal(calm, IncidentHeat.At(0, calm));
        Assert.Equal(calm, IncidentHeat.At(0.2, calm));
        Assert.Equal(IncidentHeat.ColorOf(StatePalette.Accent), IncidentHeat.At(0.45, calm));
        Assert.Equal(IncidentHeat.ColorOf(StatePalette.Critical), IncidentHeat.At(1, calm));
        Assert.Equal(0, IncidentHeat.PlateTint(0.1).A);
    }

    [Theory]
    [InlineData(1, 0, 0, 1)]
    [InlineData(6, 5, 0, 6)]
    [InlineData(12, 0, 0, 8)]
    [InlineData(12, 6, 3, 8)]  // the last three served and what is ahead
    [InlineData(12, 11, 4, 8)]
    public void StageBar_KeepsTheStretchBeingRunInView(int stages, int focused, int first, int count) =>
        Assert.Equal((first, count), IncidentStageBar.Window(stages, focused));
}
