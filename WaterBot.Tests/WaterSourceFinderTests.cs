using Microsoft.Xna.Framework;
using WaterBot.Framework;
using WaterBot.Framework.Models;
using Xunit;

namespace WaterBot.Tests;

public class WaterSourceFinderTests
{
    [Fact]
    public void FindNearest_AdjacentWater_FoundImmediately()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '~' }
        });

        var result = WaterSourceFinder.FindNearest(new Point(0, 0), grid);

        Assert.NotNull(result);
        Assert.Equal(WateringAction.ActionType.Refill, result.Type);
    }

    [Fact]
    public void FindNearest_WaterThreeTilesAway()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '.', '.', '~' }
        });

        var result = WaterSourceFinder.FindNearest(new Point(0, 0), grid);

        Assert.NotNull(result);
        Assert.Contains(new Point(3, 0), result.Targets);
    }

    [Fact]
    public void FindNearest_BlockedWater_StandsOnLastWalkable()
    {
        // W = water but blocked (like a pond tile you can't walk on)
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '.', 'W' }
        });

        var result = WaterSourceFinder.FindNearest(new Point(0, 0), grid);

        Assert.NotNull(result);
        // Should stand on (1,0), the last walkable tile before the blocked water
        Assert.Equal(new Point(1, 0), result.StandPosition);
    }

    [Fact]
    public void FindNearest_NoWater_ReturnsNull()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '.', '.' },
            { '.', '.', '.' }
        });

        var result = WaterSourceFinder.FindNearest(new Point(0, 0), grid);

        Assert.Null(result);
    }

    [Fact]
    public void FindNearest_WaterBehindWall_NotReachable()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '#', '~' }
        });

        // In a single row the wall is the only way through, and the search never enters a
        // blocked tile that isn't water, so the water beyond it is out of reach.
        var result = WaterSourceFinder.FindNearest(new Point(0, 0), grid);

        Assert.Null(result);
    }

    [Fact]
    public void FindNearest_WaterAroundWall_Reachable()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '#', '~' },
            { '.', '.', '.' }
        });

        var result = WaterSourceFinder.FindNearest(new Point(0, 0), grid);

        // The water tile is walkable, so the farmer stands on it and refills from it
        Assert.NotNull(result);
        Assert.Equal(new Point(2, 0), result.StandPosition);
        Assert.Equal(new Point(2, 0), Assert.Single(result.Targets));
    }

    [Fact]
    public void FindAll_ReturnsEveryReachableSourceWithAWalkableStand()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { 'W', '.', '.', '~' },
            { '#', '.', '#', '#' },
            { 'W', '#', '.', '.' }
        });

        var sources = WaterSourceFinder.FindAll(new Point(1, 1), grid);

        Assert.Equal(2, sources.Count);
        Assert.Contains(new WaterSource(new Point(0, 0), new Point(1, 0)), sources);
        Assert.Contains(new WaterSource(new Point(3, 0), new Point(3, 0)), sources);
        foreach (var source in sources)
            Assert.False(grid.GetOrQuery(source.Stand.X, source.Stand.Y).IsBlocked);
    }
}
