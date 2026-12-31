using Microsoft.Xna.Framework;

namespace WaterBot.Framework.Models;

/// <summary>
/// One planned stop: where to stand and the watering can uses to make from there, in order.
/// Read-only; the bot controller tracks its own progress through the uses.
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

    /// <summary>The watering can uses at this stand, in order.</summary>
    public IReadOnlyList<Placement> Uses { get; }

    /// <summary>Every planned target, in use order.</summary>
    public IReadOnlyList<Point> Targets { get; }

    /// <summary>A stop of single-tile taps, one per target.</summary>
    public WateringAction(Point standPosition, IEnumerable<Point> targets, ActionType type)
        : this(standPosition, targets.Select(target => Placement.Tap(standPosition, target)), type)
    {
    }

    public WateringAction(Point standPosition, IEnumerable<Placement> uses, ActionType type)
    {
        StandPosition = standPosition;
        Type = type;
        Uses = uses.ToArray();
        Targets = Uses.SelectMany(use => use.Tiles).ToArray();
    }

    /// <summary>Water the uses take from a can that isn't bottomless.</summary>
    public int Water => Uses.Sum(use => use.Water);

    /// <summary>A copy of this action limited to a range of its uses, used to split a stand around a refill.</summary>
    public WateringAction Slice(int start, int count) => new(StandPosition, Uses.Skip(start).Take(count), Type);

    public override string ToString() => $"{Type} at ({StandPosition.X},{StandPosition.Y}) x{Targets.Count}";
}
