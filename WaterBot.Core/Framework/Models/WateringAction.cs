using Microsoft.Xna.Framework;

namespace WaterBot.Framework.Models;

/// <summary>
/// One planned stop: where to stand and which tiles to water or refill from there.
/// Read-only; the bot controller tracks its own progress through the targets.
/// </summary>
internal sealed class WateringAction
{
    /// <summary>The type of action to perform on target tiles.</summary>
    public enum ActionType
    {
        Water,
        Refill
    }

    /// <summary>Where the player should stand to perform the action.</summary>
    public Point StandPosition { get; }

    /// <summary>The type of action (water crops or refill can).</summary>
    public ActionType Type { get; }

    /// <summary>Target tiles to act on, in order.</summary>
    public IReadOnlyList<Point> Targets { get; }

    public WateringAction(Point standPosition, IEnumerable<Point> targets, ActionType type)
    {
        StandPosition = standPosition;
        Type = type;
        Targets = targets.ToArray();
    }

    /// <summary>A copy of this action limited to a range of its targets, used to split a stand around a refill.</summary>
    public WateringAction Slice(int start, int count) => new(StandPosition, Targets.Skip(start).Take(count), Type);

    public override string ToString() => $"{Type} at ({StandPosition.X},{StandPosition.Y}) x{Targets.Count}";
}
