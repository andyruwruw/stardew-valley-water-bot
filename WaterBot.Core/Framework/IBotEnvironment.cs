using Microsoft.Xna.Framework;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>Progress of a walk started with <see cref="IBotEnvironment.StartPath"/>.</summary>
internal enum MoveStatus
{
    /// <summary>No walk has been started, or it was stopped.</summary>
    Idle,
    /// <summary>The farmer is still walking.</summary>
    Moving,
    /// <summary>The farmer reached the target.</summary>
    Arrived,
    /// <summary>No path exists, the farmer got stuck, or the game took over movement.</summary>
    Failed
}

/// <summary>How a HUD message is styled.</summary>
internal enum MessageKind
{
    Info,
    Error,
    Success
}

/// <summary>What the bot sees of the farmer's location when it plans.</summary>
/// <param name="Grid">The location's tiles.</param>
/// <param name="Crops">Crops (ground and garden pots) that need water.</param>
/// <param name="Bowls">Unwatered pet bowls, each as the tiles that fill it.</param>
internal sealed record WorldSnapshot(ITileGrid Grid, IReadOnlyList<TileInfo> Crops, IReadOnlyList<IReadOnlyCollection<Point>> Bowls);

/// <summary>
/// Everything <see cref="BotController"/> needs from the game, so the state machine runs without
/// Stardew Valley loaded. The mod's WateringBot implements it for one farmer; tests use a fake.
/// </summary>
internal interface IBotEnvironment
{
    /// <summary>Whether a save is loaded and the world is ready.</summary>
    bool IsWorldReady { get; }

    /// <summary>Whether the farmer is holding a watering can.</summary>
    bool IsHoldingWateringCan { get; }

    /// <summary>Whether a cutscene or festival event is playing.</summary>
    bool IsEventRunning { get; }

    /// <summary>Whether a menu is open.</summary>
    bool IsMenuOpen { get; }

    /// <summary>Game time of day, e.g. 2550 for 1:50 AM.</summary>
    int TimeOfDay { get; }

    /// <summary>Whether it is raining at the farmer's location, which waters outdoor crops.</summary>
    bool IsRainingHere { get; }

    /// <summary>Game ticks since launch.</summary>
    int Ticks { get; }

    /// <summary>The farmer's tile.</summary>
    Point PlayerTile { get; }

    /// <summary>The farmer's stamina.</summary>
    float Stamina { get; }

    /// <summary>Water in the can now.</summary>
    int WaterLeft { get; }

    /// <summary>A full can, or <see cref="int.MaxValue"/> for a can that never runs out.</summary>
    int WaterCapacity { get; }

    /// <summary>What the held can can do: charge levels, enchantments, and the farmer's Farming level.</summary>
    CanProfile Can { get; }

    /// <summary>Scan the farmer's location for crops (and pet bowls if asked) and build its grid.</summary>
    WorldSnapshot Scan(bool includeBowls);

    /// <summary>Whether a planned target (crop, garden pot, or bowl) still needs water right now.</summary>
    bool TargetNeedsWater(Point tile);

    /// <summary>Start walking the farmer to a tile. Returns <see cref="MoveStatus.Arrived"/> if already there.</summary>
    MoveStatus StartPath(Point target);

    /// <summary>Advance the current walk one tick and report its progress.</summary>
    MoveStatus UpdateMovement();

    /// <summary>Face the use's direction and start holding the can, before the first <see cref="ChargeTo"/>.</summary>
    void BeginCharge(Placement use);

    /// <summary>Raise the held charge to a level, with the game's charge sound and glow.</summary>
    void ChargeTo(int level);

    /// <summary>Use the can as planned, playing the release animation; aimed at water, it refills the can.</summary>
    void Use(Placement use);

    /// <summary>Whether the last animation has finished.</summary>
    bool IsAnimationComplete { get; }

    /// <summary>Stop walking and release the farmer.</summary>
    /// <param name="restoreMovement">False when the game owns movement (events, menus).</param>
    void Halt(bool restoreMovement);

    /// <summary>Show a translated HUD message.</summary>
    void ShowMessage(string key, MessageKind kind, object? tokens = null);
}

/// <summary>The config options the state machine reads. Implemented by the mod's ModConfig.</summary>
internal interface IBotOptions
{
    bool UseSmallGrouping { get; }
    bool RefillOnFinish { get; }
    int RefillIfLower { get; }
    bool RedoPathOnRefill { get; }
    bool WaterPetBowl { get; }
    bool ReturnToStart { get; }
    int MinStaminaReserve { get; }
    bool UseChargedWatering { get; }
    int MaxChargeLevel { get; }
    int WateringSpeed { get; }
    bool RunWhileWatering { get; }
}
