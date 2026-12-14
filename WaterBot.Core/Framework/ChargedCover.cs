using Microsoft.Xna.Framework;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// Cover with charged watering: every (stand, facing, level) use and every single-tile tap is a
/// candidate with a cost in ticks, and a weighted greedy set cover (Chvatal) repeatedly takes the use
/// with the lowest cost per newly watered crop. Keys in the priority queue go stale as crops get
/// covered, so they are re-checked lazily on pop. Opening a stand pays its walk once, so the other
/// uses from that stand get cheaper and are queued again. Redundant uses are then dropped and each
/// use is lowered to the cheapest level that still waters its crops.
/// </summary>
internal sealed class ChargedCover : CoverStrategy
{
    private readonly int _maxLevel;
    private readonly UseCostModel _costs;

    /// <param name="maxLevel">Highest charge level to plan, 1 to <see cref="ChargeShapes.MaxLevel"/>.</param>
    /// <param name="costs">What uses, water, and opening a stand cost in ticks.</param>
    public ChargedCover(int maxLevel, UseCostModel costs)
    {
        _maxLevel = Math.Clamp(maxLevel, 0, ChargeShapes.MaxLevel);
        _costs = costs;
    }

    public override List<WateringAction> Cover(IEnumerable<Point> crops, ITileGrid grid, Func<Point, bool>? canStand = null)
    {
        var positions = crops.Distinct().ToArray();
        var candidates = Candidates(positions, grid, canStand);
        var chosen = Choose(candidates, positions.Length);
        RemoveRedundant(chosen, candidates, positions.Length);
        return Build(chosen, candidates, positions);
    }

    /// <summary>A use the cover may pick, with the crops (by index) its shape waters.</summary>
    private sealed record Candidate(Point Stand, Point Aim, Facing Facing, int Level, int[] Crops);

    private double Cost(Candidate candidate, bool standOpen) => _costs.UseCost(candidate.Level) + (standOpen ? 0 : _costs.StandTicks);

    private List<Candidate> Candidates(Point[] positions, ITileGrid grid, Func<Point, bool>? canStand)
    {
        var validStands = new Dictionary<Point, bool>();
        bool Valid(Point stand)
        {
            if (!validStands.TryGetValue(stand, out bool valid))
                validStands[stand] = valid = IsValidStand(stand, grid, canStand);
            return valid;
        }

        var keyed = new Dictionary<(Point Stand, Point Aim, Facing Facing, int Level), List<int>>();
        void Add(Point stand, Point aim, Facing facing, int level, int crop)
        {
            var key = (stand, aim, facing, level);
            if (!keyed.TryGetValue(key, out var list))
                keyed[key] = list = new List<int>();
            list.Add(crop);
        }

        for (int index = 0; index < positions.Length; index++)
        {
            var crop = positions[index];
            foreach (var offset in CoverPlanner.DefaultReach)
            {
                var stand = new Point(crop.X - offset.X, crop.Y - offset.Y);
                if (Valid(stand))
                    Add(stand, crop, GridMath.FacingToward(stand, crop), 0, index);
            }

            for (int level = 1; level <= _maxLevel; level++)
            {
                foreach (var facing in GridMath.Facings)
                {
                    var step = GridMath.Step(facing);
                    foreach (var offset in ChargeShapes.Offsets(level, facing))
                    {
                        var aim = new Point(crop.X - offset.X, crop.Y - offset.Y);
                        var stand = new Point(aim.X - step.X, aim.Y - step.Y);
                        if (Valid(stand) && !IsWater(aim, grid))
                            Add(stand, aim, facing, level, index);
                    }
                }
            }
        }

        var candidates = keyed
            .Where(entry => !IsDominated(entry.Key, entry.Value, positions))
            .Select(entry => new Candidate(entry.Key.Stand, entry.Key.Aim, entry.Key.Facing, entry.Key.Level, entry.Value.ToArray()))
            .OrderBy(c => c.Stand.Y).ThenBy(c => c.Stand.X).ThenBy(c => c.Facing).ThenBy(c => c.Level).ThenBy(c => c.Aim.Y).ThenBy(c => c.Aim.X)
            .ToList();

        Logger.Debug($"ChargedCover: {candidates.Count} candidate uses from {validStands.Count(s => s.Value)} stands for {positions.Length} crops.");
        return candidates;
    }

    /// <summary>A charged use whose crops a lower level (or a tap) aimed at the same tile also waters, for less.</summary>
    private static bool IsDominated((Point Stand, Point Aim, Facing Facing, int Level) key, List<int> crops, Point[] positions)
    {
        for (int lower = 0; lower < key.Level; lower++)
        {
            if (crops.All(crop => ChargeShapes.Covers(key.Aim, key.Facing, lower, positions[crop])))
                return true;
        }

        return false;
    }

    private static bool IsWater(Point tile, ITileGrid grid) =>
        grid.IsInBounds(tile.X, tile.Y) && grid.GetOrQuery(tile.X, tile.Y).IsWaterSource;

    private List<int> Choose(List<Candidate> candidates, int cropCount)
    {
        var covered = new bool[cropCount];
        var openStands = new HashSet<Point>();
        var byStand = new Dictionary<Point, List<int>>();
        var queue = new PriorityQueue<int, (double Ratio, int Index)>();

        for (int i = 0; i < candidates.Count; i++)
        {
            var candidate = candidates[i];
            if (!byStand.TryGetValue(candidate.Stand, out var list))
                byStand[candidate.Stand] = list = new List<int>();
            list.Add(i);
            queue.Enqueue(i, (Cost(candidate, false) / candidate.Crops.Length, i));
        }

        int Fresh(int i) => candidates[i].Crops.Count(crop => !covered[crop]);

        var chosen = new List<int>();
        while (queue.TryDequeue(out int index, out _))
        {
            int fresh = Fresh(index);
            if (fresh == 0)
                continue;

            var candidate = candidates[index];
            double ratio = Cost(candidate, openStands.Contains(candidate.Stand)) / fresh;
            if (queue.TryPeek(out _, out var next) && ratio > next.Ratio)
            {
                queue.Enqueue(index, (ratio, index));
                continue;
            }

            chosen.Add(index);
            foreach (int crop in candidate.Crops)
                covered[crop] = true;

            if (!openStands.Add(candidate.Stand))
                continue;

            foreach (int other in byStand[candidate.Stand])
            {
                int otherFresh = Fresh(other);
                if (otherFresh > 0)
                    queue.Enqueue(other, (Cost(candidates[other], true) / otherFresh, other));
            }
        }

        return chosen;
    }

    /// <summary>Drop chosen uses whose crops are all watered by other chosen uses, most expensive first.</summary>
    private void RemoveRedundant(List<int> chosen, List<Candidate> candidates, int cropCount)
    {
        var coverCount = new int[cropCount];
        foreach (int index in chosen)
        {
            foreach (int crop in candidates[index].Crops)
                coverCount[crop]++;
        }

        foreach (int index in chosen.OrderByDescending(i => _costs.UseCost(candidates[i].Level)).ToList())
        {
            var crops = candidates[index].Crops;
            if (crops.Any(crop => coverCount[crop] < 2))
                continue;

            chosen.Remove(index);
            foreach (int crop in crops)
                coverCount[crop]--;
        }
    }

    /// <summary>Give each crop to the first chosen use that waters it, lower each use, and group uses by stand.</summary>
    private static List<WateringAction> Build(List<int> chosen, List<Candidate> candidates, Point[] positions)
    {
        var assigned = new bool[positions.Length];
        var uses = new Dictionary<Point, List<Placement>>();
        var standOrder = new List<Point>();

        foreach (int index in chosen)
        {
            var candidate = candidates[index];
            var tiles = candidate.Crops.Where(crop => !assigned[crop]).ToList();
            if (tiles.Count == 0)
                continue;

            foreach (int crop in tiles)
                assigned[crop] = true;

            var targets = tiles.Select(crop => positions[crop]).ToList();
            var use = candidate.Level == 0
                ? Placement.Tap(candidate.Stand, candidate.Aim)
                : Placement.Charged(candidate.Stand, candidate.Facing, candidate.Level, targets).Downgrade(targets);

            if (!uses.TryGetValue(candidate.Stand, out var list))
            {
                uses[candidate.Stand] = list = new List<Placement>();
                standOrder.Add(candidate.Stand);
            }
            list.Add(use);
        }

        int uncovered = assigned.Count(a => !a);
        if (uncovered > 0)
            Logger.Debug($"ChargedCover: {uncovered} crops have no valid stand.");

        return standOrder
            .Select(stand => new WateringAction(
                stand,
                uses[stand].OrderBy(use => use.Facing).ThenByDescending(use => use.Level),
                WateringAction.ActionType.Water))
            .ToList();
    }
}
