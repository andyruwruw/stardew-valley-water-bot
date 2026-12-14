using Microsoft.Xna.Framework;

namespace WaterBot.Framework.Models;

/// <summary>
/// The planned stops of one crop group, walked in order. The route planner may walk a segment
/// backwards (<see cref="Reversed"/>) when that makes the trip between groups shorter.
/// </summary>
internal sealed class RouteSegment
{
    /// <summary>The stops, in walking order. Never empty.</summary>
    public IReadOnlyList<WateringAction> Stops { get; }

    /// <summary>Where the farmer enters the segment.</summary>
    public Point Entry => Stops[0].StandPosition;

    /// <summary>Where the farmer leaves the segment.</summary>
    public Point Exit => Stops[^1].StandPosition;

    public RouteSegment(IReadOnlyList<WateringAction> stops)
    {
        if (stops.Count == 0)
            throw new ArgumentException("A route segment needs at least one stop.", nameof(stops));
        Stops = stops;
    }

    /// <summary>The same stops walked in the opposite direction.</summary>
    public RouteSegment Reversed() => new(Stops.Reverse().ToArray());
}
