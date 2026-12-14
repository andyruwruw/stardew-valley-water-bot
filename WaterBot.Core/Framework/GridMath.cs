using Microsoft.Xna.Framework;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// Shared tile grid geometry: neighbor offset tables and distance functions.
/// </summary>
internal static class GridMath
{
    /// <summary>Offsets to the 4 orthogonal neighbors (up, down, left, right).</summary>
    public static readonly IReadOnlyList<Point> OrthogonalOffsets = new Point[]
    {
        new(0, -1), new(0, 1), new(-1, 0), new(1, 0)
    };

    /// <summary>Offsets to the 4 diagonal neighbors.</summary>
    public static readonly IReadOnlyList<Point> DiagonalOffsets = new Point[]
    {
        new(-1, -1), new(1, -1), new(-1, 1), new(1, 1)
    };

    /// <summary>Offsets to all 8 surrounding neighbors, orthogonal first.</summary>
    public static readonly IReadOnlyList<Point> AllOffsets = OrthogonalOffsets.Concat(DiagonalOffsets).ToArray();

    /// <summary>Every facing, in the game's order.</summary>
    public static readonly IReadOnlyList<Facing> Facings = new[] { Facing.Up, Facing.Right, Facing.Down, Facing.Left };

    /// <summary>Manhattan (taxicab) distance between two tiles.</summary>
    public static int ManhattanDistance(Point a, Point b)
    {
        return Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);
    }

    /// <summary>The one-tile step in a facing direction.</summary>
    public static Point Step(Facing facing) => facing switch
    {
        Facing.Up => new Point(0, -1),
        Facing.Right => new Point(1, 0),
        Facing.Down => new Point(0, 1),
        _ => new Point(-1, 0)
    };

    /// <summary>The facing from one tile toward another, vertical first on a diagonal, down for the same tile.</summary>
    public static Facing FacingToward(Point from, Point to)
    {
        if (to.Y < from.Y) return Facing.Up;
        if (to.Y > from.Y) return Facing.Down;
        if (to.X < from.X) return Facing.Left;
        if (to.X > from.X) return Facing.Right;
        return Facing.Down;
    }
}
