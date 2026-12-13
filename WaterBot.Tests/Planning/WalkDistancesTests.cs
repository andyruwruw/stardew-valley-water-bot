using Microsoft.Xna.Framework;
using WaterBot.Framework;
using Xunit;

namespace WaterBot.Tests.Planning;

public class WalkDistancesTests
{
    [Fact]
    public void Between_GoesAroundWalls()
    {
        var grid = MockTileGrid.FromRows(new[] { ".#.", ".#.", "..." });

        Assert.Equal(6, new WalkDistances(grid).Between(new Point(0, 0), new Point(2, 0)));
    }

    [Fact]
    public void Between_IsSymmetric_AndReusesFloods()
    {
        var grid = MockTileGrid.FromRows(new[] { ".....", ".###.", "....." });
        var distances = new WalkDistances(grid);

        int there = distances.Between(new Point(0, 0), new Point(4, 2));
        int back = distances.Between(new Point(4, 2), new Point(0, 0));

        Assert.Equal(there, back);
        Assert.Equal(1, distances.FloodCount);
    }

    [Fact]
    public void Between_Unreachable_ReturnsSentinel()
    {
        var grid = MockTileGrid.FromRows(new[] { ".#." });

        Assert.Equal(WalkDistances.Unreachable, new WalkDistances(grid).Between(new Point(0, 0), new Point(2, 0)));
    }

    [Fact]
    public void PathLength_SumsLegs()
    {
        var grid = MockTileGrid.FromRows(new[] { "....." });

        Assert.Equal(6, new WalkDistances(grid).PathLength(new Point(0, 0), new[] { new Point(4, 0), new Point(2, 0) }));
    }
}
