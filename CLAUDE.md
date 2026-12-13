# WaterBot

Automates watering crops in Stardew Valley. Right-click a crop with a watering can (or press the configured start key) and the bot takes over: it waters all reachable crops and pet bowls, refills the can at planned points, and stops when done or when any button is pressed.

**Author:** andyruwruw | **Version:** see `WaterBot/manifest.json` | **UniqueID:** `andyruwruw.WaterBot`
**Nexus:** 8167 | **SMAPI:** 4.0.0+ | **.NET 6.0**

---

## File Map

```
WaterBot/                               The mod (references the game, SMAPI, and WaterBot.Core)
├── ModEntry.cs                         Entry point, input handling, Harmony patch, PerScreen bots
├── ModConfig.cs                        Config class (8 properties), implements IBotOptions; Apply/Validate
├── ConfigMenu.cs                       GMCM registration (AddBool/AddNumber/AddKeybind helpers)
├── IGenericModConfigMenuApi.cs         Trimmed GMCM interface (4 methods)
├── WaterBot.csproj                     SDK-style, Pathoschild.Stardew.ModBuildConfig 4.1.1
├── manifest.json                       Mod metadata, the one source of the version
├── Framework/
│   ├── WateringBot.cs                  One farmer's IBotEnvironment: game reads and writes for BotController
│   ├── FarmerMover.cs                  PathFindController walking, polled for MoveStatus, stuck detection
│   ├── WateringAnimator.cs             Watering/refill animation encapsulation
│   ├── LocationTileGrid.cs             TileGridBase over a live location (collision + water queries); mover uses one per path
│   ├── TileGrid.cs                     LocationTileGrid plus the crop scan; the bot's planning grid for one run
│   ├── HoeDirtLookup.cs                Finds HoeDirt in ground or garden pots, applies CropWateringRule
│   └── PetBowlFinder.cs                Finds unwatered PetBowl buildings in a location
└── i18n/
    ├── default.json                    English, the source of every key (25 keys)
    └── de, es, fr, hu, it, ja, ko, pt, ru, tr, zh translations (process.* only; English fallback)

WaterBot.Core/                          Game-free code (no StardewValley or SMAPI references)
├── WaterBot.Core.csproj                net6.0; MonoGame pinned to the game's 3.8.0.1641, compile-only
└── Framework/
    ├── BotController.cs                The state machine: phases, states, safety stops, refills, skips
    ├── IBotEnvironment.cs              Game seam (IBotEnvironment), IBotOptions, MoveStatus, WorldSnapshot
    ├── WateringPlanner.cs              The whole plan pipeline (PlanRequest to RoutePlan)
    ├── Reachability.cs                 Flood fill from the farmer: reachable vs unreachable crops + distance table
    ├── CropGrouper.cs                  Proximity grouping (Chebyshev 2) or one group per cover stand
    ├── CoverPlanner.cs                 Greedy stand cover with a bucket queue; reach is pluggable (DefaultReach = 3x3)
    ├── StandOrderer.cs                 Row/column sweep vs nearest-neighbor, shortest wins
    ├── RoutePlanner.cs                 PlanSegment per group; OrderSegments (nearest entry + 2-opt)
    ├── PetBowlPlanner.cs               Bowl stand candidates; cheapest insertion into the route
    ├── RefillPlanner.cs                Refill stops placed around can capacity, splitting stands if needed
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
        ├── CropGroup.cs                Tile group with O(1) Contains, optional pre-chosen stand
        ├── RouteSegment.cs             A group's stops in order; Reversed() for walking it backwards
        ├── WaterSource.cs              Water tile + stand tile
        └── WateringAction.cs           Read-only stop: stand position + target list (Water or Refill)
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
        2. CropGrouper.GroupBy*()            proximity groups, or one group per cover stand
        3. RoutePlanner.PlanSegment()        CoverPlanner stands per group, StandOrderer sweep
        4. RoutePlanner.OrderSegments()      nearest entry (either end) + 2-opt, on WalkDistances
        5. PetBowlPlanner.InsertIntoRoute()  cheapest insertion
        6. RefillPlanner.InsertRefills()     planned refill stops, sources from WaterSourceFinder.FindAll()
      → each UpdateTicked: BotController.Update() does one step (at most one path search)
```

### State Machine (BotController)

Driven by `UpdateTicked` through `WateringBot`; all game state mutation on the main thread. The phase says what the bot is doing, the state says where it is in that work.

- Phases: **Route** (crops, bowls, planned refills), then **FinalRefill** (if `RefillOnFinish` and below `RefillIfLower`), then **Return** (if `ReturnToStart`), then finish
- **Idle** → `Start()` → **Advancing**
- **Advancing** → skip stops already watered by others → `StartPath` → **Walking** (or straight to arrival or failure)
- **Walking** → `MoveStatus.Arrived` → water stop: **WaitingForAnimation**; refill stop or detour: **WaitingAfterRefill**
- **Walking** → `MoveStatus.Failed` → invalidate the stand tile, next stop, **Advancing** (handled next tick)
- **WaitingForAnimation** → done → next live target, or next stop (**Advancing**)
- Can empty before a target → detour refill to the nearest water, then resume the same stop
- **WaitingAfterRefill** → done → **Advancing**, or replan (`RedoPathOnRefill`, Route phase only)
- Any state → button press → **Idle** (Stop)
- Any state → warp, tool change, or world unload → **Idle** (silent)
- Any state → event or menu → **Idle** (HUD message, movement left to the game)
- Any state → 1:50 AM → **Idle** (HUD message)
- Stamina ≤ `MinStaminaReserve` before a target → **Idle** (exhausted)
- Refill that leaves the can empty, or no reachable water → **Idle** (no water)
- Every stop goes through `StopInternal`, which owns all cleanup
- `WateringBot.IsWalking` is derived: controller Walking and mover moving; read by the Harmony prefix

### Key Algorithms

| Algorithm | Class | Method |
|---|---|---|
| Targeted map scan | `TileGrid` | `Load()`: iterates terrainFeatures and IndoorPot objects, not all tiles |
| Reachability | `Reachability` | `Analyze()`: flood fill that stops once every candidate stand is reached, capped at 300 steps |
| Proximity grouping | `CropGrouper` | `GroupByAdjacency()`: iterative DFS, Chebyshev distance 2 |
| Greedy set cover | `CoverPlanner` | `Cover()`: exact counts in buckets, reading-order tie-break, shared by both modes |
| Stand order | `StandOrderer` | `Order()`: boustrophedon by rows or columns vs nearest-neighbor |
| Group order | `RoutePlanner` | `OrderSegments()`: nearest entry with segment reversal, then 2-opt |
| Bowl placement | `PetBowlPlanner` | `InsertIntoRoute()`: cheapest insertion, exact distances for the 12 best Manhattan slots |
| Refill placement | `RefillPlanner` | `InsertRefills()`: least detour over the last quarter-can of targets and every source |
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
| `MinStaminaReserve` | int | 2 | Stop when stamina falls to this value (clamped to 0 or more) |

`ModConfig.Validate()` runs after `ReadConfig` and before every GMCM save.

---

## SMAPI Integration Points

| Hook | Where | What it does |
|---|---|---|
| `Input.ButtonPressed` | ModEntry | Start (action button on a dry crop, or `StartKey`) or stop (any button while active) |
| `GameLoop.GameLaunched` | ModEntry → ConfigMenu | Sets up GMCM config menu |
| `GameLoop.UpdateTicked` | ModEntry → current screen's WateringBot | Tick-based state machine driver (main thread) |
| `Player.Warped` | ModEntry → current screen's WateringBot | Safety stop on location change (local player only) |
| `PathFindController` | FarmerMover | Walks the farmer along the BFS waypoints; arrival via `endBehaviorFunction` |
| Harmony prefix on `FarmerSprite.StopAnimation` | ModEntry | Keeps the walk animation running while a bot walks its farmer |
| `HUDMessage` | WateringBot | Status banners (start, stop, exhausted, no water, unreachable, done) |

---

## Testing Requirements

- **Always write unit tests** for new or modified logic. Target **90% code coverage** on all algorithm and model classes.
- **Always run tests** before considering any change complete: `dotnet test WaterBot.sln`
- Test project: `WaterBot.Tests/`: xUnit, targets net8.0 with `RollForward=Major`, references only `WaterBot.Core` (never the mod project, so CI builds without a game install).
- Use `MockTileGrid` (from a `char[,]` or `FromRows`) to test algorithms without game dependencies. End-to-end planning uses `Planning/FarmFixtures` with `RouteSimulator`; state machine tests use `Bot/FakeBotEnvironment`.
- Planner changes must not regress the baseline in `PlanningScenarioTests` (stands and path tiles per fixture).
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
