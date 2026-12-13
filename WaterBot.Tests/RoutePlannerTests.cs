using Microsoft.Xna.Framework;
using WaterBot.Framework;
using WaterBot.Framework.Models;
using Xunit;

namespace WaterBot.Tests;

public class RoutePlannerTests
{
    #region OrderSegments

    [Fact]
    public void OrderSegments_Empty_ReturnsEmpty()
    {
        var grid = MockTileGrid.FromRows(new[] { "..." });

        var result = RoutePlanner.OrderSegments(new List<RouteSegment>(), new Point(0, 0), end: null, new WalkDistances(grid));

        Assert.Empty(result);
    }

    [Fact]
    public void OrderSegments_ThreeInLine_VisitsInSpatialOrder()
    {
        var grid = MockTileGrid.FromRows(new[] { "............" });
        var segments = new List<RouteSegment> { Segment(10, 0), Segment(2, 0), Segment(6, 0) };

        var result = RoutePlanner.OrderSegments(segments, new Point(0, 0), end: null, new WalkDistances(grid));

        Assert.Equal(new[] { 2, 6, 10 }, result.Select(s => s.Entry.X));
    }

    [Fact]
    public void OrderSegments_EntersLongSegmentFromNearEnd()
    {
        var grid = MockTileGrid.FromRows(new[] { "............" });
        var segments = new List<RouteSegment> { Segment((2, 0), (6, 0), (10, 0)) };

        var result = RoutePlanner.OrderSegments(segments, new Point(11, 0), end: null, new WalkDistances(grid));

        Assert.Equal(new Point(10, 0), Assert.Single(result).Entry);
    }

    [Fact]
    public void OrderSegments_UsesWalkingDistanceAroundWalls()
    {
        // (2,0) is 2 tiles away by Manhattan but behind a wall; (0,4) is closer on foot
        var grid = MockTileGrid.FromRows(new[]
        {
            ".#.",
            ".#.",
            ".#.",
            ".#.",
            "...",
        });
        var segments = new List<RouteSegment> { Segment(2, 0), Segment(0, 4) };

        var result = RoutePlanner.OrderSegments(segments, new Point(0, 0), end: null, new WalkDistances(grid));

        Assert.Equal(new Point(0, 4), result[0].Entry);
    }

    [Fact]
    public void OrderSegments_ReturnToStart_ImprovesGreedyTour()
    {
        // Greedy from (5,0) goes to (6,0) then (0,0) then (11,0); with a return to (5,0) that
        // crosses the field twice. 2-opt should never be worse than the greedy walk.
        var grid = MockTileGrid.FromRows(new[] { "............" });
        var segments = new List<RouteSegment> { Segment(0, 0), Segment(6, 0), Segment(11, 0) };
        var distances = new WalkDistances(grid);
        var start = new Point(5, 0);

        var result = RoutePlanner.OrderSegments(segments, start, end: start, distances);

        int length = distances.PathLength(start, result.Select(s => s.Entry).Append(start));
        Assert.True(length <= 22, $"Tour length {length}");
    }

    #endregion

    #region PlanSegment

    [Fact]
    public void PlanSegment_EveryCropInExactlyOneStop()
    {
        var grid = MockTileGrid.FromRows(new[]
        {
            ".CC.",
            "CCCC",
            ".CC.",
        });

        var segment = RoutePlanner.PlanSegment(Assert.Single(CropGrouper.GroupByAdjacency(grid.CropTiles)), grid)!;

        var targets = segment.Stops.SelectMany(a => a.Targets).ToList();
        Assert.Equal(targets.Count, targets.Distinct().Count());
        Assert.Equal(grid.CropTiles.Select(t => t.Position).ToHashSet(), targets.ToHashSet());
    }

    [Fact]
    public void PlanSegment_MinimalCoverGroup_SingleStop()
    {
        var tiles = new List<TileInfo>
        {
            new(0, 0, false, false, true),
            new(1, 0, false, false, true),
            new(2, 0, false, false, true),
            new(1, 1, false, false, true)
        };
        var grid = MockTileGrid.FromRows(new[] { "CCC", ".C." });

        var segment = RoutePlanner.PlanSegment(new CropGroup(tiles, standingCenter: new Point(1, 1)), grid)!;

        var stop = Assert.Single(segment.Stops);
        Assert.Equal(new Point(1, 1), stop.StandPosition);
        Assert.Equal(4, stop.Targets.Count);
    }

    [Fact]
    public void PlanSegment_BlockedCrop_StandsOnNeighbor()
    {
        var grid = MockTileGrid.FromRows(new[] { "...", ".X.", "..." });

        var segment = RoutePlanner.PlanSegment(Assert.Single(CropGrouper.GroupByAdjacency(grid.CropTiles)), grid)!;

        var stop = Assert.Single(segment.Stops);
        Assert.False(grid.GetOrQuery(stop.StandPosition.X, stop.StandPosition.Y).IsBlocked);
    }

    [Fact]
    public void PlanSegment_NoReachableStand_ReturnsNull()
    {
        var grid = MockTileGrid.FromRows(new[] { "###", "#X#", "###" });

        Assert.Null(RoutePlanner.PlanSegment(new CropGroup(grid.CropTiles.ToList()), grid));
    }

    [Fact]
    public void PlanSegment_DisconnectedClusters_BothCovered()
    {
        var tiles = new List<TileInfo> { new(0, 0, false, false, true), new(9, 0, false, false, true) };
        var grid = MockTileGrid.FromRows(new[] { "C........C" });

        var segment = RoutePlanner.PlanSegment(new CropGroup(tiles), grid)!;

        Assert.Equal(2, segment.Stops.Count);
    }

    #endregion

    private static RouteSegment Segment(int x, int y) => Segment((x, y));

    private static RouteSegment Segment(params (int X, int Y)[] stands) =>
        new(stands.Select(s => new WateringAction(new Point(s.X, s.Y), new[] { new Point(s.X, s.Y) }, WateringAction.ActionType.Water)).ToArray());
}
