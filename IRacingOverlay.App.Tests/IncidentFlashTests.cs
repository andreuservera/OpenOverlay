using IRacingOverlay.App.Widgets.Cockpit;
using Xunit;

namespace IRacingOverlay.App.Tests;

public class IncidentFlashTests
{
    [Theory]
    [InlineData(1, "+1x", "#FFD24D")]
    [InlineData(2, "+2x", "#F5A524")]
    [InlineData(4, "+4x", "#F04438")]
    public void NamesThePointsInTheirColour(int points, string text, string color)
    {
        var flash = new IncidentFlash(points, 0);

        Assert.Equal(text, flash.Text);
        Assert.Equal(color, flash.Color);
    }

    [Fact]
    public void ThePointsGiveWayToTheTotalBeforeTheWashIsGone()
    {
        var flash = new IncidentFlash(2, 1000);

        Assert.True(flash.ShowsPoints(1000));
        Assert.True(flash.ShowsPoints(2800));
        Assert.False(flash.ShowsPoints(3000));
        Assert.True(flash.Wash(3000) > 0);
        Assert.False(flash.IsOver(3999));
        Assert.True(flash.IsOver(4000));
    }

    [Fact]
    public void TheWashRisesFastSettlesAndFadesOut()
    {
        var flash = new IncidentFlash(2, 1000);

        Assert.Equal(0, flash.Wash(1000));
        Assert.Equal(0.65, flash.Wash(1120), precision: 3);
        Assert.Equal(0.35, flash.Wash(1600), precision: 3);
        Assert.Equal(0.35, flash.Wash(2900), precision: 3);
        Assert.Equal(0.175, flash.Wash(3450), precision: 3);
        Assert.Equal(0, flash.Wash(4000));
    }
}
