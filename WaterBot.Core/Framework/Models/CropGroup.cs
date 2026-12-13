using Microsoft.Xna.Framework;

namespace WaterBot.Framework.Models;

/// <summary>
/// A cluster of nearby crop tiles that is planned and walked as a unit.
/// Contains uses O(1) HashSet lookup.
/// </summary>
internal sealed class CropGroup
{
    private readonly List<TileInfo> _tiles;
    private readonly HashSet<Point> _positions;

    /// <summary>The tiles in this group.</summary>
    public IReadOnlyList<TileInfo> Tiles => _tiles;

    /// <summary>
    /// Optional pre-determined stand that reaches every tile in the group (minimal cover grouping,
    /// where the stand is known at grouping time).
    /// </summary>
    public Point? StandingCenter { get; }

    public CropGroup(List<TileInfo> tiles, Point? standingCenter = null)
    {
        _tiles = tiles;
        _positions = new HashSet<Point>(tiles.Select(t => t.Position));
        StandingCenter = standingCenter;
    }

    /// <summary>Whether the group contains a tile at the given position. O(1).</summary>
    public bool Contains(Point position) => _positions.Contains(position);
}
