using Microsoft.Xna.Framework;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// The watering bot's state machine, free of game types. The phase says what the bot is doing
/// (the planned route, the final refill, walking home); the state says where it is in that work
/// (advancing, walking, waiting on an animation). Each <see cref="Update"/> does at most one step,
/// and moving on to the next stop always waits for the following tick, so a run of unreachable
/// stands costs one path search per tick instead of a deep chain of calls in one tick.
/// </summary>
internal sealed class BotController
{
    /// <summary>What the bot is working on.</summary>
    public enum BotPhase
    {
        /// <summary>Walking the planned route: crops, pet bowls, and planned refills.</summary>
        Route,
        /// <summary>Topping up the can after the route, if configured.</summary>
        FinalRefill,
        /// <summary>Walking back to the start tile, if configured.</summary>
        Return
    }

    private enum BotState
    {
        /// <summary>Not running.</summary>
        Idle,
        /// <summary>Pick the next stop and start walking to it on this tick.</summary>
        Advancing,
        /// <summary>Walking toward a stop, a refill, or home.</summary>
        Walking,
        /// <summary>Holding the can at a stand while the charge builds.</summary>
        Charging,
        /// <summary>Watering animation playing at a stand.</summary>
        WaitingForAnimation,
        /// <summary>Refill animation playing at a water source.</summary>
        WaitingAfterRefill
    }

    /// <summary>Game time (1:50 AM) after which the bot stops, ten minutes before the 2 AM pass-out.</summary>
    public const int LateNightCutoff = 2550;

    /// <summary>Ticks after starting during which stop requests are ignored.</summary>
    public const int GraceTicks = 30;

    private readonly IBotEnvironment _env;
    private readonly IBotOptions _options;

    private BotState _state = BotState.Idle;
    private IReadOnlyList<WateringAction> _route = Array.Empty<WateringAction>();
    private ITileGrid? _grid;
    private int _stopIndex;
    private int _useIndex;
    private Placement? _charging;
    private int _chargeLevel;
    private int _nextChargeTick;
    private UseTiming _timing = UseTiming.Vanilla;
    private WateringAction? _detour;
    private Point _startTile;
    private int _startTick;

    public BotController(IBotEnvironment env, IBotOptions options)
    {
        _env = env;
        _options = options;
    }

    /// <summary>Whether the bot is running.</summary>
    public bool IsActive => _state != BotState.Idle;

    /// <summary>Whether the bot is walking the farmer.</summary>
    public bool IsWalking => _state == BotState.Walking;

    /// <summary>Whether the bot started recently enough that stop requests should be ignored.</summary>
    public bool InGracePeriod => IsActive && _env.Ticks - _startTick < GraceTicks;

    /// <summary>What the bot is working on.</summary>
    public BotPhase Phase { get; private set; } = BotPhase.Route;

    /// <summary>The current planned route.</summary>
    public IReadOnlyList<WateringAction> Route => _route;

    /// <summary>The stops still ahead, starting with the one being walked to or worked.</summary>
    public IEnumerable<WateringAction> RemainingRoute => IsActive ? _route.Skip(_stopIndex) : Array.Empty<WateringAction>();

    /// <summary>Plan from the farmer's tile as <see cref="Start"/> would, without starting.</summary>
    public IReadOnlyList<WateringAction> Preview() => IsActive ? _route : Plan(_env.Scan(_options.WaterPetBowl), returnTo: null, Timing()).Stops;

    /// <summary>Plan from the farmer's tile and start. Does nothing if nothing needs water.</summary>
    public void Start()
    {
        if (IsActive)
            return;

        _startTile = _env.PlayerTile;
        Begin(resumed: false);
    }

    /// <summary>Stop in response to a user interrupt.</summary>
    public void Stop()
    {
        if (IsActive)
            StopInternal("WateringBot: stopped by user.", "process.interrupt");
    }

    /// <summary>Stop when the farmer changes location, since the plan no longer applies.</summary>
    public void HandleWarped()
    {
        if (IsActive)
            StopInternal("WateringBot: player warped, stopping.", level: Logger.LevelWarn);
    }

    /// <summary>Run one tick: safety checks, then one step of the current state.</summary>
    public void Update()
    {
        if (_state == BotState.Idle || StoppedBySafetyCheck())
            return;

        switch (_state)
        {
            case BotState.Advancing:
                Advance();
                break;

            case BotState.Walking:
                var status = _env.UpdateMovement();
                if (status == MoveStatus.Arrived)
                    OnArrived();
                else if (status is MoveStatus.Failed or MoveStatus.Idle)
                    OnPathFailed();
                break;

            case BotState.Charging:
                if (_env.Ticks >= _nextChargeTick)
                    StepCharge();
                break;

            case BotState.WaitingForAnimation:
                if (_env.IsAnimationComplete)
                    ProcessStop();
                break;

            case BotState.WaitingAfterRefill:
                if (_env.IsAnimationComplete)
                    AfterRefill();
                break;
        }
    }

    /// <summary>
    /// Scan and plan from the farmer's tile. A resumed plan (after a refill with
    /// <see cref="IBotOptions.RedoPathOnRefill"/>) keeps the phase, start tile, and start time.
    /// </summary>
    private void Begin(bool resumed)
    {
        var world = _env.Scan(_options.WaterPetBowl);
        _grid = world.Grid;
        _timing = Timing();
        var plan = Plan(world, _options.ReturnToStart ? _startTile : null, _timing);

        int unreachable = plan.Reachability.UnreachableCrops.Count;
        if (!resumed && unreachable > 0)
            _env.ShowMessage("process.unreachable", MessageKind.Error, new { count = unreachable });

        if (!resumed && plan.IsEmpty)
        {
            Logger.Debug("WateringBot: nothing needs watering.");
            if (unreachable == 0)
                _env.ShowMessage(_env.IsRainingHere ? "process.rain" : "process.nothing", MessageKind.Info);
            return;
        }

        _route = plan.Stops;
        _stopIndex = 0;
        _useIndex = 0;
        _detour = null;
        _state = BotState.Advancing;

        if (!resumed)
        {
            Phase = BotPhase.Route;
            _startTick = _env.Ticks;
            _env.ShowMessage("process.start", MessageKind.Info);
            Logger.Info("WateringBot: started.");
        }
    }

    private UseTiming Timing() => new(_options.WateringSpeed, _options.RunWhileWatering);

    private RoutePlan Plan(WorldSnapshot world, Point? returnTo, UseTiming timing)
    {
        int maxLevel = _options.UseChargedWatering ? Math.Min(_env.Can.MaxLevel, _options.MaxChargeLevel) : 0;
        return WateringPlanner.Plan(new PlanRequest(
            _env.PlayerTile,
            world.Grid,
            world.Crops,
            world.Bowls,
            _options.UseSmallGrouping,
            _env.WaterLeft,
            _env.WaterCapacity,
            returnTo,
            maxLevel,
            timing));
    }

    private bool StoppedBySafetyCheck()
    {
        if (!_env.IsWorldReady)
            StopInternal("WateringBot: world unloaded, stopping.");
        else if (!_env.IsHoldingWateringCan)
            StopInternal("WateringBot: tool changed, stopping.", level: Logger.LevelWarn);
        else if (_env.IsEventRunning)
            StopInternal("WateringBot: event started, stopping.", "process.event", restoreMovement: false);
        else if (_env.IsMenuOpen)
            StopInternal("WateringBot: menu opened, stopping.", "process.menu", restoreMovement: false);
        else if (_env.TimeOfDay >= LateNightCutoff)
            StopInternal("WateringBot: too late, stopping.", "process.late");
        else
            return false;

        return true;
    }

    /// <summary>Pick what to walk to next and start the walk.</summary>
    private void Advance()
    {
        if (_detour != null)
        {
            Walk(_detour.StandPosition);
            return;
        }

        switch (Phase)
        {
            case BotPhase.Route:
                while (_stopIndex < _route.Count && CanSkip(_route[_stopIndex]))
                    NextStop();

                if (_stopIndex >= _route.Count)
                    Phase = BotPhase.FinalRefill;
                else
                    Walk(_route[_stopIndex].StandPosition);
                break;

            case BotPhase.FinalRefill:
                Phase = BotPhase.Return;
                if (_options.RefillOnFinish && ShouldTopUp())
                    StartDetourRefill();
                break;

            case BotPhase.Return:
                if (!_options.ReturnToStart || _env.PlayerTile == _startTile)
                    Finish();
                else
                    Walk(_startTile);
                break;
        }
    }

    /// <summary>A stop whose remaining targets were all watered meanwhile, or a refill the can doesn't need.</summary>
    private bool CanSkip(WateringAction stop)
    {
        if (stop.Type == WateringAction.ActionType.Refill)
            return _env.WaterLeft >= _env.WaterCapacity;

        for (int i = _useIndex; i < stop.Uses.Count; i++)
        {
            if (stop.Uses[i].Tiles.Any(_env.TargetNeedsWater))
                return false;
        }

        return true;
    }

    private void Walk(Point target)
    {
        _state = BotState.Walking;
        switch (_env.StartPath(target))
        {
            case MoveStatus.Arrived:
                OnArrived();
                break;
            case MoveStatus.Failed:
            case MoveStatus.Idle:
                OnPathFailed();
                break;
        }
    }

    private void OnArrived()
    {
        if (_detour != null)
        {
            Refill(_detour);
            return;
        }

        if (Phase == BotPhase.Return)
        {
            Finish();
            return;
        }

        var stop = _route[_stopIndex];
        if (stop.Type == WateringAction.ActionType.Refill)
            Refill(stop);
        else
            ProcessStop();
    }

    private void Refill(WateringAction refill)
    {
        _env.Use(refill.Uses[0]);
        _state = BotState.WaitingAfterRefill;
    }

    /// <summary>
    /// Make the next use at the current stand that still has dry targets, lowered to the cheapest
    /// level that waters what is left, or move on.
    /// </summary>
    private void ProcessStop()
    {
        var stop = _route[_stopIndex];

        while (_useIndex < stop.Uses.Count)
        {
            var planned = stop.Uses[_useIndex];
            var dry = planned.Tiles.Where(_env.TargetNeedsWater).ToList();
            if (dry.Count == 0)
            {
                Logger.Trace($"WateringBot: skipping {planned}, no longer needs water.");
                _useIndex++;
                continue;
            }

            var use = planned.Downgrade(dry);
            var can = _env.Can;
            if (_env.Stamina - can.StaminaCost(use.Level) < _options.MinStaminaReserve)
            {
                StopInternal("WateringBot: exhausted.", "process.exhausted");
                return;
            }

            if (_env.WaterLeft < can.WaterCost(use.Level))
            {
                Logger.Debug("WateringBot: can ran dry before a planned refill.");
                StartDetourRefill();
                return;
            }

            _useIndex++;
            BeginUse(use);
            return;
        }

        NextStop();
    }

    private void BeginUse(Placement use)
    {
        if (use.Level == 0)
        {
            Release(use);
            return;
        }

        _env.BeginCharge(use);
        _charging = use;
        _chargeLevel = 0;
        _nextChargeTick = _env.Ticks + _timing.ChargeTicksPerLevel;
        _state = BotState.Charging;
    }

    private void StepCharge()
    {
        var use = _charging!;
        _env.ChargeTo(++_chargeLevel);
        if (_chargeLevel < use.Level)
        {
            _nextChargeTick += _timing.ChargeTicksPerLevel;
            return;
        }

        _charging = null;
        Release(use);
    }

    private void Release(Placement use)
    {
        _env.Use(use);
        _state = BotState.WaitingForAnimation;
    }

    private void NextStop()
    {
        _stopIndex++;
        _useIndex = 0;
        _state = BotState.Advancing;
    }

    /// <summary>Head to the nearest water outside the plan (can ran dry, or the final top-up).</summary>
    private void StartDetourRefill()
    {
        _detour = _grid == null ? null : WaterSourceFinder.FindNearest(_env.PlayerTile, _grid);
        if (_detour == null)
        {
            StopInternal("WateringBot: no water source found.", "process.waterless", level: Logger.LevelWarn);
            return;
        }

        _state = BotState.Advancing;
    }

    private void AfterRefill()
    {
        // Without this, a refill that didn't take would loop walk, refill, walk, refill forever.
        if (_env.WaterLeft <= 0)
        {
            StopInternal("WateringBot: refill did not fill the can.", "process.waterless", level: Logger.LevelWarn);
            return;
        }

        if (_detour != null)
            _detour = null;
        else
            NextStop();

        _state = BotState.Advancing;

        if (_options.RedoPathOnRefill && Phase == BotPhase.Route)
        {
            Logger.Debug("WateringBot: recalculating route after refill.");
            Begin(resumed: true);
        }
    }

    private void OnPathFailed()
    {
        if (_detour != null)
        {
            StopInternal("WateringBot: can't reach water source.", "process.waterless", level: Logger.LevelWarn);
            return;
        }

        if (Phase == BotPhase.Return)
        {
            Logger.Warn("WateringBot: can't reach start position.");
            Finish();
            return;
        }

        var stand = _route[_stopIndex].StandPosition;
        Logger.Warn($"WateringBot: path to ({stand.X},{stand.Y}) failed, skipping to next stop.");
        _grid?.Invalidate(stand);
        NextStop();
    }

    private bool ShouldTopUp()
    {
        int capacity = _env.WaterCapacity;
        if (capacity <= 0 || capacity == int.MaxValue)
            return false;

        return (float)_env.WaterLeft / capacity < _options.RefillIfLower * 0.01f;
    }

    private void Finish() =>
        StopInternal("WateringBot: finished watering.", "process.end", MessageKind.Success);

    /// <summary>The single way the bot stops; owns all cleanup.</summary>
    private void StopInternal(
        string logMessage,
        string? hudKey = null,
        MessageKind kind = MessageKind.Error,
        bool restoreMovement = true,
        int level = Logger.LevelInfo)
    {
        _state = BotState.Idle;
        _detour = null;
        _charging = null;
        _env.Halt(restoreMovement);

        if (hudKey != null)
            _env.ShowMessage(hudKey, kind);

        Logger.Log(logMessage, level);
    }
}
