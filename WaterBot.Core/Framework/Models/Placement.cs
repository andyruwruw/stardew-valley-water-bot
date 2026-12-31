using Microsoft.Xna.Framework;

namespace WaterBot.Framework.Models;

/// <summary>
/// One use of the watering can from a stand: aimed at a tile, facing a direction, charged to a
/// level. A tap (level 0) can be aimed at any tile around the stand, like clicking a tile; a charged
/// use is aimed at the tile in front, like charging with the keyboard or a controller.
/// </summary>
internal sealed class Placement
{
    /// <summary>Where the farmer stands.</summary>
    public Point Stand { get; }

    /// <summary>The tile the can is aimed at, where the shape starts.</summary>
    public Point Aim { get; }

    /// <summary>The way the farmer faces, which orients the shape.</summary>
    public Facing Facing { get; }

    /// <summary>Charge level, 0 for a single-tile tap.</summary>
    public int Level { get; }

    /// <summary>The planned targets this use is responsible for, a subset of its shape.</summary>
    public IReadOnlyList<Point> Tiles { get; }

    private Placement(Point stand, Point aim, Facing facing, int level, IEnumerable<Point> tiles)
    {
        Stand = stand;
        Aim = aim;
        Facing = facing;
        Level = level;
        Tiles = tiles.ToArray();
    }

    /// <summary>A single-tile use aimed straight at <paramref name="target"/>.</summary>
    public static Placement Tap(Point stand, Point target) =>
        new(stand, target, GridMath.FacingToward(stand, target), 0, new[] { target });

    /// <summary>A use aimed at the tile in front of the stand, charged to <paramref name="level"/>.</summary>
    public static Placement Charged(Point stand, Facing facing, int level, IEnumerable<Point> tiles)
    {
        var step = GridMath.Step(facing);
        return new(stand, new Point(stand.X + step.X, stand.Y + step.Y), facing, level, tiles);
    }

    /// <summary>Water this use takes from a can that isn't bottomless.</summary>
    public int Water => Level + 1;

    /// <summary>Every tile the shape waters, planned or not.</summary>
    public IEnumerable<Point> Shape => ChargeShapes.Tiles(Aim, Facing, Level);

    /// <summary>Whether the shape waters <paramref name="tile"/>.</summary>
    public bool Covers(Point tile) => ChargeShapes.Covers(Aim, Facing, Level, tile);

    /// <summary>
    /// The cheapest use like this one that still waters every tile in <paramref name="dry"/>: same
    /// stand, aim, and facing, lowest level whose shape covers them. Returns this use if none is lower.
    /// </summary>
    public Placement Downgrade(IReadOnlyCollection<Point> dry)
    {
        for (int level = 0; level < Level; level++)
        {
            if (dry.All(tile => ChargeShapes.Covers(Aim, Facing, level, tile)))
                return new Placement(Stand, Aim, Facing, level, dry);
        }

        return dry.Count == Tiles.Count ? this : new Placement(Stand, Aim, Facing, Level, dry);
    }

    public override string ToString() => $"L{Level} {Facing} from ({Stand.X},{Stand.Y}) x{Tiles.Count}";
}
