using Microsoft.Xna.Framework;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// The tiles a watering can waters at each charge level, matching the game's
/// <c>Tool.tilesAffected</c>: every shape starts at the origin (the tile aimed at) and runs away
/// from the farmer, so a shape aimed at the tile in front never includes the farmer's own tile.
/// </summary>
internal static class ChargeShapes
{
    /// <summary>The highest charge level: an iridium can with the Reaching enchantment.</summary>
    public const int MaxLevel = 5;

    /// <summary>Per level: how many tiles deep from the origin, and the sideways half-width.</summary>
    private static readonly (int Depth, int HalfWidth)[] Extents =
    {
        (1, 0),
        (3, 0),
        (5, 0),
        (3, 1),
        (6, 1),
        (5, 2),
    };

    private static readonly Point[][][] Table = BuildTable();

    /// <summary>Offsets from the origin for a level and facing.</summary>
    public static IReadOnlyList<Point> Offsets(int level, Facing facing) => Table[level][(int)facing];

    /// <summary>The tiles watered by a use aimed at <paramref name="origin"/>.</summary>
    public static IEnumerable<Point> Tiles(Point origin, Facing facing, int level) =>
        Offsets(level, facing).Select(offset => new Point(origin.X + offset.X, origin.Y + offset.Y));

    /// <summary>Whether a use aimed at <paramref name="origin"/> waters <paramref name="tile"/>.</summary>
    public static bool Covers(Point origin, Facing facing, int level, Point tile)
    {
        var forward = GridMath.Step(facing);
        int dx = tile.X - origin.X;
        int dy = tile.Y - origin.Y;
        int depth = dx * forward.X + dy * forward.Y;
        int side = forward.X == 0 ? dx : dy;
        var extent = Extents[level];
        return depth >= 0 && depth < extent.Depth && Math.Abs(side) <= extent.HalfWidth;
    }

    private static Point[][][] BuildTable()
    {
        var table = new Point[MaxLevel + 1][][];
        for (int level = 0; level <= MaxLevel; level++)
        {
            table[level] = new Point[GridMath.Facings.Count][];
            var (depthCount, halfWidth) = Extents[level];

            foreach (var facing in GridMath.Facings)
            {
                var forward = GridMath.Step(facing);
                var side = new Point(forward.Y == 0 ? 0 : 1, forward.X == 0 ? 0 : 1);
                var offsets = new List<Point>();

                for (int depth = 0; depth < depthCount; depth++)
                {
                    for (int s = -halfWidth; s <= halfWidth; s++)
                        offsets.Add(new Point(forward.X * depth + side.X * s, forward.Y * depth + side.Y * s));
                }

                table[level][(int)facing] = offsets.ToArray();
            }
        }

        return table;
    }
}
