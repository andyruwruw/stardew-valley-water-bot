using Microsoft.Xna.Framework;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// One flood fill from the farmer that splits crops into reachable and unreachable, so the
/// planners never produce a stand the farmer can't walk to. Also keeps the walking distance
/// to every reached tile for later route planning.
/// </summary>
internal sealed class Reachability
{
    /// <summary>Default cap on flood fill steps, so a walled-off crop can't make the bot scan a whole huge map.</summary>
    public const int DefaultMaxDistance = 300;

    private readonly GridSearchResult _search;

    /// <summary>Crops the farmer can water, in the input order.</summary>
    public IReadOnlyList<TileInfo> ReachableCrops { get; }

    /// <summary>Crops with no reachable tile to water them from.</summary>
    public IReadOnlyList<TileInfo> UnreachableCrops { get; }

    /// <summary>Walking distance in steps from the start to every tile the flood fill reached.</summary>
    public IReadOnlyDictionary<Point, int> Distances => _search.Distances;

    private Reachability(GridSearchResult search, List<TileInfo> reachable, List<TileInfo> unreachable)
    {
        _search = search;
        ReachableCrops = reachable;
        UnreachableCrops = unreachable;
    }

    /// <summary>Whether the farmer can walk to (stand on) a tile.</summary>
    public bool CanStandOn(Point position) => _search.Reached(position);

    /// <summary>
    /// Flood fill from <paramref name="start"/> and classify each crop. A crop is reachable if the farmer
    /// can stand on the crop's own tile (walkable crops) or on any walkable tile among its 8 neighbors.
    /// The fill stops early once every tile that could matter has been reached.
    /// </summary>
    /// <param name="start">The farmer's tile.</param>
    /// <param name="grid">Grid to flood.</param>
    /// <param name="crops">Crops to classify.</param>
    /// <param name="extraStands">Other tiles the planners may stand on (pet bowl neighbors), so
    /// <see cref="CanStandOn"/> is accurate for them despite the early stop.</param>
    /// <param name="maxDistance">Cap on flood fill steps.</param>
    public static Reachability Analyze(
        Point start,
        ITileGrid grid,
        IReadOnlyList<TileInfo> crops,
        IEnumerable<Point>? extraStands = null,
        int maxDistance = DefaultMaxDistance)
    {
        var pending = new HashSet<Point>();
        foreach (var crop in crops)
        {
            foreach (var stand in CandidateStands(crop, grid))
                pending.Add(stand);
        }

        foreach (var stand in extraStands ?? Enumerable.Empty<Point>())
        {
            if (grid.IsInBounds(stand.X, stand.Y) && !grid.GetOrQuery(stand.X, stand.Y).IsBlocked)
                pending.Add(stand);
        }

        pending.Remove(start);

        // Used as the goal so the search ends once the last candidate stand is reached.
        bool AllCandidatesReached(TileInfo tile) => pending.Remove(tile.Position) && pending.Count == 0;

        var search = GridSearch.Run(
            start,
            grid,
            canEnter: tile => !tile.IsBlocked,
            isGoal: pending.Count == 0 ? null : AllCandidatesReached,
            maxDistance: maxDistance);

        var reachable = new List<TileInfo>();
        var unreachable = new List<TileInfo>();
        foreach (var crop in crops)
        {
            if (CandidateStands(crop, grid).Any(search.Reached))
                reachable.Add(crop);
            else
                unreachable.Add(crop);
        }

        return new Reachability(search, reachable, unreachable);
    }

    /// <summary>The walkable tiles a crop could be watered from: itself if walkable, plus walkable neighbors.</summary>
    private static IEnumerable<Point> CandidateStands(TileInfo crop, ITileGrid grid)
    {
        if (!crop.IsBlocked)
            yield return crop.Position;

        foreach (var neighbor in grid.GetAllNeighbors(crop.Position))
        {
            if (!neighbor.IsBlocked)
                yield return neighbor.Position;
        }
    }
}
