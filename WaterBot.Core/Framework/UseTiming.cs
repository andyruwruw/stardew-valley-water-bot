namespace WaterBot.Framework;

/// <summary>
/// How long the bot's work takes, in ticks at 60 per second. The watering speed setting scales
/// charging and the watering animation, never walking; walking depends only on running or not.
/// </summary>
internal sealed class UseTiming
{
    /// <summary>Vanilla ticks per charge level: 600 ms plus the tick the game spends re-arming.</summary>
    public const int VanillaChargeTicks = 37;

    /// <summary>Vanilla ticks from releasing the can until the farmer can move again (~675 ms).</summary>
    public const int VanillaReleaseTicks = 41;

    /// <summary>Ticks to cross one tile running: speed 5 moves 5.28 pixels per tick, 64 pixels per tile.</summary>
    public const int RunningTicksPerTile = 13;

    /// <summary>Ticks to cross one tile walking: speed 2 moves 2.11 pixels per tick.</summary>
    public const int WalkingTicksPerTile = 31;

    /// <summary>Vanilla speed, running.</summary>
    public static readonly UseTiming Vanilla = new(100);

    /// <summary>Speed as a percentage of vanilla: 100 is 1:1, 200 is twice as fast.</summary>
    public int SpeedPercent { get; }

    /// <summary>Ticks to charge one level.</summary>
    public int ChargeTicksPerLevel { get; }

    /// <summary>Ticks from release until the farmer can move again.</summary>
    public int ReleaseTicks { get; }

    /// <summary>Ticks to cross one tile.</summary>
    public int WalkTicksPerTile { get; }

    public UseTiming(int speedPercent, bool running = true)
    {
        SpeedPercent = Math.Max(1, speedPercent);
        ChargeTicksPerLevel = Scale(VanillaChargeTicks);
        ReleaseTicks = Scale(VanillaReleaseTicks);
        WalkTicksPerTile = running ? RunningTicksPerTile : WalkingTicksPerTile;
    }

    /// <summary>Multiplier for animation frame lengths: 0.5 at 200 percent.</summary>
    public float AnimationScale => 100f / SpeedPercent;

    /// <summary>Ticks spent charging to a level.</summary>
    public int ChargeTicks(int level) => level * ChargeTicksPerLevel;

    /// <summary>Ticks for a whole use at a level: charging plus the release animation.</summary>
    public int UseTicks(int level) => ChargeTicks(level) + ReleaseTicks;

    private int Scale(int vanillaTicks) => Math.Max(1, (int)Math.Round(vanillaTicks * 100.0 / SpeedPercent, MidpointRounding.AwayFromZero));
}
