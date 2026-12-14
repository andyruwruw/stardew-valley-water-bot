using Microsoft.Xna.Framework;
using WaterBot.Framework;
using WaterBot.Framework.Models;
using Xunit;

namespace WaterBot.Tests.Planning;

public class ChargedCoverTests
{
    private static readonly UseCostModel Costs = new(UseTiming.Vanilla, waterTicks: 10, standTicks: 39);

    private static List<WateringAction> Cover(MockTileGrid grid, int maxLevel = 4) =>
        new ChargedCover(maxLevel, Costs).Cover(grid.CropTiles.Select(t => t.Position), grid);

    private static List<Placement> Uses(IEnumerable<WateringAction> stops) => stops.SelectMany(s => s.Uses).ToList();

    [Fact]
    public void IsolatedCrop_UsesATap()
    {
        var grid = MockTileGrid.FromRows(new[] { ".....", "..C..", "....." });

        var use = Assert.Single(Uses(Cover(grid)));

        Assert.Equal(0, use.Level);
    }

    [Fact]
    public void ThreeBySixBedBesideAPath_OneIridiumUseFromThePath()
    {
        var grid = MockTileGrid.FromRows(new[] { ".....", ".CCC.", ".CCC.", ".CCC.", ".CCC.", ".CCC.", ".CCC.", "....." });

        var use = Assert.Single(Uses(Cover(grid)));

        Assert.Equal(4, use.Level);
        Assert.Equal(18, use.Tiles.Count);
        Assert.DoesNotContain(grid.CropTiles, c => c.Position == use.Stand);
    }

    [Fact]
    public void MaxLevel_IsRespected()
    {
        var grid = MockTileGrid.FromRows(new[] { ".....", ".CCC.", ".CCC.", ".CCC.", ".CCC.", ".CCC.", ".CCC.", "....." });

        Assert.All(Uses(Cover(grid, maxLevel: 2)), use => Assert.True(use.Level <= 2));
    }

    [Fact]
    public void EveryCropCoveredExactlyOnce_ByAUseThatReachesIt()
    {
        var grid = MockTileGrid.FromRows(new[] { "........", ".CCCC.C.", ".C..C.C.", ".CCCC...", "...X..C.", "........" });

        var uses = Uses(Cover(grid));
        var targets = uses.SelectMany(u => u.Tiles).ToList();

        Assert.Equal(grid.CropTiles.Select(t => t.Position).OrderBy(p => p.Y).ThenBy(p => p.X), targets.OrderBy(p => p.Y).ThenBy(p => p.X));
        Assert.All(uses, use => Assert.All(use.Tiles, tile => Assert.True(use.Covers(tile))));
    }

    [Fact]
    public void NoRedundantUses()
    {
        var grid = MockTileGrid.FromRows(new[] { "..........", ".CCCCCCCC.", ".CCCCCCCC.", ".CCCCCCCC.", ".........." });

        var uses = Uses(Cover(grid));

        Assert.All(uses, use => Assert.NotEmpty(use.Tiles));
        foreach (var use in uses)
        {
            var others = uses.Where(u => u != use).SelectMany(u => u.Shape).ToHashSet();
            Assert.False(use.Tiles.All(others.Contains) && use.Level > 0 && uses.Count(u => u.Tiles.Any(use.Tiles.Contains)) > 1);
        }
    }

    [Fact]
    public void NeverAimsAChargedUseAtWater()
    {
        var grid = MockTileGrid.FromRows(new[] { "~~~~~", "~CCC~", "~CCC~", "~CCC~", "~~~~~" });

        var uses = Uses(Cover(grid));

        Assert.All(uses.Where(u => u.Level > 0), use => Assert.False(grid.GetOrQuery(use.Aim.X, use.Aim.Y).IsWaterSource));
        Assert.Equal(9, uses.Sum(u => u.Tiles.Count));
    }

    [Fact]
    public void TrellisCrops_WateredFromBesideThem()
    {
        var grid = MockTileGrid.FromRows(new[] { "........", ".XXXXXX.", "........" });

        var stops = Cover(grid);

        Assert.All(stops, stop => Assert.False(grid.GetOrQuery(stop.StandPosition.X, stop.StandPosition.Y).IsBlocked));
        Assert.Equal(6, Uses(stops).Sum(u => u.Tiles.Count));
    }

    [Fact]
    public void UsesAtOneStand_AreGroupedIntoOneStop()
    {
        var grid = MockTileGrid.FromRows(new[] { "...........", ".CCCCCCCCC.", "...........", ".CCCCCCCCC.", "..........." });

        var stops = Cover(grid, maxLevel: 2);

        Assert.Equal(stops.Count, stops.Select(s => s.StandPosition).Distinct().Count());
        Assert.All(stops, stop => Assert.All(stop.Uses, use => Assert.Equal(stop.StandPosition, use.Stand)));
    }

    [Fact]
    public void SamePlan_ForTheSameInput()
    {
        var grid = MockTileGrid.FromRows(new[] { "..........", ".C.C.CCCC.", ".CC..C..C.", ".CCCCCC.C.", ".........." });

        var first = Uses(Cover(grid)).Select(u => u.ToString());
        var second = Uses(Cover(grid)).Select(u => u.ToString());

        Assert.Equal(first, second);
    }

    [Fact]
    public void CanStandFilter_IsRespected()
    {
        var grid = MockTileGrid.FromRows(new[] { ".....", ".CCC.", "....." });

        var stops = new ChargedCover(4, Costs).Cover(grid.CropTiles.Select(t => t.Position), grid, canStand: p => p.Y == 2);

        Assert.All(stops, stop => Assert.Equal(2, stop.StandPosition.Y));
    }

    [Fact]
    public void CheapestCover_FallsBackToTapsWhenChargingDoesNotPay()
    {
        var grid = MockTileGrid.FromRows(new[] { ".......", ".C.C.C.", "..C.C..", ".C.C.C.", "......." });
        var cheapest = new CheapestCover(Costs, TapCover.Instance, new ChargedCover(1, Costs));

        var stops = cheapest.Cover(grid.CropTiles.Select(t => t.Position), grid);
        var taps = TapCover.Instance.Cover(grid.CropTiles.Select(t => t.Position), grid);
        var charged = new ChargedCover(1, Costs).Cover(grid.CropTiles.Select(t => t.Position), grid);

        Assert.Equal(Math.Min(Costs.Estimate(taps), Costs.Estimate(charged)), Costs.Estimate(stops));
    }
}
