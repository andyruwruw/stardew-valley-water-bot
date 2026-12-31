using Microsoft.Xna.Framework;

namespace WaterBot.Framework;

/// <summary>
/// Walking distances between tiles for route planning, built on <see cref="GridSearch"/>.
/// Each tile a distance is asked from gets one flood fill, cached for the rest of the plan,
/// so walls and ponds are respected where Manhattan distance would cut straight through them.
/// </summary>
internal sealed class WalkDistances
{
    /// <summary>Distance reported between tiles with no walking path, large enough to never be chosen.</summary>
    public const int Unreachable = 1_000_000;

    private readonly ITileGrid _grid;
    private readonly int _maxDistance;
    private readonly Dictionary<Point, IReadOnlyDictionary<Point, int>> _floods = new();

    public WalkDistances(ITileGrid grid, int maxDistance = Reachability.DefaultMaxDistance)
    {
        _grid = grid;
        _maxDistance = maxDistance;
    }

    /// <summary>Number of flood fills run so far, for planning diagnostics.</summary>
    public int FloodCount => _floods.Count;

    /// <summary>Steps to walk from <paramref name="from"/> to <paramref name="to"/>, or <see cref="Unreachable"/>.</summary>
    public int Between(Point from, Point to)
    {
        if (from == to)
            return 0;

        if (!_floods.ContainsKey(from) && _floods.TryGetValue(to, out var reverse))
            return reverse.TryGetValue(from, out int back) ? back : Unreachable;

        return From(from).TryGetValue(to, out int distance) ? distance : Unreachable;
    }

    /// <summary>Total steps to walk from <paramref name="start"/> through every point in order.</summary>
    public int PathLength(Point start, IEnumerable<Point> points)
    {
        int total = 0;
        var current = start;
        foreach (var point in points)
        {
            total += Between(current, point);
            current = point;
        }

        return total;
    }

    /// <summary>Distances from a tile to every tile reachable from it.</summary>
    public IReadOnlyDictionary<Point, int> From(Point from)
    {
        if (!_floods.TryGetValue(from, out var distances))
        {
            distances = GridSearch.Run(from, _grid, canEnter: tile => !tile.IsBlocked, maxDistance: _maxDistance).Distances;
            _floods[from] = distances;
        }

        return distances;
    }
}
