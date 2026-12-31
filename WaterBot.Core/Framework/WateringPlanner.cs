using System.Diagnostics;
using Microsoft.Xna.Framework;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>Everything the planner needs to know about one run.</summary>
/// <param name="Start">The farmer's tile.</param>
/// <param name="Grid">The location's tiles.</param>
/// <param name="Crops">Crops that need water.</param>
/// <param name="Bowls">Unwatered pet bowls, each as the tiles that fill it; empty to skip bowls.</param>
/// <param name="UseSmallGrouping">One group per cover stand instead of proximity groups.</param>
/// <param name="WaterLeft">Water in the can now.</param>
/// <param name="Capacity">A full can; <see cref="int.MaxValue"/> for a can that never runs out.</param>
/// <param name="ReturnTo">Where the walk must end, or null for an open walk.</param>
/// <param name="MaxLevel">Highest charge level to plan; 0 waters one tile per use.</param>
/// <param name="Timing">How long uses take; vanilla speed if null.</param>
internal sealed record PlanRequest(
    Point Start,
    ITileGrid Grid,
    IReadOnlyList<TileInfo> Crops,
    IReadOnlyList<IReadOnlyCollection<Point>> Bowls,
    bool UseSmallGrouping,
    int WaterLeft,
    int Capacity,
    Point? ReturnTo,
    int MaxLevel = 0,
    UseTiming? Timing = null);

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
/// reachability, grouping, the cover (taps or charged uses), group ordering, pet bowl insertion,
/// and refill placement.
/// </summary>
internal static class WateringPlanner
{
    /// <summary>Walking charged for the first use at a stand, about the usual hop between stands.</summary>
    private const int StandWalkTiles = 3;

    public static RoutePlan Plan(PlanRequest request)
    {
        var timer = Stopwatch.StartNew();
        var grid = request.Grid;
        bool needsRefills = request.Capacity != int.MaxValue;

        var bowlStands = request.Bowls.SelectMany(bowl => PetBowlPlanner.CandidateStands(bowl, grid));
        var reachability = Reachability.Analyze(request.Start, grid, request.Crops, bowlStands);
        Func<Point, bool> canStand = reachability.CanStandOn;
        var crops = reachability.ReachableCrops;

        List<WaterSource>? sources = null;
        List<WaterSource> Sources() => sources ??= WaterSourceFinder.FindAll(request.Start, grid);

        CoverStrategy cover = TapCover.Instance;
        if (request.MaxLevel > 0)
        {
            var timing = request.Timing ?? UseTiming.Vanilla;
            var costs = new UseCostModel(
                timing,
                needsRefills ? WaterTicks(crops, Sources(), request.Capacity, timing) : 0,
                StandWalkTiles * timing.WalkTicksPerTile);
            cover = new CheapestCover(costs, TapCover.Instance, new ChargedCover(request.MaxLevel, costs));
        }

        var segments = crops.Count == 0
            ? new List<RouteSegment>()
            : request.UseSmallGrouping
                ? cover.Cover(crops.Select(c => c.Position), grid, canStand).Select(stop => new RouteSegment(new[] { stop })).ToList()
                : CropGrouper.GroupByAdjacency(crops)
                    .Select(group => RoutePlanner.PlanSegment(group, grid, canStand, cover))
                    .OfType<RouteSegment>()
                    .ToList();

        var distances = new WalkDistances(grid);
        var stops = RoutePlanner.OrderSegments(segments, request.Start, request.ReturnTo, distances)
            .SelectMany(segment => segment.Stops)
            .ToList();

        stops = PetBowlPlanner.InsertIntoRoute(stops, request.Bowls, request.Start, request.ReturnTo, grid, canStand, distances);

        if (needsRefills && stops.Sum(stop => stop.Water) > request.WaterLeft)
            stops = RefillPlanner.InsertRefills(stops, request.Start, request.WaterLeft, request.Capacity, Sources(), distances);

        Logger.Debug($"WateringPlanner: {crops.Count} reachable crops ({reachability.UnreachableCrops.Count} unreachable), "
            + $"{segments.Count} segments, {stops.Count} stops, max level {request.MaxLevel}, {distances.FloodCount} flood fills, {timer.ElapsedMilliseconds} ms.");

        return new RoutePlan(stops, reachability);
    }

    /// <summary>
    /// What one unit of water is worth in ticks: a refill trip (there and back from the average crop to
    /// its nearest water, plus the refill animation) spread over a full can.
    /// </summary>
    private static double WaterTicks(IReadOnlyList<TileInfo> crops, IReadOnlyList<WaterSource> sources, int capacity, UseTiming timing)
    {
        if (sources.Count == 0 || crops.Count == 0 || capacity <= 0)
            return 0;

        double averageTrip = crops.Average(crop => sources.Min(source => GridMath.ManhattanDistance(crop.Position, source.Stand)));
        return (2 * averageTrip * timing.WalkTicksPerTile + timing.ReleaseTicks) / capacity;
    }
}
