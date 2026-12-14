using Microsoft.Xna.Framework;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// Shared <see cref="ITileGrid"/> behavior: bounds checking, a per-tile cache, and neighbor
/// iteration. Subclasses only decide how to look up a tile that isn't cached yet, via <see cref="Query"/>.
/// </summary>
internal abstract class TileGridBase : ITileGrid
{
    private readonly Dictionary<Point, TileInfo> _tiles = new();

    /// <inheritdoc/>
    public int Width { get; private set; }

    /// <inheritdoc/>
    public int Height { get; private set; }

    /// <summary>Number of tiles currently cached.</summary>
    protected int CachedTileCount => _tiles.Count;

    /// <inheritdoc/>
    public bool IsInBounds(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;

    /// <inheritdoc/>
    public TileInfo? GetTile(Point position) => _tiles.GetValueOrDefault(position);

    /// <inheritdoc/>
    public TileInfo GetOrQuery(int x, int y)
    {
        var key = new Point(x, y);
        if (_tiles.TryGetValue(key, out var existing))
            return existing;

        var tile = Query(x, y);
        _tiles[key] = tile;
        return tile;
    }

    /// <inheritdoc/>
    public IEnumerable<TileInfo> GetOrthogonalNeighbors(Point position) => GetNeighbors(position, GridMath.OrthogonalOffsets);

    /// <inheritdoc/>
    public IEnumerable<TileInfo> GetAllNeighbors(Point position) => GetNeighbors(position, GridMath.AllOffsets);

    /// <summary>
    /// Drop a cached tile so the next lookup re-queries it, for example after a path through it failed.
    /// </summary>
    public void Invalidate(Point position)
    {
        _tiles.Remove(position);
    }

    /// <summary>Look up a tile that is not cached yet.</summary>
    protected abstract TileInfo Query(int x, int y);

    /// <summary>Clear the cache and set the grid dimensions.</summary>
    protected void Reset(int width, int height)
    {
        _tiles.Clear();
        Width = width;
        Height = height;
    }

    private IEnumerable<TileInfo> GetNeighbors(Point position, IReadOnlyList<Point> offsets)
    {
        foreach (var offset in offsets)
        {
            int nx = position.X + offset.X;
            int ny = position.Y + offset.Y;
            if (IsInBounds(nx, ny))
                yield return GetOrQuery(nx, ny);
        }
    }
}
