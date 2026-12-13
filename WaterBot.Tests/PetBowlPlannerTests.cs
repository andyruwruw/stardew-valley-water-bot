using Microsoft.Xna.Framework;
using WaterBot.Framework;
using WaterBot.Framework.Models;
using Xunit;

namespace WaterBot.Tests;

public class PetBowlPlannerTests
{
    [Fact]
    public void PlanBowlAction_StandsOnNearestWalkableNeighbor()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '.', '.', '.' },
            { '.', '#', '#', '.' },
            { '.', '.', '.', '.' }
        });
        var bowl = new[] { new Point(1, 1), new Point(2, 1) };

        var result = PetBowlPlanner.PlanBowlAction(bowl, new Point(3, 2), grid);

        Assert.NotNull(result);
        Assert.Equal(new Point(2, 2), result.StandPosition);
        Assert.Equal(new Point(2, 1), Assert.Single(result.Targets));
        Assert.Equal(WateringAction.ActionType.Water, result.Type);
    }

    [Fact]
    public void PlanBowlAction_SkipsBlockedNeighbors()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '#', '#', '#' },
            { '#', '#', '.' },
            { '#', '#', '#' }
        });
        var bowl = new[] { new Point(1, 1) };

        var result = PetBowlPlanner.PlanBowlAction(bowl, new Point(0, 0), grid);

        Assert.NotNull(result);
        Assert.Equal(new Point(2, 1), result.StandPosition);
    }

    [Fact]
    public void PlanBowlAction_Enclosed_ReturnsNull()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '#', '#', '#' },
            { '#', '#', '#' },
            { '#', '#', '#' }
        });
        var bowl = new[] { new Point(1, 1) };

        var result = PetBowlPlanner.PlanBowlAction(bowl, new Point(0, 0), grid);

        Assert.Null(result);
    }

    [Fact]
    public void PlanBowlActions_OrdersNearestFirstAndSkipsEnclosed()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '#', '.', '.', '#', '.', '#' },
            { '.', '.', '.', '.', '.', '.', '#' },
            { '#', '#', '#', '#', '#', '#', '#' }
        });
        var far = new Point[] { new(4, 0) };
        var near = new Point[] { new(1, 0) };
        var enclosed = new Point[] { new(6, 2) };

        var result = PetBowlPlanner.PlanBowlActions(new[] { far, near, enclosed }, new Point(0, 1), grid);

        Assert.Equal(2, result.Count);
        Assert.Contains(new Point(1, 0), result[0].Targets);
        Assert.Contains(new Point(4, 0), result[1].Targets);
    }
}
