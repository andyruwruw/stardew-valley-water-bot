using System.Diagnostics;
using Microsoft.Xna.Framework;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>Everything the planner needs to know about one run.</summary>
/// <param name="Start">The farmer's tile.</param>
/// <param name="Grid">The location's tiles.</param>
/// <param name="Crops">Crops that need water.</param>
/// <param name="Bowls">Unwatered pet bowls, each as its occupied tiles; empty to skip bowls.</param>
/// <param name="UseSmallGrouping">One group per cover stand instead of proximity groups.</param>
/// <param name="WaterLeft">Water in the can now.</param>
/// <param name="Capacity">A full can; <see cref="int.MaxValue"/> for a can that never runs out.</param>
/// <param name="ReturnTo">Where the walk must end, or null for an open walk.</param>
internal sealed record PlanRequest(
    Point Start,
    ITileGrid Grid,
    IReadOnlyList<TileInfo> Crops,
    IReadOnlyList<IReadOnlyCollection<Point>> Bowls,
    bool UseSmallGrouping,
    int WaterLeft,
    int Capacity,
    Point? ReturnTo);

/// <summary>A planned run: every stop in walking order, refills included.</summary>
internal sealed class RoutePlan
{
    /// <summary>Water and refill stops, in walking order.</summary>
    public IReadOnlyList<WateringAction> Stops { get; }

    /// <summary>Which crops can be reached, and walking distances from the start.</summary>
    public Reachability Reachability { get; }

    /// <summary>Whether there is nothing to do.</summary>
    public bool IsEmpty => Stops.Count == 0;

    public RoutePlan(IReadOnlyList<WateringAction> stops, Reachability reachability)
    {
        Stops = stops;
        Reachability = reachability;
    }
}

/// <summary>
/// Plans a whole run in one place, so the bot and the end-to-end tests share the same pipeline:
/// reachability, grouping, the shared cover, group ordering, pet bowl insertion, and refill placement.
/// </summary>
internal static class WateringPlanner
{
    public static RoutePlan Plan(PlanRequest request)
    {
        var timer = Stopwatch.StartNew();
        var grid = request.Grid;

        var bowlStands = request.Bowls.SelectMany(bowl => PetBowlPlanner.CandidateStands(bowl, grid));
        var reachability = Reachability.Analyze(request.Start, grid, request.Crops, bowlStands);
        Func<Point, bool> canStand = reachability.CanStandOn;
        var crops = reachability.ReachableCrops;

        var groups = crops.Count == 0
            ? new List<CropGroup>()
            : request.UseSmallGrouping
                ? CropGrouper.GroupByMinimalCover(crops, grid, canStand)
                : CropGrouper.GroupByAdjacency(crops);

        var segments = groups
            .Select(group => RoutePlanner.PlanSegment(group, grid, canStand))
            .OfType<RouteSegment>()
            .ToList();

        var distances = new WalkDistances(grid);
        var stops = RoutePlanner.OrderSegments(segments, request.Start, request.ReturnTo, distances)
            .SelectMany(segment => segment.Stops)
            .ToList();

        stops = PetBowlPlanner.InsertIntoRoute(stops, request.Bowls, request.Start, request.ReturnTo, grid, canStand, distances);

        int targets = stops.Sum(stop => stop.Targets.Count);
        if (targets > request.WaterLeft && request.Capacity != int.MaxValue)
        {
            var sources = WaterSourceFinder.FindAll(request.Start, grid);
            stops = RefillPlanner.InsertRefills(stops, request.Start, request.WaterLeft, request.Capacity, sources, distances);
        }

        Logger.Debug($"WateringPlanner: {crops.Count} reachable crops ({reachability.UnreachableCrops.Count} unreachable), "
            + $"{groups.Count} groups, {stops.Count} stops, {distances.FloodCount} flood fills, {timer.ElapsedMilliseconds} ms.");

        return new RoutePlan(stops, reachability);
    }
}
