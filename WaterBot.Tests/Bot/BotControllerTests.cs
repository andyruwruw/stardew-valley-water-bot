using Microsoft.Xna.Framework;
using WaterBot.Framework;
using WaterBot.Framework.Models;
using WaterBot.Tests.Planning;
using Xunit;

namespace WaterBot.Tests.Bot;

public class BotControllerTests
{
    private static (FakeBotEnvironment Env, BotController Bot, FakeOptions Options) Create(FarmFixture farm, int water = 40, int capacity = 40)
    {
        var env = new FakeBotEnvironment(farm, water, capacity);
        var options = new FakeOptions();
        return (env, new BotController(env, options), options);
    }

    [Fact]
    public void WatersEveryCropAndBowl_ThenFinishes()
    {
        var (env, bot, _) = Create(FarmFixtures.WithBowls);

        bot.Start();
        env.RunUntilIdle(bot);

        Assert.Empty(env.Dry);
        Assert.Equal(new[] { "process.start", "process.end" }, env.Messages);
    }

    [Fact]
    public void NothingToWater_StaysIdleWithoutMessages()
    {
        var (env, bot, _) = Create(FarmFixtures.SmallField);
        env.Dry.Clear();

        bot.Start();

        Assert.False(bot.IsActive);
        Assert.Empty(env.Messages);
    }

    [Fact]
    public void UnreachableCrops_ReportedOnce()
    {
        var (env, bot, _) = Create(FarmFixtures.WalledOff);

        bot.Start();
        env.RunUntilIdle(bot);

        Assert.Equal(1, env.Messages.Count(m => m == "process.unreachable"));
        Assert.Equal(10, env.Dry.Count);
    }

    [Fact]
    public void RefillsMidRoute_UsingPlannedStops()
    {
        var (env, bot, _) = Create(FarmFixtures.PondSplit, water: 40, capacity: 40);

        bot.Start();
        Assert.Contains(bot.Route, s => s.Type == WateringAction.ActionType.Refill);
        env.RunUntilIdle(bot);

        Assert.Empty(env.Dry);
        Assert.Equal(3, env.Refills);
        Assert.Contains("process.end", env.Messages);
    }

    [Fact]
    public void EmptyCanAtStart_RefillsFirst()
    {
        var (env, bot, _) = Create(FarmFixtures.SmallField, water: 0);

        bot.Start();
        env.RunUntilIdle(bot);

        Assert.Empty(env.Dry);
        Assert.Equal(1, env.Refills);
    }

    [Fact]
    public void CanRunsDryEarly_RefillsUnplannedAndFinishes()
    {
        var (env, bot, _) = Create(FarmFixtures.PondSplit);
        env.WaterPerWatering = 2;

        bot.Start();
        env.RunUntilIdle(bot);

        Assert.Empty(env.Dry);
        Assert.Contains("process.end", env.Messages);
    }

    [Fact]
    public void RefillThatDoesNotTake_StopsWithNoWater()
    {
        var (env, bot, _) = Create(FarmFixtures.PondSplit);
        env.RefillWorks = false;

        bot.Start();
        env.RunUntilIdle(bot);

        Assert.Equal("process.waterless", env.Messages[^1]);
        Assert.NotEmpty(env.Dry);
    }

    [Fact]
    public void PathFailure_SkipsThatStopAndKeepsGoing()
    {
        var (env, bot, _) = Create(FarmFixtures.PondSplit);
        bot.Start();
        var blocked = bot.Route.First(s => s.Type == WateringAction.ActionType.Water);
        env.FailPathsTo.Add(blocked.StandPosition);

        env.RunUntilIdle(bot);

        Assert.Equal("process.end", env.Messages[^1]);
        Assert.All(env.Dry, tile => Assert.Contains(tile, blocked.Targets));
    }

    [Fact]
    public void FinishOrder_RouteThenFinalRefillThenReturn()
    {
        var (env, bot, options) = Create(FarmFixtures.WithBowls);
        options.RefillOnFinish = true;
        options.ReturnToStart = true;

        bot.Start();
        env.RunUntilIdle(bot);

        Assert.Empty(env.Dry);
        Assert.Equal(env.WaterCapacity, env.WaterLeft);
        Assert.Equal(1, env.Refills);
        Assert.Equal(FarmFixtures.WithBowls.Start, env.PlayerTile);
        Assert.Equal("process.end", env.Messages[^1]);
    }

    [Fact]
    public void RedoPathOnRefill_ReplansAndStillWatersEverything()
    {
        var (env, bot, options) = Create(FarmFixtures.PondSplit);
        options.RedoPathOnRefill = true;

        bot.Start();
        env.RunUntilIdle(bot);

        Assert.Empty(env.Dry);
        Assert.Equal(1, env.Messages.Count(m => m == "process.start"));
    }

    [Fact]
    public void TargetsWateredByOthers_AreSkipped()
    {
        var (env, bot, _) = Create(FarmFixtures.SmallField);
        bot.Start();
        var stolen = bot.Route.SelectMany(s => s.Targets).Skip(10).Take(5).ToList();
        foreach (var tile in stolen)
            env.Dry.Remove(tile);

        env.RunUntilIdle(bot);

        Assert.Empty(env.Dry);
        Assert.DoesNotContain(env.Watered, stolen.Contains);
    }

    [Fact]
    public void Exhausted_Stops()
    {
        var (env, bot, _) = Create(FarmFixtures.SmallField);
        env.Stamina = 10;

        bot.Start();
        env.RunUntilIdle(bot);

        Assert.Equal("process.exhausted", env.Messages[^1]);
        Assert.Equal(4, env.Watered.Count);
    }

    [Fact]
    public void MinStaminaReserve_IsConfigurable()
    {
        var (env, bot, options) = Create(FarmFixtures.SmallField);
        env.Stamina = 10;
        options.MinStaminaReserve = 0;

        bot.Start();
        env.RunUntilIdle(bot);

        Assert.Equal(5, env.Watered.Count);
    }

    [Theory]
    [InlineData("event", "process.event", false)]
    [InlineData("menu", "process.menu", false)]
    [InlineData("late", "process.late", true)]
    [InlineData("tool", "process.start", true)]
    [InlineData("world", "process.start", true)]
    public void Interrupts_StopWithTheRightMessageAndMovementHandling(string interrupt, string lastMessage, bool restoreMovement)
    {
        var (env, bot, _) = Create(FarmFixtures.SmallField);
        bot.Start();
        for (int i = 0; i < 5; i++)
            bot.Update();

        switch (interrupt)
        {
            case "event": env.IsEventRunning = true; break;
            case "menu": env.IsMenuOpen = true; break;
            case "late": env.TimeOfDay = BotController.LateNightCutoff; break;
            case "tool": env.IsHoldingWateringCan = false; break;
            case "world": env.IsWorldReady = false; break;
        }

        bot.Update();

        Assert.False(bot.IsActive);
        Assert.Equal(lastMessage, env.Messages[^1]);
        Assert.Equal(restoreMovement, env.Halts[^1]);
    }

    [Fact]
    public void UserStop_ShowsInterrupt()
    {
        var (env, bot, _) = Create(FarmFixtures.SmallField);
        bot.Start();

        bot.Stop();

        Assert.False(bot.IsActive);
        Assert.Equal("process.interrupt", env.Messages[^1]);
    }

    [Fact]
    public void Warp_StopsSilently()
    {
        var (env, bot, _) = Create(FarmFixtures.SmallField);
        bot.Start();

        bot.HandleWarped();

        Assert.False(bot.IsActive);
        Assert.Equal("process.start", env.Messages[^1]);
    }

    [Fact]
    public void GracePeriod_CoversTheFirstTicks()
    {
        var (env, bot, _) = Create(FarmFixtures.SmallField);
        bot.Start();
        Assert.True(bot.InGracePeriod);

        env.Ticks += BotController.GraceTicks;

        Assert.False(bot.InGracePeriod);
    }

    [Fact]
    public void IsWalking_OnlyWhileAWalkIsInProgress()
    {
        var (env, bot, _) = Create(FarmFixtures.SmallField);
        env.WalkTicks = 5;
        bot.Start();

        bot.Update();
        Assert.True(bot.IsWalking);

        for (int i = 0; i < 5; i++)
            bot.Update();
        Assert.False(bot.IsWalking);
    }

    [Fact]
    public void ManyUnreachableStands_OnePathAttemptPerTick()
    {
        var (env, bot, _) = Create(FarmFixtures.Checkerboard);
        bot.Start();
        foreach (var stop in bot.Route)
            env.FailPathsTo.Add(stop.StandPosition);

        int ticks = 0;
        while (bot.IsActive && ticks < 1000)
        {
            bot.Update();
            ticks++;
        }

        Assert.True(ticks >= bot.Route.Count(s => s.Type == WateringAction.ActionType.Water));
        Assert.Equal("process.end", env.Messages[^1]);
    }

    [Fact]
    public void Phase_EndsInReturnAfterRoute()
    {
        var (env, bot, options) = Create(FarmFixtures.SmallField);
        options.ReturnToStart = true;
        bot.Start();
        Assert.Equal(BotController.BotPhase.Route, bot.Phase);

        env.RunUntilIdle(bot);

        Assert.Equal(BotController.BotPhase.Return, bot.Phase);
        Assert.Equal(new Point(1, 2), env.PlayerTile);
    }
}
