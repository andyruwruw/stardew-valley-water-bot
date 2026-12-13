using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// The single rule for whether the bot should water a tile. Used both to trigger the bot
/// and to scan for targets, so the two can't drift apart.
/// </summary>
internal static class CropWateringRule
{
    /// <summary>
    /// A tile needs watering when it is dry and has a living crop that is still growing,
    /// is fully grown with days remaining, or regrows after harvest.
    /// </summary>
    public static bool NeedsWatering(CropState state)
    {
        if (!state.HasCrop || !state.IsDry || state.IsDead)
            return false;

        return (state.IsFullyGrown && state.DayOfCurrentPhase > 0)
            || state.CurrentPhase < state.PhaseCount - 1
            || state.RegrowsAfterHarvest;
    }
}
