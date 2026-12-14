using Microsoft.Xna.Framework;
using WaterBot.Framework;
using WaterBot.Framework.Models;
using WaterBot.Tests.Planning;

namespace WaterBot.Tests.Bot;

/// <summary>Options for <see cref="BotController"/> tests, with the mod's defaults.</summary>
internal sealed class FakeOptions : IBotOptions
{
    public bool UseSmallGrouping { get; set; }
    public bool RefillOnFinish { get; set; }
    public int RefillIfLower { get; set; } = 95;
    public bool RedoPathOnRefill { get; set; }
    public bool WaterPetBowl { get; set; } = true;
    public bool ReturnToStart { get; set; }
    public int MinStaminaReserve { get; set; } = 2;
    public bool UseChargedWatering { get; set; } = true;
    public int MaxChargeLevel { get; set; } = ChargeShapes.MaxLevel;
    public int WateringSpeed { get; set; } = 100;
    public bool RunWhileWatering { get; set; } = true;
}

/// <summary>
/// A game stand-in for <see cref="BotController"/>: a <see cref="MockTileGrid"/> farm where walks take
/// a few ticks, each use waters its charge shape for the game's water and stamina cost, and aiming
/// at water refills the can.
/// </summary>
internal sealed class FakeBotEnvironment : IBotEnvironment
{
    private readonly MockTileGrid _grid;
    private readonly FarmFixture _farm;
    private readonly HashSet<Point> _dry;
    private Point? _walkTarget;
    private int _walkTicksLeft;

    public FakeBotEnvironment(FarmFixture farm, int water = 40, int capacity = 40)
    {
        _farm = farm;
        _grid = farm.CreateGrid();
        PlayerTile = farm.Start;
        WaterLeft = water;
        WaterCapacity = capacity;
        _dry = _grid.CropTiles.Select(t => t.Position).Concat(farm.Bowls.SelectMany(b => b)).ToHashSet();
    }

    public bool IsWorldReady { get; set; } = true;
    public bool IsHoldingWateringCan { get; set; } = true;
    public bool IsEventRunning { get; set; }
    public bool IsMenuOpen { get; set; }
    public int TimeOfDay { get; set; } = 900;

    public bool IsRainingHere { get; set; }
    public int Ticks { get; set; }
    public Point PlayerTile { get; set; }
    public float Stamina { get; set; } = 270;
    public int WaterLeft { get; set; }
    public int WaterCapacity { get; set; }
    public CanProfile Can { get; set; } = CanProfile.Basic;
    public bool IsAnimationComplete => true;

    /// <summary>Ticks each walk takes before arriving.</summary>
    public int WalkTicks { get; set; } = 2;

    /// <summary>Multiplier on the water each use costs; above 1 the plan's refills come too late.</summary>
    public int WaterPerWatering { get; set; } = 1;

    /// <summary>When false, aiming at water does nothing (a refill that doesn't take).</summary>
    public bool RefillWorks { get; set; } = true;

    /// <summary>Stand tiles that can never be walked to.</summary>
    public HashSet<Point> FailPathsTo { get; } = new();

    public HashSet<Point> Dry => _dry;
    public List<Point> Watered { get; } = new();
    public List<Placement> Uses { get; } = new();
    public int Refills { get; private set; }

    /// <summary>Ticks at which each charge level was reached, and the level.</summary>
    public List<(int Tick, int Level)> Charges { get; } = new();

    /// <summary>The level held right now; 0 when not charging.</summary>
    public int ToolPower { get; private set; }
    public List<string> Messages { get; } = new();
    public List<bool> Halts { get; } = new();

    public WorldSnapshot Scan(bool includeBowls)
    {
        var crops = _grid.CropTiles.Where(t => _dry.Contains(t.Position)).ToList();
        var bowls = includeBowls ? _farm.Bowls.Where(b => b.Any(_dry.Contains)).ToList() : new List<IReadOnlyCollection<Point>>();
        return new WorldSnapshot(_grid, crops, bowls);
    }

    public bool TargetNeedsWater(Point tile) => _dry.Contains(tile);

    public MoveStatus StartPath(Point target)
    {
        if (target == PlayerTile)
            return MoveStatus.Arrived;
        if (FailPathsTo.Contains(target) || Pathfinder.FindPath(PlayerTile, target, _grid) == null)
            return MoveStatus.Failed;

        _walkTarget = target;
        _walkTicksLeft = WalkTicks;
        return MoveStatus.Moving;
    }

    public MoveStatus UpdateMovement()
    {
        if (_walkTarget is not Point target)
            return MoveStatus.Idle;
        if (--_walkTicksLeft > 0)
            return MoveStatus.Moving;

        PlayerTile = target;
        _walkTarget = null;
        return MoveStatus.Arrived;
    }

    public void BeginCharge(Placement use) => ToolPower = 0;

    public void ChargeTo(int level)
    {
        ToolPower = level;
        Charges.Add((Ticks, level));
    }

    public void Use(Placement use)
    {
        ToolPower = 0;
        if (_grid.GetOrQuery(use.Aim.X, use.Aim.Y).IsWaterSource)
        {
            Refills++;
            if (RefillWorks)
                WaterLeft = WaterCapacity;
            return;
        }

        if (WaterLeft <= 0)
            return;

        Uses.Add(use);
        WaterLeft -= Can.WaterCost(use.Level) * WaterPerWatering;
        Stamina -= Can.StaminaCost(use.Level);
        foreach (var tile in use.Shape)
        {
            if (_dry.Remove(tile))
                Watered.Add(tile);
        }
    }

    public void Halt(bool restoreMovement)
    {
        _walkTarget = null;
        ToolPower = 0;
        Halts.Add(restoreMovement);
    }

    public void ShowMessage(string key, MessageKind kind, object? tokens = null) => Messages.Add(key);

    /// <summary>Tick the controller until it stops, failing the test if it never does.</summary>
    public void RunUntilIdle(BotController controller, int maxTicks = 100_000)
    {
        for (int i = 0; i < maxTicks && controller.IsActive; i++)
        {
            Ticks++;
            controller.Update();
        }

        if (controller.IsActive)
            throw new InvalidOperationException("Bot never stopped.");
    }
}
