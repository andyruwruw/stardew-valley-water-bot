using Microsoft.Xna.Framework;
using StardewValley;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// A <see cref="TileGridBase"/> backed by a live game location: tiles are queried from the game's
/// collision and water APIs on first use and cached. <see cref="FarmerMover"/> builds a fresh one per
/// path so collision data is current; <see cref="TileGrid"/> extends it with a crop scan.
///
/// Coordinate convention: all (x, y) parameters and Point values use standard
/// game coordinates where x = column and y = row. No coordinate swapping anywhere.
/// </summary>
internal class LocationTileGrid : TileGridBase
{
    /// <summary>The location being queried.</summary>
    protected GameLocation Location { get; private set; } = null!;

    /// <summary>The farmer whose collision box is used for passability.</summary>
    protected Farmer Farmer { get; private set; } = null!;

    /// <summary>Create a grid over the given location for the given farmer.</summary>
    public LocationTileGrid(GameLocation location, Farmer farmer)
    {
        Bind(location, farmer);
    }

    /// <summary>Create an unbound grid; the subclass binds it later via <see cref="Bind"/>.</summary>
    protected LocationTileGrid()
    {
    }

    /// <summary>Point the grid at a location and farmer, clearing the cache.</summary>
    protected void Bind(GameLocation location, Farmer farmer)
    {
        Location = location;
        Farmer = farmer;
        Reset(location.map.Layers[0].LayerWidth, location.map.Layers[0].LayerHeight);
    }

    /// <summary>Whether the tile has a crop that needs watering. The base grid tracks no crops.</summary>
    protected virtual bool IsCrop(Point position) => false;

    /// <inheritdoc/>
    protected override TileInfo Query(int x, int y)
    {
        // isCollidingPosition returns true when the tile BLOCKS movement.
        // Rectangle constructor: (x pixels, y pixels, width, height)
        bool isBlocked = Location.isCollidingPosition(
            new Rectangle(x * 64 + 1, y * 64 + 1, 62, 62),
            Game1.viewport, isFarmer: true, -1, glider: false, Farmer);

        bool isWaterSource = Location.CanRefillWateringCanOnTile(x, y);

        return new TileInfo(x, y, isBlocked, isWaterSource, IsCrop(new Point(x, y)));
    }
}
