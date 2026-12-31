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

    #region Disjoint cover

    public static IEnumerable<object[]> Layouts => new[]
    {
        new object[] { new[] { "CC.CC", "C...C", "CC.CC" } },
        new object[] { new[] { "C.C.C.", ".C.C.C", "C.C.C." } },
        new object[] { new[] { "CCCCCC", "CCCCCC", "......", "......", "CCX.CC" } },
    };

    [Theory]
    [MemberData(nameof(Layouts))]
    public void Adjacency_GroupsAreDisjointAndCoverEveryCrop(string[] rows)
    {
        var grid = MockTileGrid.FromRows(rows);

        var positions = CropGrouper.GroupByAdjacency(grid.CropTiles).SelectMany(g => g.Tiles).Select(t => t.Position).ToList();

        Assert.Equal(positions.Count, positions.Distinct().Count());
        Assert.Equal(grid.CropTiles.Select(t => t.Position).ToHashSet(), positions.ToHashSet());
    }

    [Fact]
    public void Adjacency_OneTileGap_OneGroup()
    {
        var grid = MockTileGrid.FromRows(new[] { "CC.CC" });

        Assert.Single(CropGrouper.GroupByAdjacency(grid.CropTiles));
    }

    #endregion
}
