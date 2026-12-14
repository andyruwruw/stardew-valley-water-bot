using Microsoft.Xna.Framework;
using WaterBot.Framework.Models;
using Xunit;

namespace WaterBot.Tests.Models;

public class CropGroupTests
{
    [Fact]
    public void Contains_PresentTile_ReturnsTrue()
    {
        var tiles = new List<TileInfo> { new(1, 2, false, false, true), new(3, 4, false, false, true) };
        var group = new CropGroup(tiles);
        Assert.True(group.Contains(new Point(1, 2)));
        Assert.True(group.Contains(new Point(3, 4)));
    }

    [Fact]
    public void Contains_AbsentTile_ReturnsFalse()
    {
        var tiles = new List<TileInfo> { new(1, 2, false, false, true) };
        var group = new CropGroup(tiles);
        Assert.False(group.Contains(new Point(5, 5)));
    }

    [Fact]
    public void Contains_MatchesByPosition_NotTileFlags()
    {
        var group = new CropGroup(new List<TileInfo> { new(1, 2, isBlocked: true, false, true) });
        Assert.True(group.Contains(new TileInfo(1, 2, false, false, false).Position));
    }
}
