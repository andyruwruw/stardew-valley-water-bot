using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Pathfinding;

namespace WaterBot.Framework;

/// <summary>
/// Moves the farmer along a pre-computed path using <see cref="FarmerPathController"/>, built on
/// the game's own character movement system. The controller manages movement
/// directions and calls MovePosition each frame, avoiding timing issues with the
/// game's input processing pipeline. Progress is polled through <see cref="Update"/>.
/// </summary>
internal sealed class FarmerMover
{
    /// <summary>Max ticks without position change before declaring stuck.</summary>
    private const int StuckThresholdTicks = 120; // ~2 seconds at 60fps

    private Point _lastPosition;
    private int _stuckTicks;
    private MoveStatus _status = MoveStatus.Idle;
    private Farmer? _farmer;

    /// <summary>Whether the mover is currently guiding the farmer along a path.</summary>
    public bool IsMoving => _status == MoveStatus.Moving;

    /// <summary>
    /// Compute a path from the farmer's current position to the target tile and start following it.
    /// Returns <see cref="MoveStatus.Arrived"/> if already there and <see cref="MoveStatus.Failed"/> if no path exists.
    /// <paramref name="run"/> picks running or walking for the whole path.
    /// </summary>
    public MoveStatus StartPath(Farmer farmer, Point target, GameLocation location, bool run)
    {
        _farmer = farmer;
        _stuckTicks = 0;

        var start = farmer.TilePoint;
        if (start == target)
        {
            Arrive();
            return _status;
        }

        var bfsPath = Pathfinder.FindPath(start, target, new LocationTileGrid(location, farmer));
        if (bfsPath == null)
        {
            Logger.Warn($"FarmerMover: no path from ({start.X},{start.Y}) to ({target.X},{target.Y}).");
            _status = MoveStatus.Failed;
            return _status;
        }

        // PathFindController.Peek() reads from the top of the stack, so the first waypoint must be
        // pushed last: reverse the BFS order before building the stack.
        var stack = new Stack<Point>(bfsPath.Reverse());

        _lastPosition = start;
        _status = MoveStatus.Moving;

        farmer.controller = new FarmerPathController(stack, location, farmer, target, run)
        {
            endBehaviorFunction = (c, loc) => Arrive()
        };

        return _status;
    }

    /// <summary>
    /// Called each tick while walking. Movement itself is done by PathFindController; this watches
    /// for the controller being cleared by the game and for the farmer getting stuck.
    /// </summary>
    public MoveStatus Update()
    {
        if (_status != MoveStatus.Moving || _farmer == null)
            return _status;

        if (_farmer.controller == null)
        {
            Logger.Warn("FarmerMover: controller cleared externally.");
            _status = MoveStatus.Failed;
            return _status;
        }

        var current = _farmer.TilePoint;
        if (current != _lastPosition)
        {
            _stuckTicks = 0;
            _lastPosition = current;
            return _status;
        }

        if (++_stuckTicks >= StuckThresholdTicks)
        {
            Logger.Warn($"FarmerMover: stuck at ({current.X},{current.Y}) for {_stuckTicks} ticks, stopping.");
            Stop();
            _status = MoveStatus.Failed;
        }

        return _status;
    }

    /// <summary>Stop movement immediately and clear the controller.</summary>
    /// <param name="halt">Whether to also halt the farmer. Pass false when the game owns movement (events, menus).</param>
    public void Stop(bool halt = true)
    {
        _status = MoveStatus.Idle;
        _stuckTicks = 0;
        if (_farmer == null)
            return;
        _farmer.controller = null;
        if (halt)
            _farmer.Halt();
    }

    private void Arrive()
    {
        _status = MoveStatus.Arrived;
        _stuckTicks = 0;

        // The game clears the controller after update() returns true, but clear it here too
        // for the same-tile case where no controller ran.
        _farmer!.controller = null;
        _farmer.Halt();
    }
}
