using Microsoft.Xna.Framework;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// Places refill stops in a planned route around the can's capacity, instead of refilling
/// wherever the can happens to run dry. Each watered target costs one unit of water.
/// </summary>
internal static class RefillPlanner
{
    /// <summary>
    /// Insert refill stops so the can never runs dry. Before each refill, the planner looks at every
    /// point between targets in the last quarter of what the current water covers (a wider window refills too early and adds refills on large farms), and picks the point
    /// and source that add the least walking. A refill may fall between two targets of one stand;
    /// the stand is then split around it and the farmer walks back to finish.
    /// </summary>
    /// <param name="stops">The water stops, in walking order.</param>
    /// <param name="start">The farmer's tile.</param>
    /// <param name="waterLeft">Water in the can now.</param>
    /// <param name="capacity">A full can; <see cref="int.MaxValue"/> for a can that never runs out.</param>
    /// <param name="sources">Reachable water sources.</param>
    /// <param name="distances">Walking distance oracle.</param>
    public static List<WateringAction> InsertRefills(
        IReadOnlyList<WateringAction> stops,
        Point start,
        int waterLeft,
        int capacity,
        IReadOnlyList<WaterSource> sources,
        WalkDistances distances)
    {
        var units = new List<(int Stop, int Target)>();
        for (int s = 0; s < stops.Count; s++)
        {
            for (int t = 0; t < stops[s].Targets.Count; t++)
                units.Add((s, t));
        }

        if (units.Count <= waterLeft || capacity <= 0 || sources.Count == 0)
            return stops.ToList();

        var refills = new Dictionary<int, WaterSource>();
        int position = 0;
        int available = Math.Max(0, waterLeft);
        int window = Math.Max(1, capacity / 4);

        while (units.Count - position > available)
        {
            int latest = position + available;
            int earliest = Math.Max(position, latest - window);

            int bestBoundary = latest;
            var bestSource = sources[0];
            int bestDetour = int.MaxValue;

            for (int boundary = latest; boundary >= earliest; boundary--)
            {
                var (from, to) = Endpoints(stops, units, boundary, start);
                foreach (var source in sources)
                {
                    int detour = distances.Between(from, source.Stand) + distances.Between(source.Stand, to) - distances.Between(from, to);
                    if (detour < bestDetour)
                        (bestBoundary, bestSource, bestDetour) = (boundary, source, detour);
                }
            }

            refills[bestBoundary] = bestSource;
            position = bestBoundary;
            available = capacity;
        }

        Logger.Debug($"RefillPlanner: planned {refills.Count} refills for {units.Count} targets.");
        return Build(stops, refills);
    }

    /// <summary>Where the farmer is just before unit <paramref name="boundary"/> and where they go next.</summary>
    private static (Point From, Point To) Endpoints(IReadOnlyList<WateringAction> stops, List<(int Stop, int Target)> units, int boundary, Point start)
    {
        var (stop, target) = units[boundary];
        var to = stops[stop].StandPosition;
        if (target > 0)
            return (to, to);

        return (stop == 0 ? start : stops[stop - 1].StandPosition, to);
    }

    /// <summary>Rebuild the stop list with each refill before its unit, splitting stands where needed.</summary>
    private static List<WateringAction> Build(IReadOnlyList<WateringAction> stops, Dictionary<int, WaterSource> refills)
    {
        var result = new List<WateringAction>();
        int unit = 0;

        foreach (var stop in stops)
        {
            int sliceStart = 0;
            for (int t = 0; t < stop.Targets.Count; t++, unit++)
            {
                if (!refills.TryGetValue(unit, out var source))
                    continue;

                if (t > sliceStart)
                    result.Add(stop.Slice(sliceStart, t - sliceStart));
                result.Add(source.ToAction());
                sliceStart = t;
            }

            result.Add(sliceStart == 0 ? stop : stop.Slice(sliceStart, stop.Targets.Count - sliceStart));
        }

        return result;
    }
}
