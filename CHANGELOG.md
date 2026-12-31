# v1.5.0

🚀 New Feature

- Fills pet bowls, slotted into the route where they add the least walking.
- Optionally walks you back to where you started.
- Waters crops in garden pots.
- Start key option to start the bot without clicking a crop.
- Stamina reserve option.
- Split-screen support: each player gets their own bot.
- Crops you can't reach are skipped, and the bot tells you how many.
- Charged watering: with an upgraded can, the bot charges it and waters lines and areas (up to 3x6, or 5x5 with Reaching), cutting water, stamina, refills, and time.
- Watering speed option: speed up charging and the watering animation without changing walking speed.
- Run between stops (on by default), with routes planned for running or walking pace.
- Preview key: show the planned route on the map before starting, or the stops still ahead while watering.
- A message when there is nothing to water, saying when the rain already did it.

⚡ Improvement

- Fewer stops: one greedy cover picks where to stand, and crops within two tiles share a group.
- Shorter walks: real walking distances, groups entered from the nearer end, and a 2-opt pass over the route.
- Refills are planned up front at the cheapest point, using the water closest to the work.
- Straighter paths between stops.

🐛 Bug Fix

- Already watered crops no longer start the bot.
- Stops cleanly for events, menus, and late at night.
- Stops instead of looping when a refill doesn't fill the can.
- A charge left on the can from watering by hand no longer makes the bot water charged shapes.
- The farmer walks smoothly instead of pausing and restarting the walk animation on every tile.

# v1.4.0

🚀 New Feature

- Config options and a minimal cover grouping mode.

🐛 Bug Fix

- Performance improvements and a fix for the bot getting stuck.

# v1.3.0

🐛 Bug Fix

- Fixed jittery player movements.
- Fixed water animation to be more reliable.
- Fixed threading violation, fixing race condition that would lead to missed waterings, animation glitches and crashes.
- Fixed collection mutations during iteration during group pathing.
- Fixed potential memory overflow during DFS.
- Fixed pathfinding failure handling.
- STuck detection added.
- Focused search on terrainFeatures versus every tile.
- Protected against location change and tool change.
- Generally cleaned up the repository (wrote this so long ago)
- Added unit tests for reliability.

# v1.2.1

🐛 Bug Fix

- Fixed bug when trying to water after all crops are already watered.

# v1.2.0

🚀 New Feature

- Translations for different languages added.

🐛 Bug Fix

- Fixed bug when calculating best path through groups

# v1.1.1

🚀 New Feature

- Bot now works on any location (Greenhouse included).
- Any action button set in options now works, not just right-click.

🐛 Bug Fix

- Fixed bug where groups of only unwalkable crops broke the bot.

💅 Polish

- If all crops are grouped, skips TSP algorithm.

# v1.1.0

🚀 New Feature

- Doesn't start bot when harvesting plants and accidentally holding Watering Can.
- Doesn't water crops that are ready to harvest, unless they are crops that regrow after harvest.
- Refills water instantly if needed, instead of walking to the first group at the start.
- Update keys linked to Nexus and Github.

🐛 Bug Fix

- Works with all Watering Can upgrades.
- Correctly finds standing place next to refillable tile.
- Finding the nearest refillable tile should and take less memory.
- Checks for accidental empty groupings.
- Now exits task if now suitable refill tile is reachable.

💅 Polish

- Removal of unnecessary imports.
- Provided console feedback on major events.

# v1.0.0

🚀 New Feature

- Waters your crops upon right-clicking a crop.
- Refills Watering Can when nessisary.
