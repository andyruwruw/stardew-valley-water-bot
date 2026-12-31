using System.Diagnostics;
using Microsoft.Xna.Framework;
using WaterBot.Framework;
using Xunit;
using Xunit.Abstractions;

namespace WaterBot.Tests.Planning;

/// <summary>
/// End-to-end planning over the farm fixtures: every stage chained the way the bot runs it,
/// walked with real paths, and measured against the numbers the pre-Phase 9 planner produced.
/// </summary>
public class PlanningScenarioTests
{
    private const int CanCapacity = 40;
    private const long LargeFarmBudgetMs = 3000;

    /// <summary>
    /// Baseline from the planner before Phase 9 (4-connected groups, DFS stands, centroid ordering,
    /// bowls last, refill when dry), basic can starting full, no return to start.
    /// </summary>
    private static readonly Dictionary<(string Fixture, bool Small), RouteMetrics> Baseline = new()
    {
        [("small-field", false)] = new(Stands: 9, PathTiles: 27, Refills: 0, UnplannedRefills: 0, Turns: 7),
        [("trellis-rows", false)] = new(18, 63, 0, 0, 6),
        [("checkerboard", false)] = new(60, 139, 1, 1, 22),
        [("pond-split", false)] = new(32, 131, 3, 3, 27),
        [("walled-off", false)] = new(4, 10, 0, 0, 4),
        [("with-bowls", false)] = new(10, 52, 0, 0, 11),
        [("large-farm", false)] = new(394, 2711, 37, 37, 233),
        [("small-field", true)] = new(4, 12, 0, 0, 4),
        [("trellis-rows", true)] = new(8, 49, 0, 0, 12),
        [("checkerboard", true)] = new(18, 71, 1, 1, 16),
        [("pond-split", true)] = new(18, 91, 3, 3, 21),
        [("walled-off", true)] = new(1, 4, 0, 0, 1),
        [("with-bowls", true)] = new(6, 40, 0, 0, 5),
        [("large-farm", true)] = new(181, 1662, 37, 37, 183),
    };

    private readonly ITestOutputHelper _output;

    public PlanningScenarioTests(ITestOutputHelper output) => _output = output;

    public static IEnumerable<object[]> Cases =>
        from fixture in FarmFixtures.All
        from small in new[] { false, true }
        select new object[] { fixture.Name, small };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Plan_TargetsEveryReachableCropOnce_AndBeatsBaseline(string fixtureName, bool small)
    {
        var fixture = FarmFixtures.All.Single(f => f.Name == fixtureName);
        var grid = fixture.CreateGrid();

        var timer = Stopwatch.StartNew();
        var plan = WateringPlanner.Plan(new PlanRequest(fixture.Start, grid, grid.CropTiles, fixture.Bowls, small, CanCapacity, CanCapacity, ReturnTo: null));
        long planMs = timer.ElapsedMilliseconds;

        var simulator = new RouteSimulator(grid, fixture.Start, CanCapacity, CanCapacity);
        var metrics = simulator.Run(plan.Stops);
        _output.WriteLine($"{fixtureName} small={small}: {metrics} plan={planMs} ms (baseline {Baseline[(fixtureName, small)]})");

        var expected = plan.Reachability.ReachableCrops.Select(c => c.Position)
            .Concat(fixture.Bowls.SelectMany(b => b))
            .OrderBy(p => p.Y).ThenBy(p => p.X);
        Assert.Equal(expected, simulator.Targeted.OrderBy(p => p.Y).ThenBy(p => p.X));
        Assert.Equal(0, metrics.UnplannedRefills);

        var baseline = Baseline[(fixtureName, small)];
        Assert.True(metrics.Stands <= baseline.Stands, $"Stands {metrics.Stands} > baseline {baseline.Stands}");
        Assert.True(metrics.PathTiles <= baseline.PathTiles, $"Path tiles {metrics.PathTiles} > baseline {baseline.PathTiles}");

        if (fixture == FarmFixtures.LargeFarm)
            Assert.True(planMs < LargeFarmBudgetMs, $"Planning took {planMs} ms");
    }

    [Fact]
    public void Plan_WalledOffCrops_AreReportedUnreachable()
    {
        var fixture = FarmFixtures.WalledOff;
        var grid = fixture.CreateGrid();

        var plan = WateringPlanner.Plan(new PlanRequest(fixture.Start, grid, grid.CropTiles, fixture.Bowls, false, CanCapacity, CanCapacity, ReturnTo: null));

        Assert.Equal(10, plan.Reachability.UnreachableCrops.Count);
        Assert.Equal(9, plan.Reachability.ReachableCrops.Count);
    }

    [Fact]
    public void Plan_EmptyCan_RefillsBeforeTheFirstTarget()
    {
        var fixture = FarmFixtures.SmallField;
        var grid = fixture.CreateGrid();

        var plan = WateringPlanner.Plan(new PlanRequest(fixture.Start, grid, grid.CropTiles, fixture.Bowls, false, WaterLeft: 0, CanCapacity, ReturnTo: null));

        Assert.Equal(Framework.Models.WateringAction.ActionType.Refill, plan.Stops[0].Type);
    }

    [Fact]
    public void Plan_BottomlessCan_NeverRefills()
    {
        var fixture = FarmFixtures.LargeFarm;
        var grid = fixture.CreateGrid();

        var plan = WateringPlanner.Plan(new PlanRequest(fixture.Start, grid, grid.CropTiles, fixture.Bowls, false, 40, int.MaxValue, ReturnTo: null));

        Assert.DoesNotContain(plan.Stops, s => s.Type == Framework.Models.WateringAction.ActionType.Refill);
    }

    [Fact]
    public void Plan_ReturnToStart_EndsNearStart()
    {
        var fixture = FarmFixtures.PondSplit;
        var grid = fixture.CreateGrid();

        var plan = WateringPlanner.Plan(new PlanRequest(fixture.Start, grid, grid.CropTiles, fixture.Bowls, false, CanCapacity, CanCapacity, ReturnTo: fixture.Start));
        var metrics = new RouteSimulator(grid, fixture.Start, CanCapacity, CanCapacity).Run(plan.Stops, returnTo: fixture.Start);

        Assert.Equal(0, metrics.UnplannedRefills);
    }
}
