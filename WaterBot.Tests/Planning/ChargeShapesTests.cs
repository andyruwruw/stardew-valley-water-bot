using Microsoft.Xna.Framework;
using WaterBot.Framework;
using WaterBot.Framework.Models;
using Xunit;

namespace WaterBot.Tests.Planning;

public class ChargeShapesTests
{
    public static IEnumerable<object[]> LevelsAndFacings =>
        from level in Enumerable.Range(0, ChargeShapes.MaxLevel + 1)
        from facing in GridMath.Facings
        select new object[] { level, (int)facing };

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 3)]
    [InlineData(2, 5)]
    [InlineData(3, 9)]
    [InlineData(4, 18)]
    [InlineData(5, 25)]
    public void TileCountPerLevel_MatchesTheGame(int level, int tiles)
    {
        foreach (var facing in GridMath.Facings)
            Assert.Equal(tiles, ChargeShapes.Offsets(level, facing).Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(LevelsAndFacings))]
    public void AimedInFront_NeverIncludesTheFarmersTile(int level, int facingValue)
    {
        var facing = (Facing)facingValue;
        var stand = new Point(10, 10);
        var use = Placement.Charged(stand, facing, level, Array.Empty<Point>());

        Assert.DoesNotContain(stand, use.Shape);
        Assert.False(use.Covers(stand));
    }

    [Theory]
    [MemberData(nameof(LevelsAndFacings))]
    public void Covers_AgreesWithTiles(int level, int facingValue)
    {
        var facing = (Facing)facingValue;
        var origin = new Point(10, 10);
        var tiles = ChargeShapes.Tiles(origin, facing, level).ToHashSet();

        for (int x = 0; x < 21; x++)
        {
            for (int y = 0; y < 21; y++)
                Assert.Equal(tiles.Contains(new Point(x, y)), ChargeShapes.Covers(origin, facing, level, new Point(x, y)));
        }
    }

    [Theory]
    [MemberData(nameof(LevelsAndFacings))]
    public void Facings_AreRotationsOfFacingUp(int level, int facingValue)
    {
        var facing = (Facing)facingValue;
        static Point Rotate(Point p, Facing to) => to switch
        {
            Facing.Up => p,
            Facing.Right => new Point(-p.Y, p.X),
            Facing.Down => new Point(-p.X, -p.Y),
            _ => new Point(p.Y, -p.X),
        };

        var expected = ChargeShapes.Offsets(level, Facing.Up).Select(p => Rotate(p, facing)).ToHashSet();

        Assert.Equal(expected, ChargeShapes.Offsets(level, facing).ToHashSet());
    }

    [Fact]
    public void IridiumFacingDown_IsThreeWideAndSixDeep()
    {
        var tiles = ChargeShapes.Tiles(new Point(5, 1), Facing.Down, 4).ToList();

        Assert.Equal(Enumerable.Range(4, 3).ToHashSet(), tiles.Select(t => t.X).ToHashSet());
        Assert.Equal(Enumerable.Range(1, 6).ToHashSet(), tiles.Select(t => t.Y).ToHashSet());
    }

    [Fact]
    public void ReachingFacingRight_IsFiveByFiveCenteredTwoAhead()
    {
        var tiles = ChargeShapes.Tiles(new Point(1, 5), Facing.Right, 5).ToList();

        Assert.Equal(Enumerable.Range(1, 5).ToHashSet(), tiles.Select(t => t.X).ToHashSet());
        Assert.Equal(Enumerable.Range(3, 5).ToHashSet(), tiles.Select(t => t.Y).ToHashSet());
    }

    [Fact]
    public void StepAndFacingToward_RoundTrip()
    {
        var from = new Point(3, 3);
        foreach (var facing in GridMath.Facings)
        {
            var step = GridMath.Step(facing);
            Assert.Equal(facing, GridMath.FacingToward(from, new Point(from.X + step.X, from.Y + step.Y)));
        }

        Assert.Equal(Facing.Down, GridMath.FacingToward(from, from));
        Assert.Equal(Facing.Up, GridMath.FacingToward(from, new Point(4, 2)));
    }
}
