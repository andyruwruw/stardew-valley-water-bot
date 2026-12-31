using Microsoft.Xna.Framework;
using WaterBot.Framework;
using Xunit;

namespace WaterBot.Tests;

public class ReachabilityTests
{
    [Fact]
    public void OpenField_AllCropsReachable()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', 'C', 'C' },
            { '.', 'C', 'C' }
        });

        var result = Reachability.Analyze(new Point(0, 0), grid, grid.CropTiles);

        Assert.Equal(4, result.ReachableCrops.Count);
        Assert.Empty(result.UnreachableCrops);
    }

    [Fact]
    public void WalledOffCrops_Unreachable()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', 'C', '#', 'C', 'C' },
            { '.', '.', '#', 'C', 'C' },
            { '#', '#', '#', '.', '.' }
        });

        var result = Reachability.Analyze(new Point(0, 0), grid, grid.CropTiles);

        Assert.Equal(new Point(1, 0), Assert.Single(result.ReachableCrops).Position);
        Assert.Equal(4, result.UnreachableCrops.Count);
    }

    [Fact]
    public void BlockedCropWithReachableDiagonalNeighbor_Reachable()
    {
        // Only the diagonal neighbor (0,0) of the trellis crop at (1,1) is walkable and reachable
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '#', '#' },
            { '#', 'X', '#' },
            { '#', '#', '#' }
        });

        var result = Reachability.Analyze(new Point(0, 0), grid, grid.CropTiles);

        Assert.Single(result.ReachableCrops);
    }

    [Fact]
    public void EnclosedBlockedCrop_Unreachable()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '#', '#', '#' },
            { '.', '#', 'X', '#' },
            { '.', '#', '#', '#' }
        });

        var result = Reachability.Analyze(new Point(0, 0), grid, grid.CropTiles);

        Assert.Single(result.UnreachableCrops);
        Assert.Empty(result.ReachableCrops);
    }

    [Fact]
    public void StopsEarlyOnceAllCandidateStandsReached()
    {
        // Crop next to the start; the long corridor beyond it should not be flooded
        var grid = new MockTileGrid(new char[,]
        {
            { '.', 'C', '.', '.', '.', '.', '.', '.', '.', '.' }
        });

        var result = Reachability.Analyze(new Point(0, 0), grid, grid.CropTiles);

        Assert.Single(result.ReachableCrops);
        Assert.True(result.Distances.Count < 10);
    }

    [Fact]
    public void MaxDistance_CropsBeyondCapUnreachable()
    {
        var grid = new MockTileGrid(new char[,]
        {
            { '.', '.', '.', '.', '.', 'C' }
        });

        var result = Reachability.Analyze(new Point(0, 0), grid, grid.CropTiles, maxDistance: 3);

        Assert.Single(result.UnreachableCrops);
    }

    [Fact]
    public void NoCrops_EmptyResult()
    {
        var grid = new MockTileGrid(new char[,] { { '.', '.' } });

        var result = Reachability.Analyze(new Point(0, 0), grid, grid.CropTiles);

        Assert.Empty(result.ReachableCrops);
        Assert.Empty(result.UnreachableCrops);
        Assert.True(result.CanStandOn(new Point(0, 0)));
    }

    [Fact]
    public void GridSearch_MaxDistance_LimitsReach()
    {
        var grid = new MockTileGrid(new char[,] { { '.', '.', '.', '.' } });

        var result = GridSearch.Run(new Point(0, 0), grid, canEnter: t => !t.IsBlocked, maxDistance: 2);

        Assert.True(result.Reached(new Point(2, 0)));
        Assert.False(result.Reached(new Point(3, 0)));
    }
}
