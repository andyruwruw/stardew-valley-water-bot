using Microsoft.Xna.Framework;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// Plans where to stand to water pet bowls and where in the route to do it. The bowl tiles come
/// from the mod's PetBowlFinder. Stateless.
/// </summary>
internal static class PetBowlPlanner
{
    /// <summary>How many of the cheapest-looking insertion slots get an exact walking distance check.</summary>
    private const int ExactSlotsPerBowl = 12;

    /// <summary>
    /// Every way to water a bowl: each walkable tile orthogonally next to a bowl tile, paired with that
    /// bowl tile. Optionally filtered by <paramref name="canStand"/> (reachability).
    /// </summary>
    public static List<WateringAction> Candidates(IReadOnlyCollection<Point> bowlTiles, ITileGrid grid, Func<Point, bool>? canStand = null)
    {
        var candidates = new List<WateringAction>();
        foreach (var bowlTile in bowlTiles)
        {
            foreach (var neighbor in grid.GetOrthogonalNeighbors(bowlTile))
            {
                if (neighbor.IsBlocked || bowlTiles.Contains(neighbor.Position))
                    continue;
                if (canStand != null && !canStand(neighbor.Position))
                    continue;

                candidates.Add(new WateringAction(neighbor.Position, new[] { bowlTile }, WateringAction.ActionType.Water));
            }
        }

        return candidates;
    }

    /// <summary>The tiles a bowl could be watered from, for reachability analysis.</summary>
    public static IEnumerable<Point> CandidateStands(IReadOnlyCollection<Point> bowlTiles, ITileGrid grid) =>
        Candidates(bowlTiles, grid).Select(a => a.StandPosition);

    /// <summary>
    /// Pick the candidate stand closest to <paramref name="from"/>. Returns null if the bowl is fully enclosed.
    /// </summary>
    public static WateringAction? PlanBowlAction(IReadOnlyCollection<Point> bowlTiles, Point from, ITileGrid grid) =>
        Candidates(bowlTiles, grid)
            .OrderBy(a => GridMath.ManhattanDistance(a.StandPosition, from))
            .FirstOrDefault();

    /// <summary>
    /// Insert each bowl as a stop where it adds the least walking: before, between, or after the
    /// existing stops, from whichever of its candidate stands is cheapest there. Bowls with no
    /// reachable stand are skipped.
    /// </summary>
    public static List<WateringAction> InsertIntoRoute(
        IReadOnlyList<WateringAction> stops,
        IEnumerable<IReadOnlyCollection<Point>> bowls,
        Point start,
        Point? end,
        ITileGrid grid,
        Func<Point, bool>? canStand,
        WalkDistances distances)
    {
        var route = stops.ToList();

        foreach (var bowl in bowls)
        {
            var candidates = Candidates(bowl, grid, canStand);
            if (candidates.Count == 0)
            {
                Logger.Debug("PetBowlPlanner: bowl has no reachable stand, skipping.");
                continue;
            }

            // Walking distances need a flood fill per tile, so only the slots that look cheapest
            // by Manhattan distance are measured exactly.
            var best = Enumerable.Range(0, route.Count + 1)
                .SelectMany(index => candidates.Select(candidate => (index, candidate)))
                .OrderBy(slot => InsertionCost(route, slot.index, slot.candidate.StandPosition, start, end, GridMath.ManhattanDistance))
                .Take(ExactSlotsPerBowl)
                .OrderBy(slot => InsertionCost(route, slot.index, slot.candidate.StandPosition, start, end, distances.Between))
                .First();

            route.Insert(best.index, best.candidate);
        }

        return route;
    }

    /// <summary>Extra walking caused by visiting <paramref name="stand"/> just before stop <paramref name="index"/>.</summary>
    private static int InsertionCost(List<WateringAction> route, int index, Point stand, Point start, Point? end, Func<Point, Point, int> distance)
    {
        var before = index == 0 ? start : route[index - 1].StandPosition;
        Point? after = index == route.Count ? end : route[index].StandPosition;

        int cost = distance(before, stand);
        if (after is Point next)
            cost += distance(stand, next) - distance(before, next);
        return cost;
    }
}
