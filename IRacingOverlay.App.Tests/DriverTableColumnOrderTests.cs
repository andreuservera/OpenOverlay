using System.Text.Json.Nodes;
using IRacingOverlay.App.ControlPanel;
using IRacingOverlay.App.Layouts;
using IRacingOverlay.App.ViewModels;

namespace IRacingOverlay.App.Tests;

public class DriverTableColumnOrderTests
{
    [Fact]
    public void DefaultOrder_PutsPlacesGainedAfterTheCarNumber_AndTheMakeAndFlagBeforeTheDriver_HiddenSoNothingMoves()
    {
        var layout = new DriverTableOptions(DriverTable.Standings).Columns;

        Assert.Equal(0, layout.Position);
        Assert.Equal(1, layout.CarNumber);
        Assert.Equal(2, layout.PlacesGained);
        Assert.Equal(0, layout.Width2);
        Assert.Equal(3, layout.CarBrand);
        Assert.Equal(0, layout.Width3);
        Assert.Equal(4, layout.CountryFlag);
        Assert.Equal(0, layout.Width4);
        Assert.Equal(5, layout.Driver);
        Assert.Equal(8, layout.IRating);
        Assert.Equal(9, layout.SlotOf(DriverTableColumn.IRatingDelta));
        Assert.Equal(12, layout.BestLap);
        Assert.Equal(13, layout.LastLap);
        Assert.Equal(14, layout.Gap);
        Assert.Equal(146, layout.Width5);
    }

    [Fact]
    public void Reordering_MovesTheColumnAndItsWidth_AndTheDeltaStaysBesideTheRating()
    {
        var options = new DriverTableOptions(DriverTable.Relative)
        {
            ColumnOrder = [DriverTableColumn.Gap, DriverTableColumn.IRating, DriverTableColumn.Driver],
        };
        var layout = options.Columns;

        Assert.Equal(0, layout.Gap);
        Assert.Equal(58, layout.Width0);
        Assert.Equal(1, layout.IRating);
        Assert.Equal(2, layout.SlotOf(DriverTableColumn.IRatingDelta));
        Assert.Equal(3, layout.Driver);
        // The rest follow in their default order.
        Assert.Equal(4, layout.Position);
        Assert.Equal(DriverTableColumnLayout.DefaultOrder.Count, options.ColumnOrder.Count);
    }

    [Fact]
    public void AHiddenColumn_KeepsItsSlotButTakesNoWidth()
    {
        var options = new DriverTableOptions(DriverTable.Standings);
        options.SetVisible(DriverTableColumn.Driver, false);

        Assert.Equal(5, options.Columns.Driver);
        Assert.Equal(0, options.Columns.Width5);
    }

    [Fact]
    public void Normalize_DropsTheDeltaAndRepeats_AndAppendsWhatIsMissing()
    {
        var order = DriverTableColumnLayout.Normalize(
            [DriverTableColumn.Lap, DriverTableColumn.IRatingDelta, DriverTableColumn.Lap, (DriverTableColumn)99]);

        Assert.Equal(DriverTableColumn.Lap, order[0]);
        Assert.DoesNotContain(DriverTableColumn.IRatingDelta, order);
        Assert.Equal(DriverTableColumnLayout.DefaultOrder.Count, order.Count);
        Assert.Equal(DriverTableColumnLayout.DefaultOrder.Where(c => c != DriverTableColumn.Lap), order.Skip(1));
    }

    [Fact]
    public void Normalize_MovesPlacesGainedOutFromBetweenThePositionAndTheCarNumber()
    {
        // The default order before the two shared a plate, as every saved order has it.
        var order = DriverTableColumnLayout.Normalize(
            [DriverTableColumn.Position, DriverTableColumn.PlacesGained, DriverTableColumn.CarNumber]);

        Assert.Equal([DriverTableColumn.Position, DriverTableColumn.CarNumber, DriverTableColumn.PlacesGained], order.Take(3));
        // Anywhere else it stays where it was put.
        Assert.Equal(DriverTableColumn.PlacesGained, DriverTableColumnLayout.Normalize([DriverTableColumn.PlacesGained])[0]);
    }

    [Fact]
    public void NumberPlate_HoldsBothFiguresSideBySide_OrWhicheverIsShown_SoTheClassLineStays()
    {
        var options = new DriverTableOptions(DriverTable.Standings);
        Assert.Equal(NumberPlateKind.PositionAndNumber, options.Columns.Plate);
        Assert.Equal(2, options.Columns.PlateSpan);

        // A hidden column between them takes no room, so it doesn't part them.
        options.ColumnOrder = [DriverTableColumn.Position, DriverTableColumn.CarBrand, DriverTableColumn.CarNumber];
        Assert.Equal(NumberPlateKind.PositionAndNumber, options.Columns.Plate);
        Assert.Equal(3, options.Columns.PlateSpan);

        // Apart, the plate stays with the position.
        options.ShowCarBrand = true;
        Assert.Equal(NumberPlateKind.Position, options.Columns.Plate);
        Assert.Equal(1, options.Columns.PlateSpan);
        options.ColumnOrder = [DriverTableColumn.CarNumber, DriverTableColumn.Position];
        Assert.Equal(NumberPlateKind.Position, options.Columns.Plate);
        Assert.Equal(1, options.Columns.PlateSlot);

        options.ColumnOrder = [DriverTableColumn.Position, DriverTableColumn.CarNumber];
        options.ShowCarNumber = false;
        Assert.Equal(NumberPlateKind.Position, options.Columns.Plate);
        Assert.Equal(DriverTableColumnLayout.PositionAloneWidth, options.Columns.Width0);

        options.ShowPosition = false;
        Assert.Equal(NumberPlateKind.None, options.Columns.Plate);

        options.ShowCarNumber = true;
        Assert.Equal(NumberPlateKind.Number, options.Columns.Plate);
        Assert.Equal(options.Columns.CarNumber, options.Columns.PlateSlot);
    }

    [Fact]
    public void LicensePoints_Hidden_NarrowTheColumn_AndTravelInLayouts()
    {
        var options = new DriverTableOptions(DriverTable.Relative);
        var before = options.Columns.Width10;
        Assert.Equal(DriverTableColumnLayout.WidthOf(DriverTableColumn.License), before);

        options.ShowLicensePoints = false;
        Assert.Equal(DriverTableColumnLayout.LicenseClassWidth, options.Columns.Width10);

        var config = Codec(options).Read();
        var other = new DriverTableOptions(DriverTable.Relative);
        Codec(other).Apply(config);
        Assert.False(other.ShowLicensePoints);

        // A layout saved before the setting existed leaves it alone.
        config.Remove("licensePoints");
        Codec(options).Apply(config);
        Assert.False(options.ShowLicensePoints);
    }

    [Fact]
    public void AnOrderTheWidgetWouldRearrange_IsRearrangedInTheListToo()
    {
        var applied = new List<IReadOnlyList<Enum>>();
        var setting = new ReorderListSetting(
            "Columns",
            null,
            DriverTableColumnLayout.DefaultOrder.Select(column => new ReorderListItem(column, new ChipSetting(column.ToString(), null, true, _ => { }))),
            applied.Add,
            normalize: order => DriverTableColumnLayout.Normalize(order.Cast<DriverTableColumn>()).Cast<Enum>());

        setting.Move(2, 1); // places gained, dropped between the position and the number

        Assert.Empty(applied);
        Assert.Equal(DriverTableColumn.CarNumber, setting.Items[1].Key);
        Assert.Equal(DriverTableColumn.CarNumber, setting.VisibleItems[1].Key);
    }

    [Fact]
    public void Layouts_CarryTheOrder_AndAPartialOrUnknownOneStillApplies()
    {
        var options = new DriverTableOptions(DriverTable.Standings);
        var codec = Codec(options);
        var config = codec.Read();
        Assert.Equal("Position", (string)config["columnOrder"]![0]!);

        config["columnOrder"] = new JsonArray("gap", "LapTimer", "Driver");
        codec.Apply(config);

        Assert.Equal(DriverTableColumn.Gap, options.ColumnOrder[0]);
        Assert.Equal(DriverTableColumn.Driver, options.ColumnOrder[1]);
        Assert.Equal(DriverTableColumnLayout.DefaultOrder.Count, options.ColumnOrder.Count);
    }

    [Fact]
    public void ALayoutWithoutAnOrder_LeavesTheCurrentOneAlone()
    {
        var options = new DriverTableOptions(DriverTable.Standings) { ColumnOrder = [DriverTableColumn.Gap] };
        var codec = Codec(options);
        var config = codec.Read();
        config.Remove("columnOrder");

        codec.Apply(config);

        Assert.Equal(DriverTableColumn.Gap, options.ColumnOrder[0]);
    }

    [Fact]
    public void Dragging_OnlyMovesTheList_AndReleasingAppliesTheOrderOnce()
    {
        var applied = new List<IReadOnlyList<Enum>>();
        var setting = new ReorderListSetting(
            "Columns",
            null,
            DriverTableColumnLayout.DefaultOrder.Select(column => new ReorderListItem(column, new ChipSetting(column.ToString(), null, true, _ => { }))),
            applied.Add);

        setting.MoveLive(0, 1);
        setting.MoveLive(1, 2);
        Assert.Empty(applied);

        setting.CommitOrder();
        setting.CommitOrder();

        var order = Assert.Single(applied);
        Assert.Equal(DriverTableColumn.Position, (DriverTableColumn)order[2]);
        Assert.Equal(DriverTableColumn.CarNumber, (DriverTableColumn)order[0]);
    }

    [Fact]
    public void ADragThatEndsWhereItStarted_AppliesNothing()
    {
        var applied = 0;
        var setting = new ReorderListSetting(
            "Columns",
            null,
            DriverTableColumnLayout.DefaultOrder.Select(column => new ReorderListItem(column, new ChipSetting(column.ToString(), null, true, _ => { }))),
            _ => applied++);

        setting.MoveLive(0, 3);
        setting.MoveLive(3, 0);
        setting.CommitOrder();

        Assert.Equal(0, applied);
    }

    private static IWidgetConfigCodec Codec(DriverTableOptions options) =>
        WidgetConfigCodecs.Create(new WidgetConfigTargets(
            options.Table == DriverTable.Standings ? options : new DriverTableOptions(DriverTable.Standings),
            options.Table == DriverTable.Relative ? options : new DriverTableOptions(DriverTable.Relative),
            new FlagOptions(),
            new CockpitOptions(),
            new WeatherOptions(),
            new TrackInfoOptions(),
            new FuelCalculatorOptions(),
            new DeltaOptions(),
            new PedalTraceOptions(),
            new WidgetConfigPersistence(_ => { }, _ => { }, _ => { }, _ => { }, _ => { }, _ => { }, _ => { }, _ => { }),
            _ => { }))[options.Table == DriverTable.Standings ? WidgetCatalog.Standings : WidgetCatalog.Relative];

    [Fact]
    public void OnlyStandings_HasTheFastestLapSlot()
    {
        Assert.True(new DriverTableOptions(DriverTable.Standings).ShowFastestLapMark);
        Assert.True(new DriverTableOptions(DriverTable.Standings).FastestLapMarkWidth > 0);
        Assert.False(new DriverTableOptions(DriverTable.Relative).ShowFastestLapMark);
        Assert.Equal(0, new DriverTableOptions(DriverTable.Relative).FastestLapMarkWidth);
    }

    [Fact]
    public void IRatingDelta_OutsideARace_LeavesTheTableButStaysSwitchedOn()
    {
        var options = new DriverTableOptions(DriverTable.Standings) { ShowIRatingDelta = true };
        Assert.Equal(44, options.Columns.Width9);

        options.IRatingAtStake = false;

        Assert.Equal(0, options.Columns.Width9);
        Assert.False(options.ShowsIRatingDelta);
        Assert.True(options.ShowIRatingDelta);
        Assert.True(options.IsVisible(DriverTableColumn.IRatingDelta)); // the setting, as saved

        options.IRatingAtStake = true;

        Assert.Equal(44, options.Columns.Width9);
        Assert.True(options.ShowsIRatingDelta);
    }
}
