using Microsoft.Xna.Framework;
using WaterBot.Framework;
using Xunit;

namespace WaterBot.Tests;

public class PathfinderTests
{
    [Fact]
    public void FindPath_DirectPath_ReturnsWaypoints()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '.', '.', '.' }
        });

        var path = Pathfinder.FindPath(new Point(0, 0), new Point(3, 0), grid);

        Assert.NotNull(path);
        Assert.Equal(3, path.Count); // 3 waypoints: (1,0), (2,0), (3,0), excludes start
        Assert.Equal(new Point(1, 0), path.Dequeue());
        Assert.Equal(new Point(2, 0), path.Dequeue());
        Assert.Equal(new Point(3, 0), path.Dequeue());
    }

    [Fact]
    public void FindPath_AroundObstacle()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '#', '.' },
            { '.', '.', '.' }
        });

        var path = Pathfinder.FindPath(new Point(0, 0), new Point(2, 0), grid);

        Assert.NotNull(path);
        // Must go around: (0,0) → (0,1) → (1,1) → (2,1) → (2,0)
        var waypoints = path.ToList();
        AssertContiguous(new Point(0, 0), new Point(2, 0), waypoints, grid);
        Assert.Equal(4, waypoints.Count);
        Assert.DoesNotContain(new Point(1, 0), waypoints);
    }

    [Fact]
    public void FindPath_Unreachable_ReturnsNull()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '#', '.' }
        });

        // Wall completely blocks the path in a 1-row grid
        var path = Pathfinder.FindPath(new Point(0, 0), new Point(2, 0), grid);

        Assert.Null(path);
    }

    [Fact]
    public void FindPath_AlreadyAtTarget_ReturnsEmptyPath()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.' }
        });

        var path = Pathfinder.FindPath(new Point(0, 0), new Point(0, 0), grid);

        Assert.NotNull(path);
        Assert.Empty(path);
    }

    [Fact]
    public void FindPath_AdjacentTarget_SingleWaypoint()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '.' }
        });

        var path = Pathfinder.FindPath(new Point(0, 0), new Point(1, 0), grid);

        Assert.NotNull(path);
        Assert.Single(path);
        Assert.Equal(new Point(1, 0), path.Dequeue());
    }

    [Fact]
    public void FindPath_LargeOpenGrid_FindsShortestPath()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '.', '.', '.', '.' },
            { '.', '.', '.', '.', '.' },
            { '.', '.', '.', '.', '.' },
            { '.', '.', '.', '.', '.' },
            { '.', '.', '.', '.', '.' }
        });

        var path = Pathfinder.FindPath(new Point(0, 0), new Point(4, 4), grid);

        Assert.NotNull(path);
        // Manhattan distance = 8, BFS finds shortest path
        Assert.Equal(8, path.Count);
    }

    [Fact]
    public void FindPath_MazeAroundWalls()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '.', '#', '.', '.' },
            { '#', '.', '#', '.', '.' },
            { '.', '.', '.', '.', '#' },
            { '.', '#', '#', '.', '.' },
            { '.', '.', '.', '.', '.' }
        });

        var path = Pathfinder.FindPath(new Point(0, 0), new Point(4, 4), grid);

        Assert.NotNull(path);
        AssertContiguous(new Point(0, 0), new Point(4, 4), path.ToList(), grid);
        Assert.Equal(8, path.Count);
    }

    [Fact]
    public void FindPath_PrefersStraightRunsAmongShortestPaths()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '.', '.', '.', '.', '.' },
            { '.', '.', '.', '.', '.', '.' },
            { '.', '.', '.', '.', '.', '.' },
            { '.', '.', '.', '.', '.', '.' }
        });

        var path = Pathfinder.FindPath(new Point(0, 0), new Point(5, 3), grid)!.ToList();

        AssertContiguous(new Point(0, 0), new Point(5, 3), path, grid);
        Assert.Equal(8, path.Count);
        Assert.Equal(1, CountTurns(new Point(0, 0), path));
    }

    private static void AssertContiguous(Point start, Point end, IReadOnlyList<Point> path, MockTileGrid grid)
    {
        var previous = start;
        foreach (var step in path)
        {
            Assert.Equal(1, GridMath.ManhattanDistance(previous, step));
            if (step != end)
                Assert.False(grid.GetOrQuery(step.X, step.Y).IsBlocked, $"Waypoint ({step.X},{step.Y}) is blocked");
            previous = step;
        }

        Assert.Equal(end, previous);
    }

    private static int CountTurns(Point start, IReadOnlyList<Point> path)
    {
        int turns = 0;
        Point? heading = null;
        var previous = start;
        foreach (var step in path)
        {
            var direction = new Point(step.X - previous.X, step.Y - previous.Y);
            if (heading is Point h && h != direction)
                turns++;
            heading = direction;
            previous = step;
        }

        return turns;
    }

    [Fact]
    public void FindPath_BlockedEndTile_StillReaches()
    {
        // End tile is blocked but BFS should still find path TO it
        // (farmer may need to stand adjacent to a blocked crop)
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '.', '#' }
        });

        var path = Pathfinder.FindPath(new Point(0, 0), new Point(2, 0), grid);

        Assert.NotNull(path);
        Assert.Contains(new Point(2, 0), path);
    }
}
