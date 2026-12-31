using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Pathfinding;

namespace WaterBot.Framework;

/// <summary>
/// A <see cref="PathFindController"/> that walks through intermediate waypoints without stopping.
/// The base controller spends one frame on each reached waypoint clearing the movement flags and not
/// moving, so the farmer drops to the standing pose and the walk cycle restarts on every tile.
/// Here a reached waypoint is popped and the farmer keeps moving toward the next one in the same
/// frame; only the final waypoint goes through the base stop and end behavior.
/// With no movement keys held, the game also clears <see cref="Farmer.running"/> every frame, which
/// leaves the walk animation playing at whatever speed was last set, so the gait is set each frame too.
/// </summary>
internal sealed class FarmerPathController : PathFindController
{
    private readonly Farmer _farmer;
    private readonly bool _run;

    public FarmerPathController(Stack<Point> path, GameLocation location, Farmer farmer, Point endPoint, bool run)
        : base(path, location, farmer, endPoint)
    {
        _farmer = farmer;
        _run = run;
    }

    protected override void moveCharacter(GameTime time)
    {
        _farmer.setRunning(_run, force: true);

        while (pathToEndPoint.Count > 1 && HasReached(pathToEndPoint.Peek()))
        {
            pathToEndPoint.Pop();
            timerSinceLastCheckPoint = 0;
        }

        base.moveCharacter(time);
    }

    /// <summary>The base controller's own arrival test, so both agree on when a waypoint is reached.</summary>
    private bool HasReached(Point waypoint)
    {
        var tile = new Rectangle(waypoint.X * Game1.tileSize, waypoint.Y * Game1.tileSize, Game1.tileSize, Game1.tileSize);
        tile.Inflate(-2, 0);
        var box = _farmer.GetBoundingBox();
        return (tile.Contains(box) || (box.Width > tile.Width && tile.Contains(box.Center))) && tile.Bottom - box.Bottom >= 2;
    }
}
