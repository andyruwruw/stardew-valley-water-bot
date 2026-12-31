using Microsoft.Xna.Framework;
using WaterBot.Framework;
using WaterBot.Framework.Models;
using Xunit;

namespace WaterBot.Tests.Planning;

public class RefillPlannerTests
{
    private static readonly MockTileGrid Row = MockTileGrid.FromRows(new[] { "~..........." });
    private static readonly IReadOnlyList<WaterSource> RowSources = new[] { new WaterSource(new Point(0, 0), new Point(0, 0)) };

    [Fact]
    public void EnoughWater_NoRefills()
    {
        var stops = Stops(3, perStop: 2);

        var result = RefillPlanner.InsertRefills(stops, new Point(1, 0), waterLeft: 6, capacity: 6, RowSources, new WalkDistances(Row));

        Assert.Equal(stops, result);
    }

    [Fact]
    public void NeverRunsDry_AndKeepsEveryTargetInOrder()
    {
        var stops = Stops(5, perStop: 3);

        var result = RefillPlanner.InsertRefills(stops, new Point(1, 0), waterLeft: 4, capacity: 4, RowSources, new WalkDistances(Row));

        int water = 4;
        foreach (var stop in result)
        {
            if (stop.Type == WateringAction.ActionType.Refill)
            {
                water = 4;
                continue;
            }

            water -= stop.Targets.Count;
            Assert.True(water >= 0);
        }

        Assert.Equal(stops.SelectMany(s => s.Targets), result.Where(s => s.Type == WateringAction.ActionType.Water).SelectMany(s => s.Targets));
    }

    [Fact]
    public void SplitsAStandWhenNoBoundaryFits()
    {
        var stops = new List<WateringAction> { new(new Point(5, 0), Enumerable.Range(0, 9).Select(i => new Point(5, i % 3)), WateringAction.ActionType.Water) };
        var grid = MockTileGrid.FromRows(new[] { "~.......", "........", "........" });

        var result = RefillPlanner.InsertRefills(stops, new Point(5, 0), waterLeft: 5, capacity: 5, RowSources, new WalkDistances(grid));

        Assert.Equal(new[] { WateringAction.ActionType.Water, WateringAction.ActionType.Refill, WateringAction.ActionType.Water }, result.Select(s => s.Type));
        Assert.Equal(5, result[0].Targets.Count);
        Assert.Equal(4, result[2].Targets.Count);
    }

    [Fact]
    public void PicksTheSourceNearTheWork()
    {
        // Water at both ends; the work is on the right, so the right-hand source should be used
        var grid = MockTileGrid.FromRows(new[] { "~..........~" });
        var sources = new[] { new WaterSource(new Point(0, 0), new Point(0, 0)), new WaterSource(new Point(11, 0), new Point(11, 0)) };
        var stops = new List<WateringAction>
        {
            new(new Point(9, 0), new[] { new Point(9, 0) }, WateringAction.ActionType.Water),
            new(new Point(10, 0), new[] { new Point(10, 0) }, WateringAction.ActionType.Water),
        };

        var result = RefillPlanner.InsertRefills(stops, new Point(1, 0), waterLeft: 1, capacity: 1, sources, new WalkDistances(grid));

        var refill = Assert.Single(result, s => s.Type == WateringAction.ActionType.Refill);
        Assert.Equal(new Point(11, 0), refill.StandPosition);
    }

    [Fact]
    public void NoSources_LeavesStopsForTheBotToHandle()
    {
        var stops = Stops(3, perStop: 2);

        var result = RefillPlanner.InsertRefills(stops, new Point(1, 0), waterLeft: 1, capacity: 1, Array.Empty<WaterSource>(), new WalkDistances(Row));

        Assert.Equal(stops, result);
    }

    [Fact]
    public void ChargedUses_CountTheirWater_AndAreNeverSplit()
    {
        var stops = Enumerable.Range(0, 4)
            .Select(i => new Point(2 + i * 2, 0))
            .Select(stand => new WateringAction(stand, new[]
            {
                Placement.Charged(stand, Facing.Down, 4, new[] { new Point(stand.X, 1) }),
                Placement.Charged(stand, Facing.Up, 2, new[] { new Point(stand.X, -1) }),
            }, WateringAction.ActionType.Water))
            .ToList();

        var result = RefillPlanner.InsertRefills(stops, new Point(1, 0), waterLeft: 10, capacity: 10, RowSources, new WalkDistances(Row));

        int water = 10;
        foreach (var stop in result)
        {
            if (stop.Type == WateringAction.ActionType.Refill)
            {
                water = 10;
                continue;
            }

            foreach (var use in stop.Uses)
            {
                water -= use.Water;
                Assert.True(water >= 0);
            }
        }

        Assert.Equal(stops.SelectMany(s => s.Uses), result.Where(s => s.Type == WateringAction.ActionType.Water).SelectMany(s => s.Uses));
    }

    [Fact]
    public void UseLargerThanTheCan_StopsPlanningInsteadOfLooping()
    {
        var stand = new Point(2, 0);
        var stops = new List<WateringAction> { new(stand, new[] { Placement.Charged(stand, Facing.Down, 4, new[] { new Point(2, 1) }) }, WateringAction.ActionType.Water) };

        var result = RefillPlanner.InsertRefills(stops, new Point(1, 0), waterLeft: 0, capacity: 3, RowSources, new WalkDistances(Row));

        Assert.Contains(result, s => s.Type == WateringAction.ActionType.Water);
    }

    private static List<WateringAction> Stops(int count, int perStop) =>
        Enumerable.Range(0, count)
            .Select(i => new WateringAction(new Point(2 + i * 2, 0), Enumerable.Repeat(new Point(2 + i * 2, 0), perStop), WateringAction.ActionType.Water))
            .ToList();
}
