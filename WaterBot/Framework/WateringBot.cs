using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;
using WaterBot.Framework.Models;

namespace WaterBot.Framework;

/// <summary>
/// State machine that orchestrates automated crop watering.
/// All game state mutation happens on the main thread via <see cref="IGameLoopEvents.UpdateTicked"/>.
/// Uses <see cref="FarmerMover"/> for smooth player movement instead of PathFindController.
/// </summary>
internal sealed class WateringBot
{
    /// <summary>The possible states of the watering bot's lifecycle.</summary>
    private enum BotState
    {
        /// <summary>Bot is not running. Waiting for user trigger.</summary>
        Idle,
        /// <summary>Farmer is walking toward the next watering action's standing position.</summary>
        Walking,
        /// <summary>Farmer is at the standing position and processing watering targets.</summary>
        Watering,
        /// <summary>Watering animation is playing; waiting for the tick delay to elapse.</summary>
        WaitingForAnimation,
        /// <summary>Farmer is walking toward a water source to refill the can.</summary>
        Refilling,
        /// <summary>Refill animation is playing; waiting for the tick delay to elapse.</summary>
        WaitingAfterRefill,
        /// <summary>All work is done; farmer is walking back to where the bot was started.</summary>
        ReturningHome
    }

    /// <summary>Game time (1:50 AM) after which the bot stops, ten minutes before the 2 AM pass-out.</summary>
    private const int LateNightCutoff = 2550;

    private readonly IModHelper _helper;
    private readonly ModConfig _config;
    private readonly FarmerMover _mover = new();

    // Current operation state
    private BotState _state = BotState.Idle;
    private TileGrid _grid = new();
    private List<CropGroup> _groupRoute = new();
    private List<WateringAction> _currentActions = new();
    private int _currentGroupIndex;
    private int _currentActionIndex;
    private WateringAction? _refillAction;
    private int _startTick;
    private Point _startTile;
    private bool _bowlDone;
    private bool _finishing;
    private Farmer _farmer = null!;

    /// <summary>Whether the bot is currently running (any state other than Idle).</summary>
    public bool IsActive => _state != BotState.Idle;

    /// <summary>Whether the bot started recently enough that stop requests should be ignored.</summary>
    public bool InGracePeriod => IsActive && Game1.ticks - _startTick < 30;

    /// <summary>
    /// Whether the bot is currently walking its farmer. The Harmony patch in <see cref="ModEntry"/>
    /// reads this to suppress <see cref="FarmerSprite.StopAnimation"/> for this farmer only.
    /// </summary>
    public bool IsWalking { get; private set; }

    /// <summary>The sprite of the farmer this bot is driving, or null before the first start.</summary>
    public FarmerSprite? Sprite => _farmer?.FarmerSprite;

    /// <summary>
    /// Create a new WateringBot. One instance exists per split-screen player; <see cref="ModEntry"/>
    /// owns the SMAPI event subscriptions and forwards them to the current screen's bot.
    /// </summary>
    /// <param name="helper">SMAPI mod helper for translations.</param>
    /// <param name="config">Mod configuration (injected, not static).</param>
    public WateringBot(IModHelper helper, ModConfig config)
    {
        _helper = helper;
        _config = config;
    }

    /// <summary>
    /// Start the watering bot for the given farmer from their current position.
    /// Scans the map for crops, groups them, plans an optimal route, and begins
    /// walking to the first watering position. Does nothing if no crops or pet bowls need watering.
    /// </summary>
    public void Start(Farmer farmer)
    {
        _farmer = farmer;
        _startTile = _farmer.TilePoint;
        Begin(resumed: false);
    }

    /// <summary>
    /// Plan the route from the player's current position and begin executing it.
    /// </summary>
    /// <param name="resumed">True when replanning mid-run (after a refill), which keeps the start tile and
    /// continues to the finish sequence instead of silently idling when nothing is left to water.</param>
    private void Begin(bool resumed)
    {
        var location = _farmer.currentLocation;
        var player = _farmer;

        _bowlDone = false;
        _finishing = false;
        _grid.Load(location, _farmer);

        var groups = _grid.CropTiles.Count == 0
            ? new List<CropGroup>()
            : _config.UseSmallGrouping
                ? CropGrouper.GroupByMinimalCover(_grid.CropTiles, _grid)
                : CropGrouper.GroupByAdjacency(_grid.CropTiles, _grid);

        _groupRoute = RoutePlanner.OrderGroups(groups, player.TilePoint);
        _currentGroupIndex = 0;
        _currentActions = _groupRoute.Count > 0
            ? RoutePlanner.PlanWateringPath(_groupRoute[0], player.TilePoint, _grid)
            : new List<WateringAction>();
        _currentActionIndex = 0;

        bool bowlPending = _config.WaterPetBowl && PetBowlFinder.FindUnwateredBowls(location).Count > 0;

        if (_groupRoute.Count == 0 && !bowlPending && !resumed)
        {
            Logger.Debug("WateringBot: nothing needs watering.");
            return;
        }

        _state = BotState.Walking;
        if (!resumed)
        {
            _startTick = Game1.ticks;
            ShowMessage("process.start", HUDMessage.newQuest_type);
            Logger.Info("WateringBot: started.");
        }

        if (_currentActions.Count == 0)
        {
            AdvanceToNextGroup();
            return;
        }

        if (GetWateringCan() is WateringCan can && can.WaterLeft <= 0)
        {
            BeginRefill();
            return;
        }

        WalkToCurrentAction();
    }

    /// <summary>
    /// Stop the bot immediately in response to a user interrupt (any button press).
    /// Halts farmer movement and displays an interruption message.
    /// </summary>
    public void Stop()
    {
        if (!IsActive) return;

        StopInternal("WateringBot: stopped by user.", "process.interrupt");
    }

    /// <summary>
    /// Main tick handler. Drives the state machine on the main thread each game tick.
    /// Updates the farmer mover when walking, counts down animation delays, and
    /// performs safety checks (world ready, tool equipped, no event or menu, not too late).
    /// </summary>
    public void Update()
    {
        if (_state == BotState.Idle)
            return;

        if (!Context.IsWorldReady)
        {
            StopInternal("WateringBot: world unloaded, stopping.");
            return;
        }

        if (_farmer.CurrentTool is not WateringCan)
        {
            StopInternal("WateringBot: tool changed, stopping.", level: Logger.LevelWarn);
            return;
        }

        if (Game1.eventUp)
        {
            StopInternal("WateringBot: event started, stopping.", "process.event", restoreMovement: false);
            return;
        }

        if (Game1.activeClickableMenu != null)
        {
            StopInternal("WateringBot: menu opened, stopping.", "process.menu", restoreMovement: false);
            return;
        }

        if (Game1.timeOfDay >= LateNightCutoff)
        {
            StopInternal("WateringBot: too late, stopping.", "process.late");
            return;
        }

        // Drive the mover each tick when walking
        if (_state is BotState.Walking or BotState.Refilling or BotState.ReturningHome)
            _mover.Update();

        switch (_state)
        {
            case BotState.WaitingForAnimation:
                if (!WateringAnimator.IsAnimationComplete(_farmer))
                    return;
                _state = BotState.Watering;
                ProcessCurrentAction();
                break;

            case BotState.WaitingAfterRefill:
                if (!WateringAnimator.IsAnimationComplete(_farmer))
                    return;
                AfterRefill();
                break;
        }
    }

    /// <summary>
    /// Safety handler: stop the bot if the player warps to another location,
    /// since the map data and pathfinding are no longer valid.
    /// </summary>
    public void HandleWarped()
    {
        if (IsActive)
            StopInternal("WateringBot: player warped, stopping.", level: Logger.LevelWarn);
    }

    /// <summary>
    /// Callback fired by <see cref="FarmerMover"/> when the farmer reaches the
    /// destination tile. Routes to either refill handling or crop watering
    /// depending on the current bot state.
    /// </summary>
    private void OnArrived(Character c, GameLocation location)
    {
        if (!IsActive) return;

        IsWalking = false;

        if (_state == BotState.Refilling)
        {
            PerformRefill();
            return;
        }

        if (_state == BotState.ReturningHome)
        {
            Finish();
            return;
        }

        _state = BotState.Watering;
        ProcessCurrentAction();
    }

    /// <summary>
    /// Process the next tile in the current watering action. Checks stamina and water
    /// level before each tile. When all targets in an action are done, advances to the
    /// next action or group. Triggers the watering animation and sets a tick delay.
    /// </summary>
    private void ProcessCurrentAction()
    {
        if (!IsActive) return;

        if (_farmer.Stamina <= 2f)
        {
            StopInternal("WateringBot: exhausted.", "process.exhausted");
            return;
        }

        if (GetWateringCan() is WateringCan can && can.WaterLeft <= 0)
        {
            BeginRefill();
            return;
        }

        if (_currentActionIndex >= _currentActions.Count)
        {
            AdvanceToNextGroup();
            return;
        }

        var action = _currentActions[_currentActionIndex];
        var target = DequeueLiveTarget(action);

        if (target is Point tile)
        {
            WateringAnimator.AnimateWatering(_farmer, tile);
            _state = BotState.WaitingForAnimation;
        }
        else
        {
            // All targets in this action are done — advance to next action
            _currentActionIndex++;
            if (_currentActionIndex < _currentActions.Count)
            {
                _state = BotState.Walking;
                WalkToCurrentAction();
            }
            else
            {
                AdvanceToNextGroup();
            }
        }
    }

    /// <summary>
    /// Advance to the next crop group in the route. Plans a new watering path for it.
    /// If all groups are done, runs the finish sequence.
    /// </summary>
    private void AdvanceToNextGroup()
    {
        _currentGroupIndex++;

        if (_currentGroupIndex >= _groupRoute.Count)
        {
            RunFinishSequence();
            return;
        }

        _currentActions = RoutePlanner.PlanWateringPath(
            _groupRoute[_currentGroupIndex],
            _farmer.TilePoint,
            _grid);
        _currentActionIndex = 0;

        if (_currentActions.Count > 0)
        {
            _state = BotState.Walking;
            WalkToCurrentAction();
        }
        else
        {
            // Empty group (all tiles unreachable) — skip to next
            AdvanceToNextGroup();
        }
    }

    /// <summary>
    /// Run the steps after all crop groups are done, in order: water pet bowls,
    /// refill on finish, return to the start tile, then end the session.
    /// Each step re-enters this method (via <see cref="AdvanceToNextGroup"/> or
    /// <see cref="AfterRefill"/>) when it completes.
    /// </summary>
    private void RunFinishSequence()
    {
        if (_config.WaterPetBowl && !_bowlDone)
        {
            _bowlDone = true;
            var bowls = PetBowlFinder.FindUnwateredBowls(_farmer.currentLocation);
            var actions = PetBowlPlanner.PlanBowlActions(bowls, _farmer.TilePoint, _grid);

            if (actions.Count > 0)
            {
                _currentActions = actions;
                _currentActionIndex = 0;
                _state = BotState.Walking;
                WalkToCurrentAction();
                return;
            }
        }

        if (_config.RefillOnFinish && !_finishing && ShouldRefill())
        {
            _finishing = true;
            BeginRefill();
            return;
        }

        ReturnToStart();
    }

    /// <summary>
    /// Walk the farmer back to the tile where the bot was started, if
    /// <see cref="ModConfig.ReturnToStart"/> is enabled, then end the session.
    /// </summary>
    private void ReturnToStart()
    {
        if (!_config.ReturnToStart || _farmer.TilePoint == _startTile)
        {
            Finish();
            return;
        }

        _state = BotState.ReturningHome;
        IsWalking = true;
        WateringAnimator.ResetFarmerState(_farmer);
        _mover.StartPath(_farmer, _startTile, _farmer.currentLocation, OnArrived,
            onPathFailed: () =>
            {
                IsWalking = false;
                Logger.Warn("WateringBot: can't reach start position.");
                Finish();
            });
    }

    /// <summary>
    /// End the bot session after all work is complete.
    /// </summary>
    private void Finish()
    {
        StopInternal("WateringBot: finished watering.", "process.end", HUDMessage.achievement_type);
    }

    /// <summary>
    /// Initiate a refill sequence: find the nearest water source via BFS,
    /// then walk the farmer to its standing position. If no water source is
    /// reachable, stops the bot with an error message.
    /// </summary>
    private void BeginRefill()
    {
        _refillAction = WaterSourceFinder.FindNearest(_farmer.TilePoint, _grid);

        if (_refillAction == null)
        {
            StopInternal("WateringBot: no water source found.", "process.waterless", level: Logger.LevelWarn);
            return;
        }

        _state = BotState.Refilling;
        IsWalking = true;
        WateringAnimator.ResetFarmerState(_farmer);
        _mover.StartPath(_farmer, _refillAction.StandPosition, _farmer.currentLocation, OnArrived,
            onPathFailed: () => StopInternal(
                "WateringBot: can't reach water source.", "process.waterless", level: Logger.LevelWarn));
    }

    /// <summary>
    /// Perform the refill animation at the water source tile.
    /// Dequeues the refill target and triggers the watering animation
    /// (which the game interprets as a refill when aimed at water).
    /// </summary>
    private void PerformRefill()
    {
        if (_refillAction?.TryDequeueTarget() is Point refillTile)
        {
            WateringAnimator.AnimateWatering(_farmer, refillTile);
            _state = BotState.WaitingAfterRefill;
        }
        else
        {
            AfterRefill();
        }
    }

    /// <summary>
    /// Called after the refill animation completes. A refill-on-finish continues to
    /// <see cref="ReturnToStart"/>; otherwise either recalculates the entire route
    /// (if <see cref="ModConfig.RedoPathOnRefill"/> is enabled) or resumes the current
    /// path from where it left off.
    /// </summary>
    private void AfterRefill()
    {
        // Without this, a refill that didn't take would loop walk, refill, walk, refill forever.
        if (GetWateringCan() is not WateringCan can || can.WaterLeft <= 0)
        {
            StopInternal("WateringBot: refill did not fill the can.", "process.waterless", level: Logger.LevelWarn);
            return;
        }

        if (_finishing)
        {
            ReturnToStart();
        }
        else if (_config.RedoPathOnRefill)
        {
            Logger.Debug("WateringBot: recalculating route after refill.");
            Begin(resumed: true);
        }
        else
        {
            _state = BotState.Walking;
            if (_currentActionIndex < _currentActions.Count)
                WalkToCurrentAction();
            else
                AdvanceToNextGroup();
        }
    }

    /// <summary>
    /// Start walking the farmer to the current watering action's standing position.
    /// If there are no more actions, advances to the next group instead.
    /// </summary>
    private void WalkToCurrentAction()
    {
        if (_currentActionIndex >= _currentActions.Count)
        {
            AdvanceToNextGroup();
            return;
        }

        IsWalking = true;
        WateringAnimator.ResetFarmerState(_farmer);
        var target = _currentActions[_currentActionIndex].StandPosition;
        _mover.StartPath(_farmer, target, _farmer.currentLocation, OnArrived, onPathFailed: OnPathFailed);
    }

    /// <summary>
    /// Called when pathfinding to a watering action fails (unreachable or stuck).
    /// Skips the current action and tries the next one, or advances to the next group.
    /// </summary>
    private void OnPathFailed()
    {
        IsWalking = false;
        Logger.Warn("WateringBot: path failed, skipping to next action.");
        _grid.Invalidate(_currentActions[_currentActionIndex].StandPosition);
        _currentActionIndex++;
        if (_currentActionIndex < _currentActions.Count)
        {
            WalkToCurrentAction();
        }
        else
        {
            AdvanceToNextGroup();
        }
    }

    /// <summary>
    /// Check whether the watering can should be refilled based on the
    /// <see cref="ModConfig.RefillIfLower"/> threshold percentage.
    /// </summary>
    /// <returns>True if water level is below the configured threshold.</returns>
    private bool ShouldRefill()
    {
        if (GetWateringCan() is not WateringCan can)
            return false;

        float pct = (float)can.WaterLeft / can.waterCanMax;
        return pct < _config.RefillIfLower * 0.01f;
    }

    /// <summary>
    /// Dequeue the next target that still needs water, skipping tiles that changed since
    /// planning (watered by another player, harvested, or a bowl already filled).
    /// </summary>
    private Point? DequeueLiveTarget(WateringAction action)
    {
        while (action.TryDequeueTarget() is Point tile)
        {
            if (TargetStillNeedsWater(_farmer.currentLocation, tile))
                return tile;

            Logger.Trace($"WateringBot: skipping ({tile.X},{tile.Y}), no longer needs water.");
        }

        return null;
    }

    /// <summary>Whether a planned target (crop, garden pot, or pet bowl tile) still needs water.</summary>
    private static bool TargetStillNeedsWater(GameLocation location, Point tile)
    {
        if (HoeDirtLookup.GetHoeDirtAt(location, tile) is HoeDirt hoeDirt)
            return HoeDirtLookup.NeedsWatering(hoeDirt);

        if (PetBowlFinder.GetBowlAt(location, tile) is PetBowl bowl)
            return !bowl.watered.Value;

        return false;
    }

    /// <summary>
    /// Get the player's currently equipped watering can, or null if a different tool
    /// is selected. Uses safe cast to avoid <see cref="InvalidCastException"/>.
    /// </summary>
    private WateringCan? GetWateringCan()
    {
        return _farmer.CurrentTool as WateringCan;
    }

    /// <summary>
    /// The single way the bot stops: clears the walking flag, goes Idle, stops the mover,
    /// resets the farmer's tool state, then shows an optional HUD message and logs.
    /// </summary>
    /// <param name="logMessage">Message to log.</param>
    /// <param name="hudKey">Optional i18n key for a HUD banner, or null for a silent stop.</param>
    /// <param name="hudType">HUD message type controlling the banner style.</param>
    /// <param name="restoreMovement">False when the game owns movement (events, menus), so the
    /// bot clears its own path without halting or unfreezing the farmer.</param>
    /// <param name="level">Log level, one of the <see cref="Logger"/> level constants.</param>
    private void StopInternal(
        string logMessage,
        string? hudKey = null,
        int hudType = HUDMessage.error_type,
        bool restoreMovement = true,
        int level = Logger.LevelInfo)
    {
        IsWalking = false;
        _state = BotState.Idle;
        _mover.Stop(halt: restoreMovement);
        WateringAnimator.ResetFarmerState(_farmer, restoreMovement);

        if (hudKey != null)
            ShowMessage(hudKey, hudType);

        Logger.Log(logMessage, level);
    }

    /// <summary>
    /// Show a translated HUD banner message to the player.
    /// </summary>
    /// <param name="translationKey">The i18n key from default.json (e.g. "process.start").</param>
    /// <param name="type">HUD message type constant controlling the banner style/color.</param>
    private void ShowMessage(string translationKey, int type)
    {
        string text = _helper.Translation.Get(translationKey);
        Game1.addHUDMessage(new HUDMessage(text, type));
    }
}
