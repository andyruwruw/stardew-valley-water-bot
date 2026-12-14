using Microsoft.Xna.Framework;
using WaterBot.Framework;
using WaterBot.Framework.Models;
using Xunit;

namespace WaterBot.Tests.Planning;

/// <summary>
/// Route quality numbers for one planned run. <paramref name="Ticks"/> is the run's length in game
/// ticks: walking, charging, watering, and refill animations.
/// </summary>
internal sealed record RouteMetrics(int Stands, int PathTiles, int Refills, int UnplannedRefills, int Turns, int Uses = 0, int Water = 0, int Ticks = 0);

/// <summary>
/// Walks a planned stop list the way the bot would, using real <see cref="Pathfinder"/> paths,
/// and measures it. If the can runs dry before a use, it refills at the nearest water and walks
/// back, like the bot's unplanned refill.
/// </summary>
internal sealed class RouteSimulator
{
    private readonly ITileGrid _grid;
    private readonly int _capacity;
    private readonly UseTiming _timing;
    private readonly List<Point> _targeted = new();
    private Point _position;
    private Point? _lastStep;
    private int _water;
    private int _pathTiles;
    private int _refills;
    private int _unplannedRefills;
    private int _turns;
    private int _uses;
    private int _waterUsed;
    private int _useTicks;

    /// <summary>Every target watered, in order, including pet bowl tiles.</summary>
    public IReadOnlyList<Point> Targeted => _targeted;

    public RouteSimulator(ITileGrid grid, Point start, int water, int capacity, UseTiming? timing = null)
    {
        _grid = grid;
        _position = start;
        _water = water;
        _capacity = capacity;
        _timing = timing ?? UseTiming.Vanilla;
    }

    public RouteMetrics Run(IEnumerable<WateringAction> stops, Point? returnTo = null)
    {
        int stands = 0;
        Point? lastStand = null;
        bool refilledSince = false;
        foreach (var stop in stops)
        {
            WalkTo(stop.StandPosition);
            if (stop.Type == WateringAction.ActionType.Refill)
            {
                Refill();
                refilledSince = true;
                continue;
            }

            // A stand split around a refill is one stand visited twice, not two stands
            if (!(refilledSince && lastStand == stop.StandPosition))
                stands++;
            lastStand = stop.StandPosition;
            refilledSince = false;
            foreach (var use in stop.Uses)
            {
                Assert.Equal(stop.StandPosition, use.Stand);
                Assert.All(use.Tiles, tile => Assert.True(use.Covers(tile), $"{use} does not reach ({tile.X},{tile.Y})."));

                if (_water < use.Water)
                    UnplannedRefill(stop.StandPosition);

                _water -= use.Water;
                _waterUsed += use.Water;
                _uses++;
                _useTicks += _timing.UseTicks(use.Level);
                _targeted.AddRange(use.Tiles);
            }
        }

        if (returnTo is Point home)
            WalkTo(home);

        int ticks = _pathTiles * _timing.WalkTicksPerTile + _useTicks + _refills * _timing.ReleaseTicks;
        return new RouteMetrics(stands, _pathTiles, _refills, _unplannedRefills, _turns, _uses, _waterUsed, ticks);
    }

    private void Refill()
    {
        _water = _capacity;
        _refills++;
    }

    private void UnplannedRefill(Point resumeAt)
    {
        var refill = WaterSourceFinder.FindNearest(_position, _grid);
        Assert.NotNull(refill);
        WalkTo(refill!.StandPosition);
        Refill();
        _unplannedRefills++;
        WalkTo(resumeAt);
    }

    private void WalkTo(Point target)
    {
        var path = Pathfinder.FindPath(_position, target, _grid);
        Assert.True(path != null, $"No path from {_position} to {target}.");

        foreach (var step in path!)
        {
            Assert.Equal(1, GridMath.ManhattanDistance(_position, step));
            var direction = new Point(step.X - _position.X, step.Y - _position.Y);
            if (_lastStep is Point last && last != direction)
                _turns++;
            _lastStep = direction;
            _position = step;
            _pathTiles++;
        }
    }
}
