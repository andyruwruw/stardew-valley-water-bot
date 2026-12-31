using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Buildings;

namespace WaterBot.Framework;

/// <summary>
/// Finds unwatered pet bowls in a location. Planning where to stand lives in <see cref="PetBowlPlanner"/>.
/// </summary>
internal static class PetBowlFinder
{
    /// <summary>
    /// Get the tiles that fill each unwatered pet bowl in the location, one list per bowl. The game only
    /// fills a bowl from tiles with its <c>PetBowl</c> property, which is one tile of the vanilla 2x2.
    /// </summary>
    public static List<List<Point>> FindUnwateredBowls(GameLocation location)
    {
        var bowls = new List<List<Point>>();

        foreach (var bowl in location.buildings.OfType<PetBowl>())
        {
            if (bowl.watered.Value)
                continue;

            var tiles = new List<Point>();
            for (int x = bowl.tileX.Value; x < bowl.tileX.Value + bowl.tilesWide.Value; x++)
            {
                for (int y = bowl.tileY.Value; y < bowl.tileY.Value + bowl.tilesHigh.Value; y++)
                {
                    string? value = null;
                    if (bowl.doesTileHaveProperty(x, y, "PetBowl", "Buildings", ref value))
                        tiles.Add(new Point(x, y));
                }
            }

            if (tiles.Count > 0)
                bowls.Add(tiles);
        }

        return bowls;
    }

    /// <summary>Get the pet bowl occupying a tile, or null if there is none.</summary>
    public static PetBowl? GetBowlAt(GameLocation location, Point tile)
    {
        return location.buildings.OfType<PetBowl>().FirstOrDefault(bowl =>
            tile.X >= bowl.tileX.Value && tile.X < bowl.tileX.Value + bowl.tilesWide.Value
            && tile.Y >= bowl.tileY.Value && tile.Y < bowl.tileY.Value + bowl.tilesHigh.Value);
    }
}
