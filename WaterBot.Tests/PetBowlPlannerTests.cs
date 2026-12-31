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
    public void InsertIntoRoute_TargetsTheFillableTile_EvenWhenAnotherBowlTileIsCloser()
    {
        // A 2x2 bowl that only fills from its top right tile, approached from the bottom left
        var grid = MockTileGrid.FromRows(new[] { "....", ".##.", ".##.", "...." });
        var fillable = new Point(2, 1);

        var route = PetBowlPlanner.InsertIntoRoute(new List<WateringAction>(), new[] { new[] { fillable } }, new Point(0, 3), end: null, grid, canStand: null, new WalkDistances(grid));

        var stop = Assert.Single(route);
        Assert.Equal(fillable, Assert.Single(stop.Targets));
        Assert.Contains(stop.StandPosition, new[] { new Point(2, 0), new Point(3, 1) });
    }

    [Fact]
    public void InsertIntoRoute_PutsBowlWhereItAddsLeastWalking()
    {
        // Bowl P sits next to the first stop, so it belongs at the start, not after the far stop
        var grid = MockTileGrid.FromRows(new[] { ".P.........." });
        var stops = new List<WateringAction>
        {
            new(new Point(2, 0), new[] { new Point(3, 0) }, WateringAction.ActionType.Water),
            new(new Point(10, 0), new[] { new Point(11, 0) }, WateringAction.ActionType.Water),
        };

        var route = PetBowlPlanner.InsertIntoRoute(stops, new[] { new[] { new Point(1, 0) } }, new Point(0, 0), end: null, grid, canStand: null, new WalkDistances(grid));

        Assert.Equal(3, route.Count);
        Assert.Equal(new Point(1, 0), Assert.Single(route[0].Targets));
        Assert.Equal(new Point(0, 0), route[0].StandPosition);
    }

    [Fact]
    public void InsertIntoRoute_SkipsBowlWithNoReachableStand()
    {
        var grid = MockTileGrid.FromRows(new[] { "..#P#", "..###" });
        var stops = new List<WateringAction> { new(new Point(0, 0), new[] { new Point(1, 0) }, WateringAction.ActionType.Water) };

        var route = PetBowlPlanner.InsertIntoRoute(stops, new[] { new[] { new Point(3, 0) } }, new Point(0, 0), end: null, grid, canStand: null, new WalkDistances(grid));

        Assert.Single(route);
    }

    [Fact]
    public void Candidates_FilteredByCanStand()
    {
        var grid = MockTileGrid.FromRows(new[] { ".P." });

        var candidates = PetBowlPlanner.Candidates(new[] { new Point(1, 0) }, grid, canStand: p => p.X == 2);

        Assert.Equal(new Point(2, 0), Assert.Single(candidates).StandPosition);
    }
}
