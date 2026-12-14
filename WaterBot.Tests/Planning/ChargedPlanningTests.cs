using System.Diagnostics;
using WaterBot.Framework;
using Xunit;
using Xunit.Abstractions;

namespace WaterBot.Tests.Planning;

/// <summary>
/// End-to-end charged planning over the farm fixtures at every can level, measured in ticks against
/// the tap plan for the same fixture: charging must never make a run slower.
/// </summary>
public class ChargedPlanningTests
{
    private const int CanCapacity = 40;

    private readonly ITestOutputHelper _output;

    public ChargedPlanningTests(ITestOutputHelper output) => _output = output;

    public static IEnumerable<object[]> Cases =>
        from fixture in FarmFixtures.Charged
        from small in new[] { false, true }
        from level in Enumerable.Range(1, ChargeShapes.MaxLevel)
        select new object[] { fixture.Name, small, level };

    [Theory]
    [MemberData(nameof(Cases))]
    public void ChargedPlan_TargetsEveryReachableCropOnce_AndIsNeverSlowerThanTaps(string fixtureName, bool small, int level)
    {
        var fixture = FarmFixtures.Charged.Single(f => f.Name == fixtureName);

        var (tapPlan, tap) = Run(fixture, small, maxLevel: 0);
        var timer = Stopwatch.StartNew();
        var (plan, charged) = Run(fixture, small, level);
        _output.WriteLine($"{fixtureName} small={small} level={level}: {charged} ({timer.ElapsedMilliseconds} ms), taps {tap}");

        var expected = plan.Reachability.ReachableCrops.Select(c => c.Position)
            .Concat(fixture.Bowls.SelectMany(b => b))
            .OrderBy(p => p.Y).ThenBy(p => p.X);
        Assert.Equal(expected, charged.Targeted.OrderBy(p => p.Y).ThenBy(p => p.X));
        Assert.Equal(0, charged.Metrics.UnplannedRefills);
        Assert.True(charged.Metrics.Ticks <= tap.Metrics.Ticks, $"Charged {charged.Metrics.Ticks} ticks > taps {tap.Metrics.Ticks}");
    }

    [Fact]
    public void LargeFarm_IridiumCan_AtLeastTwiceAsFastAsTaps()
    {
        var (_, tap) = Run(FarmFixtures.LargeFarm, small: false, maxLevel: 0);
        var (_, iridium) = Run(FarmFixtures.LargeFarm, small: false, maxLevel: 4);
        _output.WriteLine($"taps {tap}, iridium {iridium}");

        Assert.True(iridium.Metrics.Ticks * 2 <= tap.Metrics.Ticks);
        Assert.True(iridium.Metrics.Refills * 2 <= tap.Metrics.Refills);
    }

    [Fact]
    public void FasterWateringSpeed_FasterRunWithNoMoreUses()
    {
        var fast = new UseTiming(400);
        var (_, vanilla) = Run(FarmFixtures.SprinklerGaps, small: false, maxLevel: 4);
        var (_, quick) = Run(FarmFixtures.SprinklerGaps, small: false, maxLevel: 4, fast);
        _output.WriteLine($"vanilla {vanilla}, fast {quick}");

        Assert.True(quick.Metrics.Ticks < vanilla.Metrics.Ticks);
        Assert.True(quick.Metrics.Uses <= vanilla.Metrics.Uses);
    }

    [Fact]
    public void Walking_ChargedPlanNeverSlowerThanTaps_AndUsesNoMoreThanRunning()
    {
        var walking = new UseTiming(100, running: false);
        var (_, taps) = Run(FarmFixtures.SprinklerGaps, small: false, maxLevel: 0, walking);
        var (_, walked) = Run(FarmFixtures.SprinklerGaps, small: false, maxLevel: 4, walking);
        var (_, ran) = Run(FarmFixtures.SprinklerGaps, small: false, maxLevel: 4);
        _output.WriteLine($"taps {taps}, walking {walked}, running {ran}");

        Assert.Equal(UseTiming.WalkingTicksPerTile, walking.WalkTicksPerTile);
        Assert.True(walked.Metrics.Ticks <= taps.Metrics.Ticks);
        Assert.True(walked.Metrics.Uses <= ran.Metrics.Uses);
    }

    private static (RoutePlan Plan, Simulated Result) Run(FarmFixture fixture, bool small, int maxLevel, UseTiming? timing = null)
    {
        var grid = fixture.CreateGrid();
        var plan = WateringPlanner.Plan(new PlanRequest(fixture.Start, grid, grid.CropTiles, fixture.Bowls, small, CanCapacity, CanCapacity, ReturnTo: null, maxLevel, timing));
        var simulator = new RouteSimulator(grid, fixture.Start, CanCapacity, CanCapacity, timing);
        var metrics = simulator.Run(plan.Stops);
        return (plan, new Simulated(metrics, simulator.Targeted));
    }

    private sealed record Simulated(RouteMetrics Metrics, IReadOnlyList<Microsoft.Xna.Framework.Point> Targeted)
    {
        public override string ToString() => Metrics.ToString();
    }
}
