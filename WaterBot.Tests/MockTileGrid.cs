using Microsoft.Xna.Framework;
using WaterBot.Framework;
using WaterBot.Framework.Models;

namespace WaterBot.Tests;

/// <summary>
/// Test implementation of <see cref="ITileGrid"/> built from a character grid.
/// Shares bounds, caching, and neighbor logic with the game grids via <see cref="TileGridBase"/>.
///
/// Legend:
///   '.' = walkable empty
///   'C' = crop (needs watering, walkable)
///   '#' = blocked
///   '~' = water source (walkable)
///   'W' = water source (blocked)
///   'X' = blocked crop
///   'P' = blocked non-crop (pet bowl, building)
/// </summary>
internal class MockTileGrid : TileGridBase
{
    private readonly char[,] _grid;
    private readonly List<TileInfo> _cropTiles = new();

    /// <summary>All crop tiles in the grid.</summary>
    public IReadOnlyList<TileInfo> CropTiles => _cropTiles;

    /// <summary>
    /// Build a MockTileGrid from a 2D char array.
    /// First index is row (y), second is column (x).
    /// </summary>
    public MockTileGrid(char[,] grid)
    {
        _grid = grid;
        Reset(grid.GetLength(1), grid.GetLength(0));

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                var tile = GetOrQuery(x, y);
                if (tile.NeedsWatering)
                    _cropTiles.Add(tile);
            }
        }
    }

    /// <summary>Build a grid from text rows, one string per row (y), one character per column (x).</summary>
    public static MockTileGrid FromRows(IReadOnlyList<string> rows)
    {
        var grid = new char[rows.Count, rows[0].Length];
        for (int y = 0; y < rows.Count; y++)
        {
            for (int x = 0; x < rows[y].Length; x++)
                grid[y, x] = rows[y][x];
        }

        return new MockTileGrid(grid);
    }

    /// <inheritdoc/>
    protected override TileInfo Query(int x, int y)
    {
        // Out-of-grid tiles are blocked empty
        if (!IsInBounds(x, y))
            return new TileInfo(x, y, isBlocked: true, isWaterSource: false, needsWatering: false);

        char c = _grid[y, x];
        bool isBlocked = c is '#' or 'W' or 'X' or 'P';
        bool isWaterSource = c is '~' or 'W';
        bool needsWatering = c is 'C' or 'X';

        return new TileInfo(x, y, isBlocked, isWaterSource, needsWatering);
    }
}
