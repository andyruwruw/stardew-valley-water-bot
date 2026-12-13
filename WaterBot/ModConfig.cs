using StardewModdingAPI.Utilities;
using WaterBot.Framework;

namespace WaterBot;

/// <summary>
/// Configuration options for the WaterBot mod.
/// </summary>
internal sealed class ModConfig : IBotOptions
{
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

    /// <summary>The bot stops when stamina falls to this value or below.</summary>
    public int MinStaminaReserve { get; set; } = 2;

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
    }

    /// <summary>Clamp values that may have been hand-edited out of range in config.json.</summary>
    public void Validate()
    {
        RefillIfLower = Math.Clamp(RefillIfLower, 0, 100);
        MinStaminaReserve = Math.Max(0, MinStaminaReserve);
        StartKey ??= new KeybindList();
    }
}
