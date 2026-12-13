# WaterBot

Automates watering crops in Stardew Valley. Right-click a crop with a watering can → the bot takes over, waters all reachable crops, refills the can as needed, and stops when done or when any button is pressed.

**Author:** andyruwruw | **Version:** 1.4.1 | **UniqueID:** `andyruwruw.WaterBot`
**Nexus:** 8167 | **SMAPI:** 4.0.0+ | **.NET 6.0**

---

## File Map

```
WaterBot/                               The mod (references the game, SMAPI, and WaterBot.Core)
├── ModEntry.cs                         Entry point, input handling, GMCM config menu
├── ModConfig.cs                        Config class (6 properties)
├── IGenericModConfigMenuApi.cs         Trimmed GMCM interface (3 methods)
├── WaterBot.csproj                     SDK-style, Pathoschild.Stardew.ModBuildConfig 4.1.1
├── manifest.json                       Mod metadata
├── Framework/
│   ├── WateringBot.cs                  State machine, tick-based scheduling, safety guards
│   ├── FarmerMover.cs                  Waypoint-following movement via setMoving() (replaces PathFindController)
│   ├── WateringAnimator.cs             Watering/refill animation encapsulation
│   ├── LocationTileGrid.cs             TileGridBase over a live location (collision + water queries); mover uses one per path
│   ├── TileGrid.cs                     LocationTileGrid plus the crop scan; the bot's planning grid for one run
│   ├── HoeDirtLookup.cs                Finds HoeDirt in ground or garden pots, applies CropWateringRule
│   └── PetBowlFinder.cs                Finds unwatered PetBowl buildings in a location
└── i18n/
    ├── default.json                    English (16 keys)
    └── de, es, fr, hu, it, ja, ko, pt, ru, tr, zh translations

WaterBot.Core/                          Game-free algorithms (no StardewValley or SMAPI references)
├── WaterBot.Core.csproj                net6.0; MonoGame pinned to the game's 3.8.0.1641, compile-only
└── Framework/
    ├── ITileGrid.cs                    Tile query abstraction
    ├── TileGridBase.cs                 Abstract ITileGrid: cache, bounds, neighbors; subclasses implement Query
    ├── GridMath.cs                     Neighbor offset tables and Manhattan distance
    ├── GridSearch.cs                   The one BFS (distances, parents, optional goal); everything searches through it
    ├── Pathfinder.cs                   Path between two tiles, on GridSearch
    ├── CropGrouper.cs                  Adjacency DFS grouping + greedy set cover
    ├── RoutePlanner.cs                 Manhattan nearest-neighbor TSP + within-group fill paths
    ├── WaterSourceFinder.cs            Nearest water source, on GridSearch
    ├── PetBowlPlanner.cs               Standing position selection for pet bowls
    ├── CropWateringRule.cs             The one "does this tile need water" rule (trigger + scan + re-check)
    ├── Logger.cs                       Static log wrapper (SMAPI IMonitor in the mod)
    └── Models/
        ├── CropState.cs                Game-free snapshot of a dirt tile, input to CropWateringRule
        ├── TileInfo.cs                 Immutable tile data (x, y, flags as properties)
        ├── CropGroup.cs                Tile group with O(1) Contains, precomputed centroid
        └── WateringAction.cs           Stand position + target queue with nullable dequeue
```

Code in `WaterBot.Core` keeps the `WaterBot.Framework` namespace and is `internal`, exposed to `WaterBot` and `WaterBot.Tests` via `InternalsVisibleTo`. Anything that touches `StardewValley` or SMAPI types belongs in `WaterBot/`.

---

## Architecture

### Execution Flow

```
Right-click crop with watering can
  → ModEntry.OnButtonPressed()
    → IsPlayerWateringCrop() validates trigger
      → WateringBot.Start()
        1. TileGrid.Load()              — scan ground and garden pots for crops (HoeDirtLookup) + neighbors
        2. CropGrouper.GroupBy*()       — cluster adjacent crops (DFS or set cover)
        3. RoutePlanner.OrderGroups()   — greedy nearest-neighbor by Manhattan distance
        4. RoutePlanner.PlanWateringPath() — DFS within first group → WateringAction list
        5. Check water level            — refill via WaterSourceFinder if empty
        6. PathFindController           — walk to first WateringAction
          → OnArrived() callback
            → ProcessCurrentAction()
              - WateringAnimator.AnimateWatering() + tick delay
              - dequeue next target or advance to next action/group
              - repeat until all groups done → end
```

### State Machine (WateringBot)

Driven by `UpdateTicked` — all game state mutation on the main thread.

- **Idle** → `Start()` → **Walking** (PathFindController to first action)
- **Walking** → arrival callback → **Watering** (dequeue targets)
- **Watering** → animate → **WaitingForAnimation** (tick countdown)
- **WaitingForAnimation** → ticks elapsed → **Watering** (next target)
- **Watering** → empty can → **Refilling** (BFS + walk to water)
- **Refilling** → arrival → **WaitingAfterRefill** (refill animation)
- **WaitingAfterRefill** → done → **Walking** (resume or recalculate)
- Any state → button press → **Idle** (Stop)
- Any state → warp/tool change/world unload → **Idle** (silent)
- Any state → event or menu → **Idle** (HUD message, movement left to the game)
- Any state → 1:50 AM → **Idle** (HUD message)
- Any state → stamina ≤ 2 → **Idle** (exhausted)
- Refill that leaves the can empty → **Idle** (no water)
- Every stop goes through `StopInternal`, which owns all cleanup

### Key Algorithms

| Algorithm | Class | Method |
|---|---|---|
| Targeted map scan | `TileGrid` | `Load()` — iterates terrainFeatures and IndoorPot objects, not all tiles |
| Iterative DFS grouping | `CropGrouper` | `GroupByAdjacency()` — all 4 directions, explicit stack |
| Greedy set cover | `CropGrouper` | `GroupByMinimalCover()` — pick best standing position per round |
| Nearest-neighbor TSP | `RoutePlanner` | `OrderGroups()` — Manhattan distance, no custom A* |
| Within-group fill | `RoutePlanner` | `PlanWateringPath()` — iterative DFS with standing selection |
| Shared BFS | `GridSearch` | `Run()` — distances + parents + optional early-exit goal; visited on enqueue |
| BFS refill search | `WaterSourceFinder` | `FindNearest()`, `GridSearch` with a water goal, nullable return |

---

## Configuration

| Option | Type | Default | Effect |
|---|---|---|---|
| `UseSmallGrouping` | bool | false | Use greedy set cover instead of adjacency DFS grouping |
| `RefillOnFinish` | bool | false | Auto-refill watering can after completing all crops |
| `RefillIfLower` | int | 95 | Only refill if water remaining below this percentage (0–100) |
| `RedoPathOnRefill` | bool | false | Recalculate full route after refilling vs resume current path |
| `WaterPetBowl` | bool | true | Also fill unwatered pet bowls after the crops |
| `ReturnToStart` | bool | false | Walk back to the starting tile once everything is done |

---

## SMAPI Integration Points

| Hook | Where | What it does |
|---|---|---|
| `Input.ButtonPressed` | ModEntry | Start (action button on crop) or stop (any button while active) |
| `GameLoop.GameLaunched` | ModEntry | Sets up GMCM config menu |
| `GameLoop.UpdateTicked` | ModEntry → current screen's WateringBot | Tick-based state machine driver (main thread) |
| `Player.Warped` | ModEntry → current screen's WateringBot | Safety stop on location change (local player only) |
| `Farmer.setMoving(byte)` | FarmerMover | Simulated input for smooth player movement (replaces PathFindController) |
| `HUDMessage` | WateringBot | Status banners (start, stop, exhausted, no water, done) |

---

## Testing Requirements

- **Always write unit tests** for new or modified logic. Target **90% code coverage** on all algorithm and model classes.
- **Always run tests** before considering any change complete: `dotnet test WaterBot.sln`
- Test project: `WaterBot.Tests/` — xUnit, targets net8.0 with `RollForward=Major`, references only `WaterBot.Core` (never the mod project, so CI builds without a game install).
- Use `MockTileGrid` (builds from a `char[,]` grid) to test algorithms without game dependencies.
- Logger is decoupled from SMAPI at the type level (uses `Action<string, int>` delegate) so algorithms can run in tests without loading game assemblies.
- If adding a new algorithm class, put it in `WaterBot.Core` and make it depend on `ITileGrid` (not `TileGrid`) so it's testable. New grids extend `TileGridBase`; new searches go through `GridSearch`.

---

## Coordinate Convention

All code uses standard **(x = column, y = row)** matching the game's APIs:
- `Point(x, y)`, `Vector2(x, y)`, `Rectangle(x, y, w, h)`
- `TilePoint.X` = column, `TilePoint.Y` = row
- `isCollidingPosition(Rectangle(x*64, y*64, ...))` 
- `CanRefillWateringCanOnTile(x, y)`

No coordinate swapping anywhere.
