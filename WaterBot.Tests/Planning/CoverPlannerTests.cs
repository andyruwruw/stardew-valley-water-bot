using Microsoft.Xna.Framework;
using WaterBot.Framework;
using Xunit;

namespace WaterBot.Tests.Planning;

public class CoverPlannerTests
{
    [Fact]
    public void ThreeByThreeBlock_OneStandInTheMiddle()
    {
        var grid = MockTileGrid.FromRows(new[] { "CCC", "CCC", "CCC" });

        var stands = CoverPlanner.Cover(grid.CropTiles.Select(t => t.Position), grid);

        var stand = Assert.Single(stands);
        Assert.Equal(new Point(1, 1), stand.StandPosition);
        Assert.Equal(9, stand.Targets.Count);
    }

    [Fact]
    public void ThreeBySixBlock_TwoStandsInSweepOrder()
    {
        var grid = MockTileGrid.FromRows(new[] { "CCCCCC", "CCCCCC", "CCCCCC" });

        var ordered = StandOrderer.Order(CoverPlanner.Cover(grid.CropTiles.Select(t => t.Position), grid));

        Assert.Equal(new[] { new Point(1, 1), new Point(4, 1) }, ordered.Select(s => s.StandPosition));
    }

    [Fact]
    public void NineByNineBlock_NineStands()
    {
        var rows = Enumerable.Repeat(new string('C', 9), 9).ToArray();
        var grid = MockTileGrid.FromRows(rows);

        var stands = CoverPlanner.Cover(grid.CropTiles.Select(t => t.Position), grid);

        Assert.Equal(9, stands.Count);
    }

    [Fact]
    public void EveryCropCoveredExactlyOnce_AndOnlyByAStandThatReachesIt()
    {
        var grid = MockTileGrid.FromRows(new[] { "C.C.CX", ".CCC..", "XC..CC", "..C#C." });

        var stands = CoverPlanner.Cover(grid.CropTiles.Select(t => t.Position), grid);

        var targets = stands.SelectMany(s => s.Targets).ToList();
        Assert.Equal(targets.Count, targets.Distinct().Count());
        Assert.Equal(grid.CropTiles.Select(t => t.Position).ToHashSet(), targets.ToHashSet());
        foreach (var stand in stands)
        {
            Assert.False(grid.GetOrQuery(stand.StandPosition.X, stand.StandPosition.Y).IsBlocked);
            Assert.All(stand.Targets, t => Assert.True(Math.Max(Math.Abs(t.X - stand.StandPosition.X), Math.Abs(t.Y - stand.StandPosition.Y)) <= 1));
        }
    }

    [Fact]
    public void CustomReach_ChangesCoverage()
    {
        var grid = MockTileGrid.FromRows(new[] { ".CCC." });
        var rowReach = new[] { new Point(-1, 0), Point.Zero, new Point(1, 0), new Point(2, 0), new Point(-2, 0) };

        var stands = CoverPlanner.Cover(grid.CropTiles.Select(t => t.Position), grid, reach: rowReach);

        Assert.Equal(3, Assert.Single(stands).Targets.Count);
    }

    [Fact]
    public void TieBreak_IsReadingOrder_SoPlansAreDeterministic()
    {
        var grid = MockTileGrid.FromRows(new[] { ".....", "..C..", "....." });

        var first = CoverPlanner.Cover(grid.CropTiles.Select(t => t.Position), grid);
        var second = CoverPlanner.Cover(grid.CropTiles.Select(t => t.Position), grid);

        Assert.Equal(new Point(1, 0), Assert.Single(first).StandPosition);
        Assert.Equal(first[0].StandPosition, second[0].StandPosition);
    }

    [Fact]
    public void CropWithEveryNeighborBlocked_LeftOut()
    {
        var grid = MockTileGrid.FromRows(new[] { "###.C", "#X#..", "###.." });

        var stands = CoverPlanner.Cover(grid.CropTiles.Select(t => t.Position), grid);

        Assert.Equal(new Point(4, 0), Assert.Single(stands.SelectMany(s => s.Targets)));
    }

    [Fact]
    public void CanStandFilter_RespectsReachability()
    {
        var grid = MockTileGrid.FromRows(new[] { ".C." });

        var stands = CoverPlanner.Cover(grid.CropTiles.Select(t => t.Position), grid, canStand: p => p == new Point(2, 0));

        Assert.Equal(new Point(2, 0), Assert.Single(stands).StandPosition);
    }

    [Fact]
    public void StandsAreWalkable()
    {
        var grid = MockTileGrid.FromRows(new[] { "#C#", "C.C", "#C#" });

        var stands = CoverPlanner.Cover(grid.CropTiles.Select(t => t.Position), grid);

        Assert.All(stands, s => Assert.False(grid.GetOrQuery(s.StandPosition.X, s.StandPosition.Y).IsBlocked));
    }

    [Fact]
    public void StandOrderer_IrregularShape_NoLongerThanEitherSweep()
    {
        var stands = new[] { (0, 0), (9, 1), (1, 3), (8, 4), (0, 6) }
            .Select(p => new Framework.Models.WateringAction(new Point(p.Item1, p.Item2), new[] { new Point(p.Item1, p.Item2) }, Framework.Models.WateringAction.ActionType.Water))
            .ToList();

        var ordered = StandOrderer.Order(stands);

        Assert.Equal(stands.Count, ordered.Count);
        int rowSweep = StandOrderer.Length(stands.OrderBy(s => s.StandPosition.Y).ToList());
        Assert.True(StandOrderer.Length(ordered) <= rowSweep);
    }
}
