using Microsoft.Xna.Framework;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// Plans the stops inside each crop group and the order the groups are walked in.
/// All methods are stateless.
/// </summary>
internal static class RoutePlanner
{
    /// <summary>Cap on 2-opt improvement passes, so a pathological layout can't stall planning.</summary>
    private const int MaxImprovementPasses = 20;

    /// <summary>
    /// Plan the stops for one group: its pre-chosen stand for a minimal cover group, otherwise the
    /// shared cover over the group's crops in sweep order. Returns null if no crop can be reached.
    /// </summary>
    public static RouteSegment? PlanSegment(CropGroup group, ITileGrid grid, Func<Point, bool>? canStand = null)
    {
        if (group.StandingCenter is Point center)
        {
            var action = new WateringAction(center, group.Tiles.Select(t => t.Position), WateringAction.ActionType.Water);
            return new RouteSegment(new[] { action });
        }

        var stands = CoverPlanner.Cover(group.Tiles.Select(t => t.Position), grid, canStand);
        return stands.Count == 0 ? null : new RouteSegment(StandOrderer.Order(stands));
    }

    /// <summary>
    /// Order segments into one walk from <paramref name="start"/>: greedy nearest entry (either end of
    /// each segment), then 2-opt passes that reverse runs of segments while that shortens the walk.
    /// Distances are real walking distances.
    /// </summary>
    /// <param name="segments">Segments to order.</param>
    /// <param name="start">The farmer's tile.</param>
    /// <param name="end">Where the walk must finish (return to start), or null for an open walk.</param>
    /// <param name="distances">Walking distance oracle.</param>
    public static List<RouteSegment> OrderSegments(IReadOnlyList<RouteSegment> segments, Point start, Point? end, WalkDistances distances)
    {
        var route = NearestFirst(segments, start, distances);
        Improve(route, start, end, distances);

        Logger.Debug($"RoutePlanner: ordered {route.Count} segments from ({start.X}, {start.Y}).");
        return route;
    }

    private static List<RouteSegment> NearestFirst(IReadOnlyList<RouteSegment> segments, Point start, WalkDistances distances)
    {
        var remaining = segments.ToList();
        var route = new List<RouteSegment>(segments.Count);
        var current = start;

        while (remaining.Count > 0)
        {
            int best = 0;
            bool reverse = false;
            int bestDistance = int.MaxValue;

            for (int i = 0; i < remaining.Count; i++)
            {
                int forward = distances.Between(current, remaining[i].Entry);
                int backward = distances.Between(current, remaining[i].Exit);
                if (forward < bestDistance)
                    (best, reverse, bestDistance) = (i, false, forward);
                if (backward < bestDistance)
                    (best, reverse, bestDistance) = (i, true, backward);
            }

            var next = reverse ? remaining[best].Reversed() : remaining[best];
            remaining.RemoveAt(best);
            route.Add(next);
            current = next.Exit;
        }

        return route;
    }

    /// <summary>
    /// 2-opt over segments: reversing the run <c>i..j</c> also reverses each segment in it, which
    /// leaves the links inside the run the same length, so only the two outer links are compared.
    /// </summary>
    private static void Improve(List<RouteSegment> route, Point start, Point? end, WalkDistances distances)
    {
        for (int pass = 0; pass < MaxImprovementPasses; pass++)
        {
            bool improved = false;

            for (int i = 0; i < route.Count; i++)
            {
                for (int j = i; j < route.Count; j++)
                {
                    var before = i == 0 ? start : route[i - 1].Exit;
                    Point? after = j == route.Count - 1 ? end : route[j + 1].Entry;

                    int current = distances.Between(before, route[i].Entry) + LinkCost(route[j].Exit, after, distances);
                    int reversed = distances.Between(before, route[j].Exit) + LinkCost(route[i].Entry, after, distances);

                    if (reversed >= current)
                        continue;

                    route.Reverse(i, j - i + 1);
                    for (int k = i; k <= j; k++)
                        route[k] = route[k].Reversed();
                    improved = true;
                }
            }

            if (!improved)
                return;
        }
    }

    private static int LinkCost(Point from, Point? to, WalkDistances distances) =>
        to is Point target ? distances.Between(from, target) : 0;
}
