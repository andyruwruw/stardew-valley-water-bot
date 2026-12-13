using Microsoft.Xna.Framework;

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

    /// <summary>Manhattan (taxicab) distance between two tiles.</summary>
    public static int ManhattanDistance(Point a, Point b)
    {
        return Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);
    }
}
