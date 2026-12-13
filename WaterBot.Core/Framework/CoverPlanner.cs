using Microsoft.Xna.Framework;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// Chooses where to stand so every crop is in reach of some stand, using as few stands as the
/// greedy set cover finds. Shared by both grouping modes. Stand order is decided separately
/// by <see cref="StandOrderer"/>.
/// </summary>
internal static class CoverPlanner
{
    /// <summary>
    /// Offsets from a stand to the tiles it can water: itself and its 8 neighbors. Watering can
    /// upgrades (charged area watering) are not used yet; a different reach can be passed in.
    /// </summary>
    public static readonly IReadOnlyList<Point> DefaultReach = new[] { Point.Zero }.Concat(GridMath.AllOffsets).ToArray();

    private static readonly Comparer<Point> ReadingOrder = Comparer<Point>.Create((a, b) =>
        a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));

    /// <summary>
    /// Greedy cover: repeatedly take the stand that reaches the most uncovered crops, ties broken
    /// by reading order (top row first, then left first). Coverage counts are kept exact by
    /// decrementing only the stands that reach a newly covered crop, using buckets keyed by count.
    /// Crops with no valid stand are left out.
    /// </summary>
    /// <param name="crops">Crop positions to cover.</param>
    /// <param name="grid">Grid used to reject blocked stands.</param>
    /// <param name="canStand">Optional extra stand filter, typically reachability from the farmer.</param>
    /// <param name="reach">Offsets a stand can water; defaults to <see cref="DefaultReach"/>.</param>
    public static List<WateringAction> Cover(
        IEnumerable<Point> crops,
        ITileGrid grid,
        Func<Point, bool>? canStand = null,
        IReadOnlyList<Point>? reach = null)
    {
        reach ??= DefaultReach;

        var standsOfCrop = new Dictionary<Point, List<Point>>();
        var cropsOfStand = new Dictionary<Point, List<Point>>();
        var rejected = new HashSet<Point>();

        foreach (var crop in crops)
        {
            if (standsOfCrop.ContainsKey(crop))
                continue;

            var stands = new List<Point>();
            standsOfCrop[crop] = stands;

            foreach (var offset in reach)
            {
                var stand = new Point(crop.X - offset.X, crop.Y - offset.Y);
                if (!cropsOfStand.TryGetValue(stand, out var reached))
                {
                    if (rejected.Contains(stand) || !IsValidStand(stand, grid, canStand))
                    {
                        rejected.Add(stand);
                        continue;
                    }

                    reached = new List<Point>();
                    cropsOfStand[stand] = reached;
                }

                reached.Add(crop);
                stands.Add(stand);
            }
        }

        var buckets = new SortedSet<Point>[reach.Count + 1];
        for (int i = 0; i < buckets.Length; i++)
            buckets[i] = new SortedSet<Point>(ReadingOrder);

        var counts = new Dictionary<Point, int>();
        foreach (var (stand, reached) in cropsOfStand)
        {
            counts[stand] = reached.Count;
            buckets[reached.Count].Add(stand);
        }

        var covered = new HashSet<Point>();
        var result = new List<WateringAction>();
        int top = reach.Count;

        while (true)
        {
            while (top > 0 && buckets[top].Count == 0)
                top--;
            if (top == 0)
                break;

            var best = buckets[top].Min;
            buckets[top].Remove(best);

            var targets = cropsOfStand[best].Where(c => !covered.Contains(c)).OrderBy(c => c, ReadingOrder).ToList();
            result.Add(new WateringAction(best, targets, WateringAction.ActionType.Water));

            foreach (var crop in targets)
            {
                covered.Add(crop);
                foreach (var other in standsOfCrop[crop])
                {
                    if (other == best || !buckets[counts[other]].Remove(other))
                        continue;

                    counts[other]--;
                    buckets[counts[other]].Add(other);
                }
            }
        }

        int uncovered = standsOfCrop.Count - covered.Count;
        if (uncovered > 0)
            Logger.Debug($"CoverPlanner: {uncovered} crops have no valid stand.");

        return result;
    }

    private static bool IsValidStand(Point stand, ITileGrid grid, Func<Point, bool>? canStand) =>
        grid.IsInBounds(stand.X, stand.Y)
        && !grid.GetOrQuery(stand.X, stand.Y).IsBlocked
        && (canStand == null || canStand(stand));
}
