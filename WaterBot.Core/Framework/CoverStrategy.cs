using Microsoft.Xna.Framework;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// Chooses where to stand and which watering can uses to make so every crop gets water. Stand order
/// is decided separately by <see cref="StandOrderer"/> and <see cref="RoutePlanner"/>.
/// </summary>
internal abstract class CoverStrategy
{
    /// <summary>One stop per chosen stand, with its uses. Crops with no valid stand are left out.</summary>
    /// <param name="crops">Crop positions to cover.</param>
    /// <param name="grid">Grid used to reject blocked stands.</param>
    /// <param name="canStand">Optional extra stand filter, typically reachability from the farmer.</param>
    public abstract List<WateringAction> Cover(IEnumerable<Point> crops, ITileGrid grid, Func<Point, bool>? canStand = null);

    /// <summary>Whether the farmer can stand on a tile to water from it.</summary>
    public static bool IsValidStand(Point stand, ITileGrid grid, Func<Point, bool>? canStand) =>
        grid.IsInBounds(stand.X, stand.Y)
        && !grid.GetOrQuery(stand.X, stand.Y).IsBlocked
        && (canStand == null || canStand(stand));
}

/// <summary>
/// Runs several covers and keeps the one <see cref="UseCostModel.Estimate"/> says is cheapest, so a
/// layout where charging doesn't pay (a checkerboard at level 1, say) falls back to taps.
/// </summary>
internal sealed class CheapestCover : CoverStrategy
{
    private readonly UseCostModel _costs;
    private readonly IReadOnlyList<CoverStrategy> _options;

    public CheapestCover(UseCostModel costs, params CoverStrategy[] options)
    {
        _costs = costs;
        _options = options;
    }

    public override List<WateringAction> Cover(IEnumerable<Point> crops, ITileGrid grid, Func<Point, bool>? canStand = null)
    {
        var cropList = crops.ToList();
        return _options
            .Select(option => option.Cover(cropList, grid, canStand))
            .OrderBy(stops => _costs.Estimate(stops))
            .First();
    }
}

/// <summary>Single-tile taps only: <see cref="CoverPlanner"/>'s fewest-stands cover over a 3x3 reach.</summary>
internal sealed class TapCover : CoverStrategy
{
    public static readonly TapCover Instance = new();

    public override List<WateringAction> Cover(IEnumerable<Point> crops, ITileGrid grid, Func<Point, bool>? canStand = null) =>
        CoverPlanner.Cover(crops, grid, canStand);
}
