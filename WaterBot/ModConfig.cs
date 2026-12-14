using StardewModdingAPI.Utilities;
using WaterBot.Framework;

namespace WaterBot;

/// <summary>
/// Configuration options for the WaterBot mod.
/// </summary>
internal sealed class ModConfig : IBotOptions
{
    public const int MinWateringSpeed = 100;
    public const int MaxWateringSpeed = 1000;

    /// <summary>Whether to use the minimal cover grouping algorithm instead of adjacency grouping.</summary>
    public bool UseSmallGrouping { get; set; } = false;

    /// <summary>Whether to automatically refill the watering can after finishing all crops.</summary>
    public bool RefillOnFinish { get; set; } = false;

    /// <summary>Only refill if remaining water percentage is below this threshold (0 to 100).</summary>
    public int RefillIfLower { get; set; } = 95;

    /// <summary>Whether to recalculate the full route after refilling instead of resuming.</summary>
    public bool RedoPathOnRefill { get; set; } = false;

    /// <summary>Whether to also water unwatered pet bowls along the route.</summary>
    public bool WaterPetBowl { get; set; } = true;

    /// <summary>Whether to walk back to the starting tile once everything is done.</summary>
    public bool ReturnToStart { get; set; } = false;

    /// <summary>Keybind that starts the bot without right-clicking a crop. Unbound by default.</summary>
    public KeybindList StartKey { get; set; } = new();

    /// <summary>The bot stops before a use that would leave stamina below this value.</summary>
    public int MinStaminaReserve { get; set; } = 2;

    /// <summary>Whether to charge an upgraded can and water areas instead of one tile per use.</summary>
    public bool UseChargedWatering { get; set; } = true;

    /// <summary>Highest charge level the bot uses (0 to 5), below the can's own limit.</summary>
    public int MaxChargeLevel { get; set; } = 5;

    /// <summary>Speed of charging and the watering animation as a percentage of vanilla (100 to 1000). Walking is unaffected.</summary>
    public int WateringSpeed { get; set; } = 100;

    /// <summary>Whether the farmer runs between stops instead of walking.</summary>
    public bool RunWhileWatering { get; set; } = true;

    /// <summary>Keybind that shows or hides the planned route on the map. Unbound by default.</summary>
    public KeybindList PreviewKey { get; set; } = new();

    /// <summary>
    /// Reset all properties to their default values in place.
    /// Used by the GMCM reset callback to avoid replacing the object reference,
    /// which would desync from other classes holding a reference to this instance.
    /// </summary>
    public void ResetToDefaults() => Apply(new ModConfig());

    /// <summary>Copy every option from another config into this one.</summary>
    public void Apply(ModConfig other)
    {
        UseSmallGrouping = other.UseSmallGrouping;
        RefillOnFinish = other.RefillOnFinish;
        RefillIfLower = other.RefillIfLower;
        RedoPathOnRefill = other.RedoPathOnRefill;
        WaterPetBowl = other.WaterPetBowl;
        ReturnToStart = other.ReturnToStart;
        StartKey = other.StartKey;
        MinStaminaReserve = other.MinStaminaReserve;
        UseChargedWatering = other.UseChargedWatering;
        MaxChargeLevel = other.MaxChargeLevel;
        WateringSpeed = other.WateringSpeed;
        RunWhileWatering = other.RunWhileWatering;
        PreviewKey = other.PreviewKey;
    }

    /// <summary>Clamp values that may have been hand-edited out of range in config.json.</summary>
    public void Validate()
    {
        RefillIfLower = Math.Clamp(RefillIfLower, 0, 100);
        MinStaminaReserve = Math.Max(0, MinStaminaReserve);
        MaxChargeLevel = Math.Clamp(MaxChargeLevel, 0, ChargeShapes.MaxLevel);
        WateringSpeed = Math.Clamp(WateringSpeed, MinWateringSpeed, MaxWateringSpeed);
        StartKey ??= new KeybindList();
        PreviewKey ??= new KeybindList();
    }
}
