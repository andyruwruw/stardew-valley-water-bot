using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// Finds the <see cref="HoeDirt"/> on a tile, whether it is tilled ground (a terrain feature)
/// or the soil inside a garden pot (an <see cref="IndoorPot"/> object), and applies
/// <see cref="CropWateringRule"/> to it.
/// </summary>
internal static class HoeDirtLookup
{
    /// <summary>Get the dirt on a tile, checking terrain features first and then garden pots.</summary>
    public static HoeDirt? GetHoeDirtAt(GameLocation location, Point tile)
    {
        var vec = new Vector2(tile.X, tile.Y);

        if (location.terrainFeatures.TryGetValue(vec, out var feature) && feature is HoeDirt hoeDirt)
            return hoeDirt;

        if (location.objects.TryGetValue(vec, out var obj) && obj is IndoorPot pot)
            return pot.hoeDirt.Value;

        return null;
    }

    /// <summary>Enumerate every tile in the location that has dirt, from the ground or from garden pots.</summary>
    public static IEnumerable<(Point Tile, HoeDirt Dirt)> EnumerateHoeDirt(GameLocation location)
    {
        foreach (var pair in location.terrainFeatures.Pairs)
        {
            if (pair.Value is HoeDirt hoeDirt)
                yield return (new Point((int)pair.Key.X, (int)pair.Key.Y), hoeDirt);
        }

        foreach (var pair in location.objects.Pairs)
        {
            if (pair.Value is IndoorPot pot && pot.hoeDirt.Value is HoeDirt potDirt)
                yield return (new Point((int)pair.Key.X, (int)pair.Key.Y), potDirt);
        }
    }

    /// <summary>Whether the dirt on this tile needs watering.</summary>
    public static bool NeedsWatering(GameLocation location, Point tile)
    {
        return GetHoeDirtAt(location, tile) is HoeDirt hoeDirt && NeedsWatering(hoeDirt);
    }

    /// <summary>Whether this dirt needs watering, per <see cref="CropWateringRule"/>.</summary>
    public static bool NeedsWatering(HoeDirt hoeDirt)
    {
        return CropWateringRule.NeedsWatering(ToCropState(hoeDirt));
    }

    /// <summary>Build the game-free snapshot that <see cref="CropWateringRule"/> evaluates.</summary>
    private static CropState ToCropState(HoeDirt hoeDirt)
    {
        var crop = hoeDirt.crop;
        if (crop == null)
            return new CropState(HasCrop: false, IsDry: hoeDirt.state.Value == 0, false, false, 0, 0, 0, false);

        return new CropState(
            HasCrop: true,
            IsDry: hoeDirt.state.Value == 0,
            IsDead: crop.dead.Value,
            IsFullyGrown: crop.fullyGrown.Value,
            DayOfCurrentPhase: crop.dayOfCurrentPhase.Value,
            CurrentPhase: crop.currentPhase.Value,
            PhaseCount: crop.phaseDays.Count,
            RegrowsAfterHarvest: crop.RegrowsAfterHarvest());
    }
}
