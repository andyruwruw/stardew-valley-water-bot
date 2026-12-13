using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Pathfinding;

namespace WaterBot.Framework;

/// <summary>
/// Moves the farmer along a pre-computed path using <see cref="PathFindController"/>,
/// the game's built-in character movement system. PathFindController manages movement
/// directions and calls MovePosition each frame, avoiding timing issues with the
/// game's input processing pipeline.
/// </summary>
internal sealed class FarmerMover
{
    /// <summary>Max ticks without position change before declaring stuck.</summary>
    private const int StuckThresholdTicks = 120; // ~2 seconds at 60fps

    private Action<Character, GameLocation>? _onArrival;
    private Action? _onPathFailed;
    private Point _lastPosition;
    private int _stuckTicks;
    private bool _active;
    private Farmer? _farmer;

    /// <summary>Whether the mover is currently guiding the farmer along a path.</summary>
    public bool IsMoving => _active;

    /// <summary>
    /// Compute a path from the farmer's current position to the target tile and start following it.
    /// Calls <paramref name="onArrival"/> when the farmer reaches the target (or immediately if already there).
    /// Calls <paramref name="onPathFailed"/> if no path exists to the target.
    /// </summary>
    public void StartPath(Farmer farmer, Point target, GameLocation location,
        Action<Character, GameLocation>? onArrival,
        Action? onPathFailed = null)
    {
        _onArrival = onArrival;
        _onPathFailed = onPathFailed;
        _stuckTicks = 0;
        _farmer = farmer;

        var start = farmer.TilePoint;

        if (start == target)
        {
            _active = false;
            Arrive();
            return;
        }

        var grid = new LocationTileGrid(location, farmer);
        var bfsPath = Pathfinder.FindPath(start, target, grid);

        if (bfsPath == null)
        {
            Logger.Warn($"FarmerMover: no path from ({start.X},{start.Y}) to ({target.X},{target.Y}).");
            _active = false;
            var failCallback = _onPathFailed;
            _onPathFailed = null;
            _onArrival = null;
            failCallback?.Invoke();
            return;
        }

        // Convert Queue<Point> (BFS order) to Stack<Point> for PathFindController.
        // PathFindController.Peek() reads from top, so first waypoint must be on top.
        // new Stack(enumerable) pushes each element, so the last becomes the top.
        // Reversing first ensures the first BFS waypoint ends up on top.
        var stack = new Stack<Point>(bfsPath.Reverse());

        _lastPosition = start;
        _active = true;

        farmer.controller = new PathFindController(
            stack, location, farmer, target)
        {
            endBehaviorFunction = (c, loc) => Arrive()
        };
    }

    /// <summary>
    /// Called each tick from the bot's UpdateTicked handler.
    /// Monitors for stuck conditions — actual movement is handled by PathFindController.
    /// </summary>
    public void Update()
    {
        if (!_active || _farmer == null)
            return;

        // If the controller was cleared externally (e.g. cutscene), treat as path failed
        if (_farmer.controller == null)
        {
            Logger.Warn("FarmerMover: controller cleared externally.");
            var failCallback = _onPathFailed;
            _active = false;
            _onPathFailed = null;
            _onArrival = null;
            failCallback?.Invoke();
            return;
        }

        var current = _farmer.TilePoint;

        // Stuck detection: if position hasn't changed for too long, give up
        if (current == _lastPosition)
        {
            _stuckTicks++;
            if (_stuckTicks >= StuckThresholdTicks)
            {
                Logger.Warn($"FarmerMover: stuck at ({current.X},{current.Y}) for {_stuckTicks} ticks, stopping.");
                var failCallback = _onPathFailed;
                Stop();
                failCallback?.Invoke();
                return;
            }
        }
        else
        {
            _stuckTicks = 0;
            _lastPosition = current;
        }
    }

    /// <summary>Stop movement immediately and clear the controller.</summary>
    /// <param name="halt">Whether to also halt the farmer. Pass false when the game owns movement (events, menus).</param>
    public void Stop(bool halt = true)
    {
        _active = false;
        _onArrival = null;
        _onPathFailed = null;
        _stuckTicks = 0;
        if (_farmer == null)
            return;
        _farmer.controller = null;
        if (halt)
            _farmer.Halt();
    }

    private void Arrive()
    {
        _active = false;
        var callback = _onArrival;
        _onArrival = null;
        _onPathFailed = null;
        _stuckTicks = 0;

        // Controller is cleared by the game after update() returns true,
        // but clear it here too in case Arrive was called from StartPath (same-tile).
        _farmer!.controller = null;
        _farmer.Halt();
        callback?.Invoke(_farmer, _farmer.currentLocation);
    }
}
