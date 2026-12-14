# Development

## Building

```bash
dotnet build WaterBot.sln
```

## Running Tests

The project includes a unit test suite covering all algorithms (grouping, routing, pathfinding) and model classes. Tests use xUnit and reference only `WaterBot.Core`, so they build and run without a game install (this is what CI does).

```bash
# Run all tests
dotnet test WaterBot.sln

# Run with verbose output
dotnet test WaterBot.sln --verbosity normal

# Run a specific test class
dotnet test WaterBot.sln --filter "FullyQualifiedName~CropGrouperTests"

# Run a specific test
dotnet test WaterBot.sln --filter "FullyQualifiedName~Adjacency_LShape_OneGroup"
```

Tests cover:
- **Models**: TileInfo equality/hashing, CropGroup contains, WateringAction targets, water, and slicing, Placement aim, facing, and downgrade
- **Grid and search**: TileGridBase caching and bounds, GridSearch distances, goals, and straight paths, Pathfinder, Reachability, WalkDistances
- **Planning**: CoverPlanner and StandOrderer, ChargedCover and CheapestCover, ChargeShapes (every level and facing), CanProfile and UseTiming costs, CropGrouper, RoutePlanner segment ordering and 2-opt, PetBowlPlanner insertion, RefillPlanner (per-use water), WaterSourceFinder
- **End to end** (`Planning/PlanningScenarioTests`): ASCII farm fixtures planned by `WateringPlanner` and walked by `RouteSimulator`, asserting every reachable crop is watered once and recording stands, path tiles, refills, and planning time against the pre-1.5 baseline stored in the test
- **Charged planning** (`Planning/ChargedPlanningTests`): every fixture (plus `beds` and `sprinkler-gaps`) at every can level, asserting each charged plan waters every crop once and is never slower in ticks than the tap plan
- **State machine** (`Bot/BotControllerTests`): `BotController` driven by `FakeBotEnvironment`, covering refills, path failures, finish order, exhaustion, every interrupt, charging time per level and speed, and lowering a use whose crops were watered by someone else
- **Translations**: every locale's keys are a subset of `default.json`

When changing a planner, run the scenario tests with `--logger "console;verbosity=detailed"` to see the metrics for every fixture next to the baseline.

## Translations

`WaterBot/i18n/default.json` is the source of every key. The other locales translate the `process.*` messages only; SMAPI falls back to `default.json` for anything a locale doesn't have, so the config menu labels show in English. That is intended: add config translations when a translator volunteers, not machine translations. `TranslationTests` fails if a locale has a key that `default.json` doesn't.

## Smoketest

Functional smoke test checklist (manual, requires running the game):

- Start game, load save with crops
- Right-click crop with watering can → bot starts, waters all crops
- Press any button during watering → bot stops immediately
- Bot auto-refills at water source when can is empty
- Bot stops when stamina is low
- Warp during bot operation → bot stops safely
- Switch tool during bot operation → bot stops safely
- Test with `UseSmallGrouping = true`
- Test with `RefillOnFinish = true`
- Test with `RedoPathOnRefill = true`
- Test in greenhouse (non-farm location)
- Garden pots with dry crops are watered
- Pet bowl gets filled (sprite shows water) and is visited where it is cheapest, not always last
- `ReturnToStart = true`: farmer walks back to the start tile, also after a `RefillOnFinish` refill
- Bind `StartKey`, press it holding the watering can: bot starts without clicking a crop
- Fence off some crops: "N Crops Out of Reach" message, bot never walks toward them
- Open a menu, or trigger an event, mid-run: bot stops and leaves the farmer to the game
- Run past 1:50 AM: bot stops with a message
- Large farm needing several cans: refills happen at planned points, not only when the can is empty
- Split-screen: each player can run their own bot at the same time
- Walking: smooth walk cycle with no hitch on each tile, including around corners, and the farmer still stops on the stand tile
- `RunWhileWatering`: on, the farmer runs with the running animation; off, walks with the walking animation; time a straight 10-tile walk (expect about 130 and 310 ticks)
- Preview key: idle with a can, draws the plan; press again hides it; while running, the drawn stops shrink as they're done; warping clears it
- Rainy day outdoors with the start key: "The Rain Has Watered Everything"; dry greenhouse on a rainy day still waters
- Charge a can by hand, release, then start the bot: every use waters one tile and costs 1 water (no leftover charge)
- Copper, steel, gold, iridium can: the bot charges (sound, glow) and waters lines and areas from the paths; check each shape in all four facings
- Iridium with Reaching: 5x5 uses
- `WateringSpeed = 200`: charging and the watering animation take half as long, walking speed unchanged
- `UseChargedWatering = false` or `MaxChargeLevel = 0`: single taps only
- A charged use with 1 water left: does it water the whole shape? (the planner never relies on it)
- Disable FastAnimations and AutoWateringCan before checking timing