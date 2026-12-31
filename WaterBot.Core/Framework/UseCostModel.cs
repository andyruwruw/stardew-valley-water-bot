using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// What watering costs in ticks, so covers can be compared: each use's charge and animation time,
/// water converted to refill walking, and walking between stands.
/// </summary>
internal sealed class UseCostModel
{
    /// <summary>How long uses take.</summary>
    public UseTiming Timing { get; }

    /// <summary>Ticks one unit of water is worth (refill walking spread over a can); 0 for a bottomless can.</summary>
    public double WaterTicks { get; }

    /// <summary>Ticks charged for walking to a stand the first time it is used.</summary>
    public double StandTicks { get; }

    public UseCostModel(UseTiming timing, double waterTicks, double standTicks)
    {
        Timing = timing;
        WaterTicks = waterTicks;
        StandTicks = standTicks;
    }

    /// <summary>Ticks for one use at a level, counting its water.</summary>
    public double UseCost(int level) => Timing.UseTicks(level) + WaterTicks * (level + 1);

    /// <summary>Estimated ticks for a set of stops: their uses plus a sweep between their stands.</summary>
    public double Estimate(IReadOnlyList<WateringAction> stops)
    {
        if (stops.Count == 0)
            return 0;

        double walk = StandTicks + StandOrderer.Length(StandOrderer.Order(stops)) * Timing.WalkTicksPerTile;
        return walk + stops.Sum(stop => stop.Uses.Sum(use => UseCost(use.Level)));
    }
}
