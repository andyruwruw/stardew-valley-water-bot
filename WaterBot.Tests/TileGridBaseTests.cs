using Microsoft.Xna.Framework;
using WaterBot.Framework;
using WaterBot.Framework.Models;
using Xunit;

namespace WaterBot.Tests;

public class TileGridBaseTests
{
    [Fact]
    public void GetOrQuery_CachesTile()
    {
        var grid = new CountingGrid(3, 3);

        var first = grid.GetOrQuery(1, 1);
        var second = grid.GetOrQuery(1, 1);

        Assert.Same(first, second);
        Assert.Equal(1, grid.QueryCount);
    }

    [Fact]
    public void Invalidate_ForcesRequery()
    {
        var grid = new CountingGrid(3, 3);
        grid.GetOrQuery(1, 1);

        grid.Invalidate(new Point(1, 1));
        grid.GetOrQuery(1, 1);

        Assert.Equal(2, grid.QueryCount);
    }

    [Fact]
    public void GetTile_UnqueriedTile_ReturnsNull()
    {
        var grid = new CountingGrid(3, 3);

        Assert.Null(grid.GetTile(new Point(1, 1)));
    }

    [Fact]
    public void GetAllNeighbors_Corner_OnlyInBounds()
    {
        var grid = new CountingGrid(3, 3);

        var neighbors = grid.GetAllNeighbors(new Point(0, 0)).Select(t => t.Position).ToHashSet();

        Assert.Equal(new HashSet<Point> { new(1, 0), new(0, 1), new(1, 1) }, neighbors);
    }

    [Fact]
    public void GetOrthogonalNeighbors_Center_ReturnsFour()
    {
        var grid = new CountingGrid(3, 3);

        var neighbors = grid.GetOrthogonalNeighbors(new Point(1, 1)).Select(t => t.Position).ToHashSet();

        Assert.Equal(new HashSet<Point> { new(1, 0), new(1, 2), new(0, 1), new(2, 1) }, neighbors);
    }

    [Fact]
    public void GridMath_ManhattanDistance()
    {
        Assert.Equal(7, GridMath.ManhattanDistance(new Point(1, 2), new Point(4, -2)));
    }

    [Fact]
    public void GridMath_AllOffsets_AreOrthogonalThenDiagonal()
    {
        Assert.Equal(GridMath.OrthogonalOffsets.Concat(GridMath.DiagonalOffsets), GridMath.AllOffsets);
    }

    /// <summary>Open grid that counts how often <see cref="TileGridBase.Query"/> runs.</summary>
    private sealed class CountingGrid : TileGridBase
    {
        public int QueryCount { get; private set; }

        public CountingGrid(int width, int height)
        {
            Reset(width, height);
        }

        protected override TileInfo Query(int x, int y)
        {
            QueryCount++;
            return new TileInfo(x, y, isBlocked: false, isWaterSource: false, needsWatering: false);
        }
    }
}
