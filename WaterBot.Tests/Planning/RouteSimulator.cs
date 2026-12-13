using Microsoft.Xna.Framework;
using WaterBot.Framework;
using WaterBot.Framework.Models;
using Xunit;

namespace WaterBot.Tests.Planning;

/// <summary>Route quality numbers for one planned run.</summary>
internal sealed record RouteMetrics(int Stands, int PathTiles, int Refills, int UnplannedRefills, int Turns);

/// <summary>
/// Walks a planned stop list the way the bot would, using real <see cref="Pathfinder"/> paths,
/// and measures it. If the can runs dry before a target, it refills at the nearest water and walks
/// back, like the bot's unplanned refill.
/// </summary>
internal sealed class RouteSimulator
{
    private readonly ITileGrid _grid;
    private readonly int _capacity;
    private readonly List<Point> _targeted = new();
    private Point _position;
    private Point? _lastStep;
    private int _water;
    private int _pathTiles;
    private int _refills;
    private int _unplannedRefills;
    private int _turns;

    /// <summary>Every target watered, in order, including pet bowl tiles.</summary>
    public IReadOnlyList<Point> Targeted => _targeted;

    public RouteSimulator(ITileGrid grid, Point start, int water, int capacity)
    {
        _grid = grid;
        _position = start;
        _water = water;
        _capacity = capacity;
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
                _water = _capacity;
                _refills++;
                refilledSince = true;
                continue;
            }

            // A stand split around a refill is one stand visited twice, not two stands
            if (!(refilledSince && lastStand == stop.StandPosition))
                stands++;
            lastStand = stop.StandPosition;
            refilledSince = false;
            foreach (var target in stop.Targets)
            {
                if (_water <= 0)
                    UnplannedRefill(stop.StandPosition);

                _water--;
                _targeted.Add(target);
            }
        }

        if (returnTo is Point home)
            WalkTo(home);

        return new RouteMetrics(stands, _pathTiles, _refills, _unplannedRefills, _turns);
    }

    private void UnplannedRefill(Point resumeAt)
    {
        var refill = WaterSourceFinder.FindNearest(_position, _grid);
        Assert.NotNull(refill);
        WalkTo(refill!.StandPosition);
        _water = _capacity;
        _refills++;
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
