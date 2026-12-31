using Microsoft.Xna.Framework;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// Orders the stands of one group into a walk. Tries a row sweep and a column sweep
/// (boustrophedon, alternating direction each line) and a nearest-neighbor walk, and keeps
/// whichever is shortest, so regular fields sweep cleanly and irregular ones still order sensibly.
/// </summary>
internal static class StandOrderer
{
    public static List<WateringAction> Order(IReadOnlyList<WateringAction> stands)
    {
        if (stands.Count <= 2)
            return stands.OrderBy(s => s.StandPosition.Y).ThenBy(s => s.StandPosition.X).ToList();

        var candidates = new[]
        {
            Sweep(stands, byRows: true),
            Sweep(stands, byRows: false),
            NearestNeighbor(stands),
        };

        return candidates.OrderBy(Length).First();
    }

    /// <summary>Manhattan length of walking the stands in order.</summary>
    public static int Length(IReadOnlyList<WateringAction> ordered)
    {
        int total = 0;
        for (int i = 1; i < ordered.Count; i++)
            total += GridMath.ManhattanDistance(ordered[i - 1].StandPosition, ordered[i].StandPosition);
        return total;
    }

    private static List<WateringAction> Sweep(IReadOnlyList<WateringAction> stands, bool byRows)
    {
        int Line(WateringAction s) => byRows ? s.StandPosition.Y : s.StandPosition.X;
        int Along(WateringAction s) => byRows ? s.StandPosition.X : s.StandPosition.Y;

        var result = new List<WateringAction>(stands.Count);
        bool forward = true;
        foreach (var line in stands.GroupBy(Line).OrderBy(g => g.Key))
        {
            result.AddRange(forward ? line.OrderBy(Along) : line.OrderByDescending(Along));
            forward = !forward;
        }

        return result;
    }

    private static List<WateringAction> NearestNeighbor(IReadOnlyList<WateringAction> stands)
    {
        var remaining = stands.OrderBy(s => s.StandPosition.Y).ThenBy(s => s.StandPosition.X).ToList();
        var result = new List<WateringAction>(stands.Count) { remaining[0] };
        remaining.RemoveAt(0);

        while (remaining.Count > 0)
        {
            var from = result[^1].StandPosition;
            int best = 0;
            for (int i = 1; i < remaining.Count; i++)
            {
                if (GridMath.ManhattanDistance(from, remaining[i].StandPosition) < GridMath.ManhattanDistance(from, remaining[best].StandPosition))
                    best = i;
            }

            result.Add(remaining[best]);
            remaining.RemoveAt(best);
        }

        return result;
    }
}
