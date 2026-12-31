using Microsoft.Xna.Framework;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// Search for the nearest water source to refill the watering can, built on <see cref="GridSearch"/>.
/// Stateless.
/// </summary>
internal static class WaterSourceFinder
{
    /// <summary>
    /// Find the nearest reachable water source from the given start position.
    /// Returns a <see cref="WateringAction"/> with the standing position and refill target,
    /// or null if no water source is reachable.
    /// </summary>
    public static WateringAction? FindNearest(Point start, ITileGrid grid)
    {
        // Walk through walkable tiles; water tiles may be reached even when blocked (ponds),
        // but the search never continues through them.
        var result = GridSearch.Run(
            start,
            grid,
            canEnter: tile => !tile.IsBlocked || tile.IsWaterSource,
            isGoal: tile => tile.IsWaterSource);

        if (result.Goal is not Point water)
        {
            Logger.Warn("WaterSourceFinder: no reachable water source found.");
            return null;
        }

        // If the water tile is blocked, stand on the tile the search came from
        var waterTile = grid.GetOrQuery(water.X, water.Y);
        var standPos = waterTile.IsBlocked ? result.ParentOf(water) ?? water : water;

        return new WateringAction(standPos, new[] { water }, WateringAction.ActionType.Refill);
    }

    /// <summary>
    /// Every reachable water source, one per stand tile, so a planner can pick a source by where the
    /// work is rather than by where the farmer happens to be.
    /// </summary>
    public static List<WaterSource> FindAll(Point start, ITileGrid grid, int maxDistance = Reachability.DefaultMaxDistance)
    {
        var result = GridSearch.Run(
            start,
            grid,
            canEnter: tile => !tile.IsBlocked || tile.IsWaterSource,
            maxDistance: maxDistance);

        var sources = new List<WaterSource>();
        var stands = new HashSet<Point>();

        foreach (var position in result.Distances.Keys)
        {
            var tile = grid.GetOrQuery(position.X, position.Y);
            if (!tile.IsWaterSource)
                continue;

            Point? stand = tile.IsBlocked
                ? grid.GetOrthogonalNeighbors(position).Where(n => !n.IsBlocked && result.Reached(n.Position)).Select(n => (Point?)n.Position).FirstOrDefault()
                : position;

            if (stand is Point standPos && stands.Add(standPos))
                sources.Add(new WaterSource(position, standPos));
        }

        return sources;
    }
}
