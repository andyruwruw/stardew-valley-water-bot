using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Buildings;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// Finds unwatered pet bowls and plans where to stand to water them.
/// Stateless, like <see cref="WaterSourceFinder"/>.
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

    /// <summary>
    /// Plan one watering action per bowl, visiting bowls nearest-first from <paramref name="start"/>.
    /// Bowls with no walkable orthogonal neighbor are skipped.
    /// </summary>
    public static List<WateringAction> PlanBowlActions(IEnumerable<IReadOnlyCollection<Point>> bowls, Point start, ITileGrid grid)
    {
        var actions = new List<WateringAction>();
        var remaining = bowls.ToList();
        var from = start;

        while (remaining.Count > 0)
        {
            WateringAction? best = null;
            IReadOnlyCollection<Point>? bestBowl = null;
            int bestDistance = int.MaxValue;

            foreach (var bowl in remaining)
            {
                var action = PlanBowlAction(bowl, from, grid);
                if (action == null)
                    continue;

                int distance = ManhattanDistance(action.StandPosition, from);
                if (distance < bestDistance)
                {
                    best = action;
                    bestBowl = bowl;
                    bestDistance = distance;
                }
            }

            if (best == null)
                break;

            actions.Add(best);
            remaining.Remove(bestBowl!);
            from = best.StandPosition;
        }

        return actions;
    }

    /// <summary>
    /// Pick the walkable tile orthogonally adjacent to the bowl that is closest to <paramref name="from"/>,
    /// targeting the bowl tile next to it. Returns null if the bowl is fully enclosed.
    /// </summary>
    public static WateringAction? PlanBowlAction(IReadOnlyCollection<Point> bowlTiles, Point from, ITileGrid grid)
    {
        Point? bestStand = null;
        Point bestTarget = default;
        int bestDistance = int.MaxValue;

        foreach (var bowlTile in bowlTiles)
        {
            foreach (var neighbor in grid.GetOrthogonalNeighbors(bowlTile))
            {
                if (neighbor.IsBlocked || bowlTiles.Contains(neighbor.Position))
                    continue;

                int distance = ManhattanDistance(neighbor.Position, from);
                if (distance < bestDistance)
                {
                    bestStand = neighbor.Position;
                    bestTarget = bowlTile;
                    bestDistance = distance;
                }
            }
        }

        return bestStand is Point stand
            ? new WateringAction(stand, new[] { bestTarget }, WateringAction.ActionType.Water)
            : null;
    }

    private static int ManhattanDistance(Point a, Point b)
    {
        return Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);
    }
}
