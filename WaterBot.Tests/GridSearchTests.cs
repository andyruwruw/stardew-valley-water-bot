using Microsoft.Xna.Framework;
using WaterBot.Framework;
using Xunit;

namespace WaterBot.Tests;

public class GridSearchTests
{
    [Fact]
    public void Run_NoGoal_ReachesEveryWalkableTileWithDistances()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '.', '.' },
            { '#', '#', '.' },
            { '.', '.', '.' }
        });

        var result = GridSearch.Run(new Point(0, 0), grid, canEnter: tile => !tile.IsBlocked);

        Assert.Null(result.Goal);
        Assert.Equal(7, result.Distances.Count);
        Assert.Equal(0, result.Distances[new Point(0, 0)]);
        Assert.Equal(6, result.Distances[new Point(0, 2)]);
        Assert.False(result.Reached(new Point(0, 1)));
    }

    [Fact]
    public void Run_WalledOffTile_NotReached()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '#', '.' },
            { '#', '#', '.' }
        });

        var result = GridSearch.Run(new Point(0, 0), grid, canEnter: tile => !tile.IsBlocked);

        Assert.False(result.Reached(new Point(2, 0)));
        Assert.Null(result.PathTo(new Point(2, 0)));
    }

    [Fact]
    public void Run_Goal_StopsAtNearestMatch()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '.', '~', '.', '~' }
        });

        var result = GridSearch.Run(new Point(0, 0), grid,
            canEnter: tile => !tile.IsBlocked,
            isGoal: tile => tile.IsWaterSource);

        Assert.Equal(new Point(2, 0), result.Goal);
        Assert.False(result.Reached(new Point(4, 0)));
    }

    [Fact]
    public void Run_GoalAtStart_ReturnsStart()
    {
        var grid = new MockTileGrid(new char[,] { { '~', '.' } });

        var result = GridSearch.Run(new Point(0, 0), grid,
            canEnter: tile => !tile.IsBlocked,
            isGoal: tile => tile.IsWaterSource);

        Assert.Equal(new Point(0, 0), result.Goal);
        Assert.Empty(result.PathTo(new Point(0, 0))!);
    }

    [Fact]
    public void Run_EnterButNotExpand_StopsAtBlockedTile()
    {
        // The blocked tile may be entered but the search must not pass through it
        var grid = new MockTileGrid(new char[,] { { '.', '#', '.' } });

        var result = GridSearch.Run(new Point(0, 0), grid, canEnter: _ => true);

        Assert.True(result.Reached(new Point(1, 0)));
        Assert.False(result.Reached(new Point(2, 0)));
    }

    [Fact]
    public void PathTo_IsContiguousAndEndsAtTarget()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '#', '.' },
            { '.', '#', '.' },
            { '.', '.', '.' }
        });

        var result = GridSearch.Run(new Point(0, 0), grid, canEnter: tile => !tile.IsBlocked);
        var path = result.PathTo(new Point(2, 0))!.ToList();

        Assert.Equal(6, path.Count);
        Assert.Equal(new Point(2, 0), path[^1]);
        var previous = new Point(0, 0);
        foreach (var step in path)
        {
            Assert.Equal(1, GridMath.ManhattanDistance(previous, step));
            previous = step;
        }
    }

    [Fact]
    public void ParentOf_StartAndUnreached_Null()
    {
        var grid = new MockTileGrid(new char[,] { { '.', '#', '.' } });

        var result = GridSearch.Run(new Point(0, 0), grid, canEnter: tile => !tile.IsBlocked);

        Assert.Null(result.ParentOf(new Point(0, 0)));
        Assert.Null(result.ParentOf(new Point(2, 0)));
    }
}
