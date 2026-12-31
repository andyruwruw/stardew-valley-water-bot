using Microsoft.Xna.Framework;
using WaterBot.Framework;
using WaterBot.Framework.Models;
using Xunit;

namespace WaterBot.Tests.Planning;

public class UseCostTests
{
    [Theory]
    [InlineData(0, 1, 2f)]
    [InlineData(1, 2, 4f)]
    [InlineData(4, 5, 10f)]
    [InlineData(5, 6, 12f)]
    public void Costs_MatchTheGame(int level, int water, float stamina)
    {
        var can = new CanProfile(ChargeShapes.MaxLevel);

        Assert.Equal(water, can.WaterCost(level));
        Assert.Equal(stamina, can.StaminaCost(level));
    }

    [Fact]
    public void FarmingLevel_LowersStamina()
    {
        Assert.Equal(9f, new CanProfile(4, FarmingLevel: 10).StaminaCost(4), 3);
    }

    [Fact]
    public void Enchantments_RemoveTheirCost()
    {
        Assert.Equal(0, new CanProfile(4, IsBottomless: true).WaterCost(4));
        Assert.Equal(0f, new CanProfile(4, IsEfficient: true).StaminaCost(4));
    }

    [Fact]
    public void VanillaTiming_MatchesTheGame()
    {
        var timing = UseTiming.Vanilla;

        Assert.Equal(37, timing.ChargeTicksPerLevel);
        Assert.Equal(41, timing.UseTicks(0));
        Assert.Equal(37 * 4 + 41, timing.UseTicks(4));
        Assert.Equal(1f, timing.AnimationScale);
    }

    [Fact]
    public void FasterSpeed_ShortensChargingAndAnimation()
    {
        var timing = new UseTiming(200);

        Assert.Equal(19, timing.ChargeTicksPerLevel);
        Assert.Equal(21, timing.ReleaseTicks);
        Assert.Equal(0.5f, timing.AnimationScale);
        Assert.True(new UseTiming(1000).UseTicks(5) >= 1);
    }

    [Fact]
    public void Tap_FacesItsTargetAndAimsAtIt()
    {
        var tap = Placement.Tap(new Point(2, 2), new Point(3, 1));

        Assert.Equal(Facing.Up, tap.Facing);
        Assert.Equal(new Point(3, 1), tap.Aim);
        Assert.Equal(0, tap.Level);
        Assert.Equal(1, tap.Water);
        Assert.True(tap.Covers(new Point(3, 1)));
    }

    [Fact]
    public void Charged_AimsAtTheTileInFront()
    {
        var use = Placement.Charged(new Point(2, 2), Facing.Left, 2, new[] { new Point(0, 2) });

        Assert.Equal(new Point(1, 2), use.Aim);
        Assert.Equal(3, use.Water);
    }

    [Fact]
    public void Downgrade_PicksTheLowestLevelThatStillReaches()
    {
        var use = Placement.Charged(new Point(0, 0), Facing.Down, 4, new[] { new Point(0, 1), new Point(0, 3), new Point(1, 5) });

        Assert.Equal(1, use.Downgrade(new[] { new Point(0, 1), new Point(0, 3) }).Level);
        Assert.Equal(3, use.Downgrade(new[] { new Point(1, 2) }).Level);
        Assert.Equal(4, use.Downgrade(new[] { new Point(1, 5) }).Level);
        Assert.Equal(0, use.Downgrade(new[] { new Point(0, 1) }).Level);
    }

    [Fact]
    public void WateringAction_WaterAndSlice_CountUses()
    {
        var stand = new Point(0, 0);
        var action = new WateringAction(stand, new[]
        {
            Placement.Charged(stand, Facing.Down, 4, new[] { new Point(0, 1) }),
            Placement.Tap(stand, new Point(1, 0)),
        }, WateringAction.ActionType.Water);

        Assert.Equal(6, action.Water);
        Assert.Equal(new[] { new Point(0, 1), new Point(1, 0) }, action.Targets);
        Assert.Equal(1, action.Slice(1, 1).Water);
    }

    [Fact]
    public void Estimate_FavorsFewerUsesAndShorterWalks()
    {
        var model = new UseCostModel(UseTiming.Vanilla, waterTicks: 5, standTicks: 39);
        var stand = new Point(0, 0);
        var taps = new[] { new WateringAction(stand, Enumerable.Range(1, 6).Select(y => new Point(0, y)), WateringAction.ActionType.Water) };
        var charged = new[] { new WateringAction(stand, new[] { Placement.Charged(stand, Facing.Down, 2, Enumerable.Range(1, 5).Select(y => new Point(0, y))) }, WateringAction.ActionType.Water) };

        Assert.True(model.Estimate(charged) < model.Estimate(taps));
        Assert.Equal(0, model.Estimate(Array.Empty<WateringAction>()));
    }
}
