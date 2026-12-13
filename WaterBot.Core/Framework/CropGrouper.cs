using Microsoft.Xna.Framework;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// Groups crop tiles into clusters, either by proximity or one group per cover stand.
/// All methods are stateless.
/// </summary>
internal static class CropGrouper
{
    /// <summary>
    /// Offsets to every tile within Chebyshev distance 2. Two crops this close can share a stand
    /// (the stand between them reaches both), so they belong in the same group.
    /// </summary>
    private static readonly Point[] GroupingOffsets = BuildGroupingOffsets();

    /// <summary>
    /// Group crop tiles by proximity: crops within Chebyshev distance 2 of each other end up in
    /// the same group, so diagonal and gapped layouts stay together. Uses iterative DFS to avoid
    /// stack overflow on large farms.
    /// </summary>
    public static List<CropGroup> GroupByAdjacency(IReadOnlyList<TileInfo> cropTiles)
    {
        var groups = new List<CropGroup>();
        var byPosition = new Dictionary<Point, TileInfo>();
        foreach (var tile in cropTiles)
            byPosition.TryAdd(tile.Position, tile);
        var visited = new HashSet<Point>();

        foreach (var tile in cropTiles)
        {
            if (!visited.Add(tile.Position))
                continue;

            var group = new List<TileInfo>();
            var stack = new Stack<TileInfo>();
            stack.Push(tile);

            while (stack.Count > 0)
            {
                var current = stack.Pop();
                group.Add(current);

                foreach (var offset in GroupingOffsets)
                {
                    var position = new Point(current.X + offset.X, current.Y + offset.Y);
                    if (byPosition.TryGetValue(position, out var neighbor) && visited.Add(position))
                        stack.Push(neighbor);
                }
            }

            groups.Add(new CropGroup(group));
        }

        Logger.Debug($"CropGrouper: adjacency grouping produced {groups.Count} groups from {cropTiles.Count} crop tiles.");
        return groups;
    }

    /// <summary>
    /// One group per stand of the shared greedy cover (<see cref="CoverPlanner"/>), so the route
    /// orders individual stands across the whole farm. Crops with no valid stand are left out.
    /// </summary>
    public static List<CropGroup> GroupByMinimalCover(IReadOnlyList<TileInfo> cropTiles, ITileGrid grid, Func<Point, bool>? canStand = null)
    {
        var byPosition = new Dictionary<Point, TileInfo>();
        foreach (var tile in cropTiles)
            byPosition.TryAdd(tile.Position, tile);

        var groups = CoverPlanner.Cover(byPosition.Keys, grid, canStand)
            .Select(stand => new CropGroup(stand.Targets.Select(p => byPosition[p]).ToList(), stand.StandPosition))
            .ToList();

        Logger.Debug($"CropGrouper: minimal cover produced {groups.Count} groups from {cropTiles.Count} crop tiles.");
        return groups;
    }

    private static Point[] BuildGroupingOffsets()
    {
        var offsets = new List<Point>();
        for (int dy = -2; dy <= 2; dy++)
        {
            for (int dx = -2; dx <= 2; dx++)
            {
                if (dx != 0 || dy != 0)
                    offsets.Add(new Point(dx, dy));
            }
        }

        return offsets.ToArray();
    }
}
