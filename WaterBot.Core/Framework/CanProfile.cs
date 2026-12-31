namespace WaterBot.Framework;

/// <summary>
/// What the held watering can can do and what each use costs, from the game's
/// <c>WateringCan.DoFunction</c>: water and stamina are paid once per use, however many tiles are dry.
/// </summary>
/// <param name="MaxLevel">Highest charge level: the upgrade level, plus one with Reaching.</param>
/// <param name="IsBottomless">Whether uses cost no water.</param>
/// <param name="IsEfficient">Whether uses cost no stamina.</param>
/// <param name="FarmingLevel">The farmer's Farming level, which lowers the stamina cost.</param>
internal sealed record CanProfile(int MaxLevel, bool IsBottomless = false, bool IsEfficient = false, int FarmingLevel = 0)
{
    /// <summary>A basic can with no enchantments.</summary>
    public static readonly CanProfile Basic = new(0);

    /// <summary>Water a use at this charge level takes from the can.</summary>
    public int WaterCost(int level) => IsBottomless ? 0 : level + 1;

    /// <summary>Stamina a use at this charge level costs.</summary>
    public float StaminaCost(int level) => IsEfficient ? 0 : Math.Max(0, 2 * (level + 1) - FarmingLevel * 0.1f);
}
