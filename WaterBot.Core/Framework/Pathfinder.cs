using Microsoft.Xna.Framework;

namespace WaterBot.Framework;

/// <summary>
/// BFS pathfinding through an <see cref="ITileGrid"/>, built on <see cref="GridSearch"/>.
/// Stateless, no game dependency — testable with MockTileGrid.
/// </summary>
internal static class Pathfinder
{
    /// <summary>
    /// BFS pathfinding from start to end through walkable tiles.
    /// Returns a queue of tile waypoints (excluding start, including end), or null if unreachable.
    /// The end tile is allowed even if blocked (farmer may need to reach a blocked crop's neighbor).
    /// </summary>
    public static Queue<Point>? FindPath(Point start, Point end, ITileGrid grid)
    {
        var result = GridSearch.Run(
            start,
            grid,
            canEnter: tile => !tile.IsBlocked || tile.Position == end,
            isGoal: tile => tile.Position == end);

        return result.Goal is Point goal ? result.PathTo(goal) : null;
    }
}
