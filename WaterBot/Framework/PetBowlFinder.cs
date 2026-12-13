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
    /// Get the occupied tiles of each unwatered pet bowl in the location, one list per bowl.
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
                    tiles.Add(new Point(x, y));
            }

            bowls.Add(tiles);
        }

        return bowls;
    }
}
