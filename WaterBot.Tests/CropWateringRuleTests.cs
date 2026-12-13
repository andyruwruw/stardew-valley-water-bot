using Microsoft.Xna.Framework;
using WaterBot.Framework;
using WaterBot.Framework.Models;
using Xunit;

namespace WaterBot.Tests;

public class CropWateringRuleTests
{
    private static CropState Growing => new(
        HasCrop: true,
        IsDry: true,
        IsDead: false,
        IsFullyGrown: false,
        DayOfCurrentPhase: 0,
        CurrentPhase: 1,
        PhaseCount: 5,
        RegrowsAfterHarvest: false);

    [Fact]
    public void DryGrowingCrop_NeedsWatering()
    {
        Assert.True(CropWateringRule.NeedsWatering(Growing));
    }

    [Fact]
    public void WateredCrop_DoesNotNeedWatering()
    {
        Assert.False(CropWateringRule.NeedsWatering(Growing with { IsDry = false }));
    }

    [Fact]
    public void NoCrop_DoesNotNeedWatering()
    {
        Assert.False(CropWateringRule.NeedsWatering(Growing with { HasCrop = false }));
    }

    [Fact]
    public void DeadCrop_DoesNotNeedWatering()
    {
        Assert.False(CropWateringRule.NeedsWatering(Growing with { IsDead = true }));
    }

    [Fact]
    public void FinalPhaseNonRegrowing_DoesNotNeedWatering()
    {
        var ready = Growing with { CurrentPhase = 4 };

        Assert.False(CropWateringRule.NeedsWatering(ready));
    }

    [Fact]
    public void FinalPhaseRegrowing_NeedsWatering()
    {
        var ready = Growing with { CurrentPhase = 4, RegrowsAfterHarvest = true };

        Assert.True(CropWateringRule.NeedsWatering(ready));
    }

    [Fact]
    public void FullyGrownWithDaysRemaining_NeedsWatering()
    {
        var regrowing = Growing with { CurrentPhase = 4, IsFullyGrown = true, DayOfCurrentPhase = 2 };

        Assert.True(CropWateringRule.NeedsWatering(regrowing));
    }

    [Fact]
    public void FullyGrownWithNoDaysRemaining_DoesNotNeedWatering()
    {
        var harvestable = Growing with { CurrentPhase = 4, IsFullyGrown = true, DayOfCurrentPhase = 0 };

        Assert.False(CropWateringRule.NeedsWatering(harvestable));
    }

    [Fact]
    public void BlockedCropLikeGardenPot_WateredFromNeighbor()
    {
        // 'X' = blocked crop, which is how a garden pot (an object) appears in the grid
        var grid = new MockTileGrid(new char[,]
        {
            { '#', '#', '#' },
            { '#', 'X', '.' },
            { '#', '#', '#' }
        });

        var groups = CropGrouper.GroupByAdjacency(grid.CropTiles, grid);
        var actions = RoutePlanner.PlanWateringPath(groups[0], new Point(2, 1), grid);

        var action = Assert.Single(actions);
        Assert.Equal(new Point(2, 1), action.StandPosition);
        Assert.Equal(new Point(1, 1), Assert.Single(action.Targets));
    }
}
