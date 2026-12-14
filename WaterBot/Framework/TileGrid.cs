using Microsoft.Xna.Framework;
using StardewValley;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// The bot's planning grid for one run: scans a location for crops that need watering
/// and pre-queries their neighborhoods for standing position selection.
/// </summary>
internal sealed class TileGrid : LocationTileGrid
{
    private readonly List<TileInfo> _cropTiles = new();
    private readonly HashSet<Point> _cropPositions = new();

    /// <summary>All tiles that have an unwatered crop, each listed once. Populated by <see cref="Load"/>.</summary>
    public IReadOnlyList<TileInfo> CropTiles => _cropTiles;

    /// <summary>
    /// Scan the given location for crop tiles and their neighborhoods.
    /// Only tiles near crops are stored — not the entire map.
    /// </summary>
    public void Load(GameLocation location, Farmer farmer)
    {
        Bind(location, farmer);
        _cropTiles.Clear();
        _cropPositions.Clear();

        // Pass 1: find all crop tiles in tilled ground and garden pots (not all W×H tiles)
        foreach (var (position, hoeDirt) in HoeDirtLookup.EnumerateHoeDirt(location))
        {
            if (!HoeDirtLookup.NeedsWatering(hoeDirt) || !_cropPositions.Add(position))
                continue;

            _cropTiles.Add(GetOrQuery(position.X, position.Y));
        }

        // Pass 2: scan the 8 neighbors of every crop tile so algorithms have
        // passability/water-source data for standing position selection
        foreach (var cropTile in _cropTiles)
        {
            foreach (var offset in GridMath.AllOffsets)
            {
                int nx = cropTile.X + offset.X;
                int ny = cropTile.Y + offset.Y;
                if (IsInBounds(nx, ny))
                    GetOrQuery(nx, ny);
            }
        }

        Logger.Debug($"TileGrid loaded: {CropTiles.Count} crop tiles, {CachedTileCount} total tiles scanned (map is {Width}x{Height}).");
    }

    /// <inheritdoc/>
    protected override bool IsCrop(Point position) => _cropPositions.Contains(position);
}
