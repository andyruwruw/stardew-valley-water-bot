namespace WaterBot.Framework.Models;

/// <summary>
/// Game-free snapshot of a dirt tile and its crop, enough to decide whether it needs watering.
/// Built from a <c>HoeDirt</c> by the mod's <c>HoeDirtLookup</c>.
/// </summary>
/// <param name="HasCrop">Whether the dirt has a crop planted.</param>
/// <param name="IsDry">Whether the dirt is unwatered (<c>HoeDirt.state == 0</c>).</param>
/// <param name="IsDead">Whether the crop is dead.</param>
/// <param name="IsFullyGrown">Whether the crop has reached its final phase at least once.</param>
/// <param name="DayOfCurrentPhase">Days into the current growth phase (regrow countdown once fully grown).</param>
/// <param name="CurrentPhase">Index of the current growth phase.</param>
/// <param name="PhaseCount">Number of growth phases.</param>
/// <param name="RegrowsAfterHarvest">Whether the crop regrows after harvest.</param>
internal readonly record struct CropState(
    bool HasCrop,
    bool IsDry,
    bool IsDead,
    bool IsFullyGrown,
    int DayOfCurrentPhase,
    int CurrentPhase,
    int PhaseCount,
    bool RegrowsAfterHarvest);
