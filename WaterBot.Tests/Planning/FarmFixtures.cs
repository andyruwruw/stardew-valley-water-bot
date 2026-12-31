using System.Text;
using Microsoft.Xna.Framework;

namespace WaterBot.Tests.Planning;

/// <summary>
/// A test farm drawn in the <see cref="MockTileGrid"/> legend, plus 'S' for the farmer's start tile
/// and 'P' for pet bowl tiles (one bowl per 'P').
/// </summary>
internal sealed class FarmFixture
{
    public string Name { get; }
    public IReadOnlyList<string> Rows { get; }
    public Point Start { get; }
    public IReadOnlyList<IReadOnlyCollection<Point>> Bowls { get; }

    public FarmFixture(string name, IReadOnlyList<string> rows)
    {
        Name = name;
        Rows = rows;

        var bowls = new List<IReadOnlyCollection<Point>>();
        for (int y = 0; y < rows.Count; y++)
        {
            for (int x = 0; x < rows[y].Length; x++)
            {
                if (rows[y][x] == 'S')
                    Start = new Point(x, y);
                else if (rows[y][x] == 'P')
                    bowls.Add(new[] { new Point(x, y) });
            }
        }

        Bowls = bowls;
    }

    public MockTileGrid CreateGrid() => MockTileGrid.FromRows(Rows.Select(r => r.Replace('S', '.')).ToList());

    public override string ToString() => Name;
}

/// <summary>The end-to-end planning fixtures from the improvement plan (8.1).</summary>
internal static class FarmFixtures
{
    public static readonly FarmFixture SmallField = new("small-field", new[]
    {
        "~~~~~~~~~~~~~~",
        "..............",
        ".S............",
        "...CCCCCC.....",
        "...CCCCCC.....",
        "...CCCCCC.....",
        "...CCCCCC.....",
        "...CCCCCC.....",
        "..............",
    });

    public static readonly FarmFixture TrellisRows = new("trellis-rows", new[]
    {
        "~~~~~~~~~~~~~~~~",
        "................",
        ".S..............",
        "..XXXXXXXXXXXX..",
        "................",
        "..XXXXXXXXXXXX..",
        "................",
        "..XXXXXXXXXXXX..",
        "................",
    });

    public static readonly FarmFixture Checkerboard = new("checkerboard", BuildCheckerboard());

    public static readonly FarmFixture PondSplit = new("pond-split", new[]
    {
        "S.......................",
        "........................",
        ".CCCCCCCC.WWWW.CCCCCCCC.",
        ".CCCCCCCC.WWWW.CCCCCCCC.",
        ".CCCCCCCC.WWWW.CCCCCCCC.",
        ".CCCCCCCC.WWWW.CCCCCCCC.",
        ".CCCCCCCC.WWWW.CCCCCCCC.",
        ".CCCCCCCC.WWWW.CCCCCCCC.",
        ".CCCCCCCC.WWWW.CCCCCCCC.",
        ".CCCCCCCC.WWWW.CCCCCCCC.",
        "........................",
    });

    public static readonly FarmFixture WalledOff = new("walled-off", new[]
    {
        "~~~~~~~~~~~~~~~",
        "...............",
        ".S....#######..",
        "..CCC.#CCCCC#..",
        "..CCC.#CCCCC#..",
        "..CCC.#######..",
        "...............",
    });

    public static readonly FarmFixture WithBowls = new("with-bowls", new[]
    {
        "~~~~~~~~~~~~~~~~~~~~",
        "....................",
        ".SP.................",
        "...CCCC......CCCC...",
        "...CCCC......CCCC...",
        "...CCCC......CCCC...",
        "...................P",
    });

    public static readonly FarmFixture LargeFarm = new("large-farm", BuildLargeFarm());

    /// <summary>3-wide beds, 6 deep, between 1-tile paths: the layout charged 3x6 uses fit exactly.</summary>
    public static readonly FarmFixture Beds = new("beds", new[]
    {
        "~~~~~~~~~~~~~~~~~~~",
        "...................",
        ".S.................",
        "..CCC.CCC.CCC.CCC..",
        "..CCC.CCC.CCC.CCC..",
        "..CCC.CCC.CCC.CCC..",
        "..CCC.CCC.CCC.CCC..",
        "..CCC.CCC.CCC.CCC..",
        "..CCC.CCC.CCC.CCC..",
        "...................",
    });

    /// <summary>A field under sprinklers ('#') whose 3x3 areas are already watered, leaving 1-wide dry lines.</summary>
    public static readonly FarmFixture SprinklerGaps = new("sprinkler-gaps", BuildSprinklerGaps());

    public static IEnumerable<FarmFixture> All => new[]
    {
        SmallField, TrellisRows, Checkerboard, PondSplit, WalledOff, WithBowls, LargeFarm,
    };

    /// <summary>Every fixture, plus the layouts that matter for charged watering.</summary>
    public static IEnumerable<FarmFixture> Charged => All.Concat(new[] { Beds, SprinklerGaps });

    private static string[] BuildSprinklerGaps()
    {
        var rows = new List<string> { new('~', 20), new('.', 20), ".S" + new string('.', 18) };
        for (int y = 3; y < 16; y++)
        {
            var row = new StringBuilder();
            for (int x = 0; x < 20; x++)
            {
                int fx = x - 2, fy = y - 3;
                bool inField = x >= 2 && x < 19;
                bool line = fx % 4 == 0 || fy % 4 == 0;
                bool sprinkler = fx % 4 == 2 && fy % 4 == 2;
                row.Append(!inField ? '.' : sprinkler ? '#' : line ? 'C' : '.');
            }
            rows.Add(row.ToString());
        }

        rows.Add(new string('.', 20));
        return rows.ToArray();
    }

    private static string[] BuildCheckerboard()
    {
        var rows = new List<string> { new('~', 16), new('.', 16), ".S" + new string('.', 14) };
        for (int y = 3; y < 13; y++)
        {
            var row = new StringBuilder();
            for (int x = 0; x < 16; x++)
                row.Append(x >= 2 && x < 14 && (x + y) % 2 == 0 ? 'C' : '.');
            rows.Add(row.ToString());
        }

        rows.Add(new string('.', 16));
        return rows.ToArray();
    }

    /// <summary>A 60x40 farm with 1500 crops in four fields, a river on the left and a pond in the middle.</summary>
    private static string[] BuildLargeFarm()
    {
        const int width = 60, height = 40;
        var rows = new List<string>();
        for (int y = 0; y < height; y++)
        {
            var row = new StringBuilder();
            for (int x = 0; x < width; x++)
            {
                char c = '.';
                if (x == 0)
                    c = 'W';
                else if (x >= 28 && x <= 31 && y >= 18 && y <= 21)
                    c = 'W';
                else if (IsField(x, y))
                    c = 'C';
                else if (x == 2 && y == 2)
                    c = 'S';
                row.Append(c);
            }

            rows.Add(row.ToString());
        }

        return rows.ToArray();

        static bool IsField(int x, int y)
        {
            bool inColumns = (x >= 4 && x < 29) || (x >= 32 && x < 57);
            bool inRows = (y >= 4 && y < 19) || (y >= 22 && y < 37);
            bool inPondMargin = x >= 27 && x <= 32 && y >= 17 && y <= 22;
            return inColumns && inRows && !inPondMargin;
        }
    }
}
