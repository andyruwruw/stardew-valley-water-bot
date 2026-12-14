using Microsoft.Xna.Framework;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// Places refill stops in a planned route around the can's capacity, instead of refilling
/// wherever the can happens to run dry. Each use costs its charge level plus one water, and a use
/// is never split, so a refill falls between uses.
/// </summary>
internal static class RefillPlanner
{
    /// <summary>
    /// Insert refill stops so the can never runs dry. Before each refill, the planner looks at every
    /// point between uses in the last quarter can of what the current water covers (a wider window
    /// refills too early and adds refills on large farms), and picks the point and source that add
    /// the least walking. A refill may fall between two uses of one stand; the stand is then split
    /// around it and the farmer walks back to finish.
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
        var units = new List<(int Stop, int Use)>();
        var used = new List<int> { 0 };
        for (int s = 0; s < stops.Count; s++)
        {
            for (int u = 0; u < stops[s].Uses.Count; u++)
            {
                units.Add((s, u));
                used.Add(used[^1] + stops[s].Uses[u].Water);
            }
        }

        int total = used[^1];
        if (total <= waterLeft || capacity <= 0 || sources.Count == 0)
            return stops.ToList();

        var refills = new Dictionary<int, WaterSource>();
        int position = 0;
        int available = Math.Max(0, waterLeft);
        int window = Math.Max(1, capacity / 4);

        while (total - used[position] > available)
        {
            int latest = position;
            while (latest < units.Count && used[latest + 1] - used[position] <= available)
                latest++;

            int earliest = position;
            while (earliest < latest && used[earliest] - used[position] < available - window)
                earliest++;
            if (refills.ContainsKey(position))
                earliest = Math.Max(earliest, Math.Min(position + 1, latest));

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

            if (refills.ContainsKey(bestBoundary))
            {
                Logger.Warn("RefillPlanner: a single use needs more water than the can holds.");
                break;
            }

            refills[bestBoundary] = bestSource;
            position = bestBoundary;
            available = capacity;
        }

        Logger.Debug($"RefillPlanner: planned {refills.Count} refills for {total} water over {units.Count} uses.");
        return Build(stops, refills);
    }

    /// <summary>Where the farmer is just before unit <paramref name="boundary"/> and where they go next.</summary>
    private static (Point From, Point To) Endpoints(IReadOnlyList<WateringAction> stops, List<(int Stop, int Use)> units, int boundary, Point start)
    {
        var (stop, use) = units[boundary];
        var to = stops[stop].StandPosition;
        if (use > 0)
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
            for (int u = 0; u < stop.Uses.Count; u++, unit++)
            {
                if (!refills.TryGetValue(unit, out var source))
                    continue;

                if (u > sliceStart)
                    result.Add(stop.Slice(sliceStart, u - sliceStart));
                result.Add(source.ToAction());
                sliceStart = u;
            }

            result.Add(sliceStart == 0 ? stop : stop.Slice(sliceStart, stop.Uses.Count - sliceStart));
        }

        return result;
    }
}
