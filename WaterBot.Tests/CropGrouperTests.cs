using Microsoft.Xna.Framework;
using WaterBot.Framework;
using WaterBot.Framework.Models;
using Xunit;

namespace WaterBot.Tests;

public class CropGrouperTests
{
    #region GroupByAdjacency

    [Fact]
    public void Adjacency_SingleCrop_OneGroupOfOne()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '.', '.' },
            { '.', 'C', '.' },
            { '.', '.', '.' }
        });

        var groups = CropGrouper.GroupByAdjacency(grid.CropTiles);

        Assert.Single(groups);
        Assert.Single(groups[0].Tiles);
    }

    [Fact]
    public void Adjacency_TwoByTwoBlock_OneGroupOfFour()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { 'C', 'C' },
            { 'C', 'C' }
        });

        var groups = CropGrouper.GroupByAdjacency(grid.CropTiles);

        Assert.Single(groups);
        Assert.Equal(4, groups[0].Tiles.Count);
    }

    [Fact]
    public void Adjacency_TwoSeparateCrops_TwoGroups()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { 'C', '.', '.', '.', 'C' }
        });

        var groups = CropGrouper.GroupByAdjacency(grid.CropTiles);

        Assert.Equal(2, groups.Count);
        Assert.Single(groups[0].Tiles);
        Assert.Single(groups[1].Tiles);
    }

    [Fact]
    public void Adjacency_LShape_OneGroup()
    {
        // L-shape requires checking all 4 directions
        var grid = new MockTileGrid(new char[,]
        {
            { 'C', '.', '.' },
            { 'C', '.', '.' },
            { 'C', 'C', 'C' }
        });

        var groups = CropGrouper.GroupByAdjacency(grid.CropTiles);

        Assert.Single(groups);
        Assert.Equal(5, groups[0].Tiles.Count);
    }

    [Fact]
    public void Adjacency_DiagonalOnly_OneGroup()
    {
        // One stand reaches all 8 surrounding tiles, so diagonal crops belong together
        var grid = new MockTileGrid(new char[,]
        {
            { 'C', '.', '.' },
            { '.', 'C', '.' },
            { '.', '.', 'C' }
        });

        var groups = CropGrouper.GroupByAdjacency(grid.CropTiles);

        Assert.Single(groups);
    }

    [Fact]
    public void Adjacency_VerticalLine_OneGroup()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { 'C' },
            { 'C' },
            { 'C' },
            { 'C' }
        });

        var groups = CropGrouper.GroupByAdjacency(grid.CropTiles);

        Assert.Single(groups);
        Assert.Equal(4, groups[0].Tiles.Count);
    }

    [Fact]
    public void Adjacency_NoCrops_EmptyResult()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '.' },
            { '.', '.' }
        });

        var groups = CropGrouper.GroupByAdjacency(grid.CropTiles);

        Assert.Empty(groups);
    }

    #endregion

    #region GroupByMinimalCover

    [Fact]
    public void MinimalCover_ThreeByThreeBlock_OneGroup()
    {
        // A single center tile can water all 8 neighbors
        var grid = new MockTileGrid(new char[,]
        {
            { 'C', 'C', 'C' },
            { 'C', 'C', 'C' },
            { 'C', 'C', 'C' }
        });

        var groups = CropGrouper.GroupByMinimalCover(grid.CropTiles, grid);

        Assert.Single(groups);
        Assert.Equal(9, groups[0].Tiles.Count);
    }

    [Fact]
    public void MinimalCover_AllCropsCovered()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { 'C', '.', 'C' },
            { '.', 'C', '.' },
            { 'C', '.', 'C' }
        });

        var groups = CropGrouper.GroupByMinimalCover(grid.CropTiles, grid);

        var allCovered = groups.SelectMany(g => g.Tiles.Select(t => t.Position)).ToHashSet();
        foreach (var crop in grid.CropTiles)
            Assert.Contains(crop.Position, allCovered);
    }

    [Fact]
    public void MinimalCover_StandingPositionsAreWalkable()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', 'C', '.' },
            { 'C', '.', 'C' },
            { '.', 'C', '.' }
        });

        var groups = CropGrouper.GroupByMinimalCover(grid.CropTiles, grid);

        foreach (var group in groups)
        {
            var stand = Assert.NotNull(group.StandingCenter);
            Assert.False(grid.GetOrQuery(stand.X, stand.Y).IsBlocked);
        }
    }

    [Fact]
    public void MinimalCover_CropWithEveryNeighborBlocked_LeftOut()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '#', '#', '#', '.', 'C' },
            { '#', 'X', '#', '.', '.' },
            { '#', '#', '#', '.', '.' }
        });

        var groups = CropGrouper.GroupByMinimalCover(grid.CropTiles, grid);

        var covered = groups.SelectMany(g => g.Tiles).Select(t => t.Position).ToList();
        Assert.Equal(new Point(4, 0), Assert.Single(covered));
    }

    [Fact]
    public void MinimalCover_CanStandFilter_RespectsReachability()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', 'C', '.' }
        });

        var groups = CropGrouper.GroupByMinimalCover(grid.CropTiles, grid, canStand: p => p == new Point(2, 0));

        Assert.Equal(new Point(2, 0), Assert.Single(groups).StandingCenter);
    }

    #endregion

    #region Both modes

    public static IEnumerable<object[]> Layouts => new[]
    {
        new object[] { new[] { "CC.CC", "C...C", "CC.CC" } },
        new object[] { new[] { "C.C.C.", ".C.C.C", "C.C.C." } },
        new object[] { new[] { "CCCCCC", "CCCCCC", "......", "......", "CCX.CC" } },
    };

    [Theory]
    [MemberData(nameof(Layouts))]
    public void BothModes_GroupsAreDisjointAndCoverEveryCrop(string[] rows)
    {
        var grid = MockTileGrid.FromRows(rows);

        foreach (var groups in new[] { CropGrouper.GroupByAdjacency(grid.CropTiles), CropGrouper.GroupByMinimalCover(grid.CropTiles, grid) })
        {
            var positions = groups.SelectMany(g => g.Tiles).Select(t => t.Position).ToList();
            Assert.Equal(positions.Count, positions.Distinct().Count());
            Assert.Equal(grid.CropTiles.Select(t => t.Position).ToHashSet(), positions.ToHashSet());
        }
    }

    [Fact]
    public void Adjacency_OneTileGap_OneGroup()
    {
        var grid = MockTileGrid.FromRows(new[] { "CC.CC" });

        Assert.Single(CropGrouper.GroupByAdjacency(grid.CropTiles));
    }

    #endregion
}
