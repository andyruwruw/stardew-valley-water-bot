using Microsoft.Xna.Framework;

namespace WaterBot.Framework.Models;

/// <summary>A water tile the can is refilled from and the walkable tile to stand on while doing it.</summary>
internal readonly record struct WaterSource(Point Water, Point Stand)
{
    /// <summary>The refill stop for this source.</summary>
    public WateringAction ToAction() => new(Stand, new[] { Water }, WateringAction.ActionType.Refill);
}
