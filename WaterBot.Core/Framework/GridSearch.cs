using Microsoft.Xna.Framework;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// The one breadth-first search over an <see cref="ITileGrid"/>. <see cref="Pathfinder"/>,
/// <see cref="WaterSourceFinder"/>, and reachability checks are all built on it, so they share
/// expansion order, visited handling, and path reconstruction.
/// </summary>
internal static class GridSearch
{
    /// <summary>
    /// Search outward from <paramref name="start"/> through orthogonal neighbors.
    /// </summary>
    /// <param name="start">Tile to search from. Always expanded, even if blocked.</param>
    /// <param name="grid">Grid to search.</param>
    /// <param name="canEnter">Whether a neighbor tile may be reached at all.</param>
    /// <param name="canExpand">Whether the search continues outward from a reached tile. Defaults to walkable tiles.</param>
    /// <param name="isGoal">Optional goal; the search stops at the first (nearest) tile that matches, including the start.</param>
    public static GridSearchResult Run(
        Point start,
        ITileGrid grid,
        Func<TileInfo, bool> canEnter,
        Func<TileInfo, bool>? canExpand = null,
        Func<TileInfo, bool>? isGoal = null)
    {
        canExpand ??= tile => !tile.IsBlocked;

        var distances = new Dictionary<Point, int> { [start] = 0 };
        var parents = new Dictionary<Point, Point>();

        if (isGoal != null && isGoal(grid.GetOrQuery(start.X, start.Y)))
            return new GridSearchResult(start, distances, parents, start);

        var queue = new Queue<Point>();
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            int nextDistance = distances[current] + 1;

            foreach (var neighbor in grid.GetOrthogonalNeighbors(current))
            {
                var position = neighbor.Position;
                if (distances.ContainsKey(position) || !canEnter(neighbor))
                    continue;

                distances[position] = nextDistance;
                parents[position] = current;

                if (isGoal != null && isGoal(neighbor))
                    return new GridSearchResult(start, distances, parents, position);

                if (canExpand(neighbor))
                    queue.Enqueue(position);
            }
        }

        return new GridSearchResult(start, distances, parents, goal: null);
    }
}

/// <summary>
/// Output of <see cref="GridSearch.Run"/>: distance to every reached tile, the parent links
/// for path reconstruction, and the goal tile if one was found.
/// </summary>
internal sealed class GridSearchResult
{
    private readonly Point _start;
    private readonly Dictionary<Point, int> _distances;
    private readonly Dictionary<Point, Point> _parents;

    /// <summary>The nearest tile that matched the goal, or null if none was reached.</summary>
    public Point? Goal { get; }

    /// <summary>Distance in steps from the start to every reached tile (start included at 0).</summary>
    public IReadOnlyDictionary<Point, int> Distances => _distances;

    public GridSearchResult(Point start, Dictionary<Point, int> distances, Dictionary<Point, Point> parents, Point? goal)
    {
        _start = start;
        _distances = distances;
        _parents = parents;
        Goal = goal;
    }

    /// <summary>Whether the search reached a tile.</summary>
    public bool Reached(Point position) => _distances.ContainsKey(position);

    /// <summary>The tile the search came from to reach <paramref name="position"/>, or null for the start or unreached tiles.</summary>
    public Point? ParentOf(Point position) => _parents.TryGetValue(position, out var parent) ? parent : null;

    /// <summary>
    /// Waypoints from the start to a reached tile, excluding the start and including the target.
    /// Returns null if the target was not reached.
    /// </summary>
    public Queue<Point>? PathTo(Point target)
    {
        if (!Reached(target))
            return null;

        var path = new List<Point>();
        for (var step = target; step != _start; step = _parents[step])
            path.Add(step);

        path.Reverse();
        return new Queue<Point>(path);
    }
}
