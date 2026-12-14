# WaterBot

Automates watering crops in Stardew Valley. Right-click a crop with a watering can (or press the configured start key) and the bot takes over: it waters all reachable crops and pet bowls, charging an upgraded can to water whole areas, refills the can at planned points, and stops when done or when any button is pressed.

**Author:** andyruwruw | **Version:** see `WaterBot/manifest.json` | **UniqueID:** `andyruwruw.WaterBot`
**Nexus:** 8167 | **SMAPI:** 4.0.0+ | **.NET 6.0**

---

## File Map

```
WaterBot/                               The mod (references the game, SMAPI, and WaterBot.Core)
├── ModEntry.cs                         Entry point, input handling, Harmony patch, PerScreen bots
├── ModConfig.cs                        Config class (13 properties), implements IBotOptions; Apply/Validate
├── ConfigMenu.cs                       GMCM registration (AddBool/AddNumber/AddKeybind helpers)
├── IGenericModConfigMenuApi.cs         Trimmed GMCM interface (4 methods)
├── WaterBot.csproj                     SDK-style, Pathoschild.Stardew.ModBuildConfig 4.1.1
├── manifest.json                       Mod metadata, the one source of the version
├── Framework/
│   ├── WateringBot.cs                  One farmer's IBotEnvironment: game reads and writes for BotController
│   ├── FarmerMover.cs                  FarmerPathController walking, polled for MoveStatus, stuck detection
│   ├── FarmerPathController.cs         PathFindController that passes through waypoints without a per-tile stop and holds the run or walk gait
│   ├── RouteOverlay.cs                 Draws a route: path line, stands, targets, refill stops
│   ├── WateringAnimator.cs             Charge pose, toolPower per use (and reset), speed-scaled watering/refill animation
│   ├── LocationTileGrid.cs             TileGridBase over a live location (collision + water queries); mover uses one per path
│   ├── TileGrid.cs                     LocationTileGrid plus the crop scan; the bot's planning grid for one run
│   ├── HoeDirtLookup.cs                Finds HoeDirt in ground or garden pots, applies CropWateringRule
│   └── PetBowlFinder.cs                Finds unwatered PetBowl buildings in a location
└── i18n/
    ├── default.json                    English, the source of every key (37 keys)
    └── de, es, fr, hu, it, ja, ko, pt, ru, tr, zh translations (process.* only; English fallback)

WaterBot.Core/                          Game-free code (no StardewValley or SMAPI references)
├── WaterBot.Core.csproj                net6.0; MonoGame pinned to the game's 3.8.0.1641, compile-only
└── Framework/
    ├── BotController.cs                The state machine: phases, states, safety stops, refills, skips
    ├── IBotEnvironment.cs              Game seam (IBotEnvironment), IBotOptions, MoveStatus, WorldSnapshot
    ├── WateringPlanner.cs              The whole plan pipeline (PlanRequest to RoutePlan)
    ├── Reachability.cs                 Flood fill from the farmer: reachable vs unreachable crops + distance table
    ├── CropGrouper.cs                  Proximity grouping (Chebyshev 2)
    ├── CoverStrategy.cs                Abstract cover; TapCover (CoverPlanner) and CheapestCover (best estimate of several)
    ├── CoverPlanner.cs                 Tap cover: fewest stands, greedy with a bucket queue over a 3x3 reach
    ├── ChargedCover.cs                 Charged cover: weighted lazy greedy over (stand, facing, level) uses, then redundancy removal
    ├── ChargeShapes.cs                 Tool.tilesAffected as data: offsets per level (0 to 5) and facing
    ├── CanProfile.cs                   Can's max level, Bottomless, Efficient, Farming level; water and stamina per use
    ├── UseTiming.cs                    Ticks per charge level and release, scaled by WateringSpeed; ticks per tile running or walking
    ├── UseCostModel.cs                 Ticks per use (time plus water as refill walking), estimate for a set of stops
    ├── StandOrderer.cs                 Row/column sweep vs nearest-neighbor, shortest wins
    ├── RoutePlanner.cs                 PlanSegment per group; OrderSegments (nearest entry + 2-opt)
    ├── PetBowlPlanner.cs               Bowl stand candidates; cheapest insertion into the route
    ├── RefillPlanner.cs                Refill stops placed around can capacity, counting water per use, splitting stands between uses
    ├── WaterSourceFinder.cs            Nearest water (FindNearest) and every reachable source (FindAll)
    ├── WalkDistances.cs                Cached walking distances (one flood per origin tile)
    ├── GridSearch.cs                   The one BFS (distances, parents, optional goal, straightest path)
    ├── Pathfinder.cs                   Path between two tiles, on GridSearch
    ├── ITileGrid.cs                    Tile query abstraction
    ├── TileGridBase.cs                 Abstract ITileGrid: cache, bounds, neighbors, Invalidate; subclasses implement Query
    ├── GridMath.cs                     Neighbor offset tables and Manhattan distance
    ├── CropWateringRule.cs             The one "does this tile need water" rule (trigger + scan + re-check)
    ├── Logger.cs                       Static log wrapper (SMAPI IMonitor in the mod)
    └── Models/
        ├── CropState.cs                Game-free snapshot of a dirt tile, input to CropWateringRule
        ├── TileInfo.cs                 Immutable tile data (x, y, flags as properties)
        ├── CropGroup.cs                Tile group with O(1) Contains
        ├── Facing.cs                   Up, Right, Down, Left with the game's FacingDirection values
        ├── Placement.cs                One can use: stand, aim, facing, level, planned tiles; Tap, Charged, Downgrade
        ├── RouteSegment.cs             A group's stops in order; Reversed() for walking it backwards
        ├── WaterSource.cs              Water tile + stand tile
        └── WateringAction.cs           Read-only stop: stand position + uses (Water or Refill); Targets, Water, Slice
```

Code in `WaterBot.Core` keeps the `WaterBot.Framework` namespace and is `internal`, exposed to `WaterBot` and `WaterBot.Tests` via `InternalsVisibleTo`. Anything that touches `StardewValley` or SMAPI types belongs in `WaterBot/`; Core reaches the game only through `IBotEnvironment`.

---

## Architecture

### Execution Flow

```
Right-click dry crop with watering can, or StartKey while holding it
  → ModEntry.OnButtonPressed()
    → WateringBot.Start(farmer) → BotController.Start()
      → Begin(): IBotEnvironment.Scan() (TileGrid.Load + PetBowlFinder), then WateringPlanner.Plan():
        1. Reachability.Analyze()            drop crops (and bowl stands) the farmer can't reach; HUD count if any
        2. CropGrouper.GroupByAdjacency()    proximity groups (UseSmallGrouping: one segment per cover stand instead)
        3. RoutePlanner.PlanSegment()        cover per group (TapCover, or CheapestCover of taps vs ChargedCover), StandOrderer sweep
        4. RoutePlanner.OrderSegments()      nearest entry (either end) + 2-opt, on WalkDistances
        5. PetBowlPlanner.InsertIntoRoute()  cheapest insertion
        6. RefillPlanner.InsertRefills()     planned refill stops (water per use), sources from WaterSourceFinder.FindAll()
      → each UpdateTicked: BotController.Update() does one step (at most one path search)
```

### State Machine (BotController)

Driven by `UpdateTicked` through `WateringBot`; all game state mutation on the main thread. The phase says what the bot is doing, the state says where it is in that work.

- Phases: **Route** (crops, bowls, planned refills), then **FinalRefill** (if `RefillOnFinish` and below `RefillIfLower`), then **Return** (if `ReturnToStart`), then finish
- **Idle** → `Start()` → **Advancing**
- **Advancing** → skip stops already watered by others → `StartPath` → **Walking** (or straight to arrival or failure)
- **Walking** → `MoveStatus.Arrived` → water stop: next use, lowered to the cheapest level for its still-dry targets; a tap goes to **WaitingForAnimation**, a charged use to **Charging**; refill stop or detour: **WaitingAfterRefill**
- **Charging** → one `ChargeTo` per `UseTiming.ChargeTicksPerLevel` ticks → at the use's level, release (`Use`) → **WaitingForAnimation**
- **Walking** → `MoveStatus.Failed` → invalidate the stand tile, next stop, **Advancing** (handled next tick)
- **WaitingForAnimation** → done → next live use, or next stop (**Advancing**)
- Can below the use's water cost → detour refill to the nearest water, then resume the same stop
- **WaitingAfterRefill** → done → **Advancing**, or replan (`RedoPathOnRefill`, Route phase only)
- Any state → button press → **Idle** (Stop)
- Any state → warp, tool change, or world unload → **Idle** (silent)
- Any state → event or menu → **Idle** (HUD message, movement left to the game)
- Any state → 1:50 AM → **Idle** (HUD message)
- Stamina minus the use's cost below `MinStaminaReserve` → **Idle** (exhausted)
- Refill that leaves the can empty, or no reachable water → **Idle** (no water)
- Every stop goes through `StopInternal`, which owns all cleanup
- `WateringBot.IsWalking` is derived: controller Walking and mover moving; read by the Harmony prefix

### Key Algorithms

| Algorithm | Class | Method |
|---|---|---|
| Targeted map scan | `TileGrid` | `Load()`: iterates terrainFeatures and IndoorPot objects, not all tiles |
| Reachability | `Reachability` | `Analyze()`: flood fill that stops once every candidate stand is reached, capped at 300 steps |
| Proximity grouping | `CropGrouper` | `GroupByAdjacency()`: iterative DFS, Chebyshev distance 2 |
| Greedy set cover (taps) | `CoverPlanner` | `Cover()`: exact counts in buckets, reading-order tie-break |
| Weighted set cover (charged) | `ChargedCover` | `Cover()`: Chvatal greedy on cost per new crop, lazy PriorityQueue, stand opening re-queues its uses, reverse delete, per-use downgrade |
| Cover choice | `CheapestCover` | `Cover()`: runs taps and charged, keeps the lower `UseCostModel.Estimate` |
| Stand order | `StandOrderer` | `Order()`: boustrophedon by rows or columns vs nearest-neighbor |
| Group order | `RoutePlanner` | `OrderSegments()`: nearest entry with segment reversal, then 2-opt |
| Bowl placement | `PetBowlPlanner` | `InsertIntoRoute()`: cheapest insertion, exact distances for the 12 best Manhattan slots |
| Refill placement | `RefillPlanner` | `InsertRefills()`: least detour over the last quarter-can of uses and every source |
| Shared BFS | `GridSearch` | `Run()`: distances + parents + optional goal; `PathTo` prefers straight runs |
| Walking distances | `WalkDistances` | `Between()`: one cached flood per origin, reverse lookups reuse floods |

---

## Configuration

| Option | Type | Default | Effect |
|---|---|---|---|
| `UseSmallGrouping` | bool | false | One group per cover stand (route orders stands farm-wide) instead of proximity groups |
| `RefillOnFinish` | bool | false | Top up the can after the route |
| `RefillIfLower` | int | 95 | Only top up if water is below this percentage (clamped 0 to 100) |
| `RedoPathOnRefill` | bool | false | Replan the whole route after each refill instead of resuming |
| `WaterPetBowl` | bool | true | Fill unwatered pet bowls, inserted where cheapest |
| `ReturnToStart` | bool | false | Walk back to the starting tile once done; the route is planned as a loop |
| `StartKey` | KeybindList | unbound | Start without clicking a crop (watering can held, player free) |
| `PreviewKey` | KeybindList | unbound | Show or hide the route overlay; while idle it previews a plan from the farmer's tile |
| `MinStaminaReserve` | int | 2 | Stop before a use that would leave stamina below this (clamped to 0 or more) |
| `UseChargedWatering` | bool | true | Charge an upgraded can to water lines and areas |
| `MaxChargeLevel` | int | 5 | Cap on charge level, below the can's own (clamped 0 to 5) |
| `WateringSpeed` | int | 100 | Charging and watering animation speed in percent of vanilla (clamped 100 to 1000); walking unchanged |
| `RunWhileWatering` | bool | true | Run between stops; planning uses 13 ticks per tile running, 31 walking |

`ModConfig.Validate()` runs after `ReadConfig` and before every GMCM save.

---

## SMAPI Integration Points

| Hook | Where | What it does |
|---|---|---|
| `Input.ButtonPressed` | ModEntry | `PreviewKey` toggles the overlay; start (action button on a dry crop, or `StartKey`) or stop (any other button while active) |
| `Display.RenderedWorld` | ModEntry → current screen's WateringBot → RouteOverlay | Draws the remaining route while running, or the preview plan while idle |
| `GameLoop.GameLaunched` | ModEntry → ConfigMenu | Sets up GMCM config menu |
| `GameLoop.UpdateTicked` | ModEntry → current screen's WateringBot | Tick-based state machine driver (main thread) |
| `Player.Warped` | ModEntry → current screen's WateringBot | Safety stop on location change (local player only) |
| `PathFindController` | FarmerPathController | Walks the farmer along the BFS waypoints; arrival via `endBehaviorFunction`; `moveCharacter` overridden so intermediate waypoints are popped without the base one-frame stop |
| Harmony prefix on `FarmerSprite.StopAnimation` | ModEntry | Keeps the walk animation running while a bot walks its farmer |
| `HUDMessage` | WateringBot | Status banners (start, stop, exhausted, no water, unreachable, nothing to water, rain, done) |

---

## Testing Requirements

- **Always write unit tests** for new or modified logic. Target **90% code coverage** on all algorithm and model classes.
- **Always run tests** before considering any change complete: `dotnet test WaterBot.sln`
- Test project: `WaterBot.Tests/`: xUnit, targets net8.0 with `RollForward=Major`, references only `WaterBot.Core` (never the mod project, so CI builds without a game install).
- Use `MockTileGrid` (from a `char[,]` or `FromRows`) to test algorithms without game dependencies. End-to-end planning uses `Planning/FarmFixtures` with `RouteSimulator`; state machine tests use `Bot/FakeBotEnvironment`.
- Planner changes must not regress the baseline in `PlanningScenarioTests` (stands and path tiles per fixture), and `ChargedPlanningTests` must stay green: every charged plan no slower in ticks (`RouteMetrics.Ticks`) than the tap plan.
- Logger is decoupled from SMAPI at the type level (uses `Action<string, int>` delegate) so algorithms can run in tests without loading game assemblies.
- If adding a new algorithm class, put it in `WaterBot.Core` and make it depend on `ITileGrid` (not `TileGrid`) so it's testable. New grids extend `TileGridBase`; new searches go through `GridSearch`; new game access goes through `IBotEnvironment`.

---

## Coordinate Convention

All code uses standard **(x = column, y = row)** matching the game's APIs:
- `Point(x, y)`, `Vector2(x, y)`, `Rectangle(x, y, w, h)`
- `TilePoint.X` = column, `TilePoint.Y` = row
- `isCollidingPosition(Rectangle(x*64, y*64, ...))`
- `CanRefillWateringCanOnTile(x, y)`

No coordinate swapping anywhere.
