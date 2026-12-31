 <p align="center">
  <img src="https://raw.githubusercontent.com/andyruwruw/stardew-valley-water-bot/main/documentation/cover-image.gif">
 </p>
 
 <p align="center">
  <a href="https://www.nexusmods.com/stardewvalley/mods/8167">Download on Nexus</a>
  ·
  <a href="https://github.com/andyruwruw/stardew-valley-water-bot/issues/new/choose">Submit an Issue</a>
  ·
  <a href="https://www.youtube.com/watch?v=_8lDC51DbRs&feature=youtu.be">Youtube Video</a>
</p>
 
 <p align="center">
  For my fellow lazy farmers without sprinklers
 </p>

# WaterBot

**WaterBot** is a [Stardew Valley](https://www.stardewvalley.net/) mod that helps you water your crops while staying as vanilla as possible.

Unlike other mods, watering your crops will still cost you the same amount of time and energy as if you had done it yourself, just a little less tedious.

When you **right-click** a not fully grown plant with your **Watering Can**, the bot will take control of your character, **watering all your crops** and **refilling the water** can at the nearest water source whenever necessary.

With an **upgraded can**, the bot charges it to water whole lines and areas at once, just like you would.

You can also bind a **start key** in the config to start the bot without clicking a crop. It fills **pet bowls** along the way and can **walk you back** to where you started.

**Press any button** at any point to stop the bot. The bot will automatically stop if you have low stamina.

# Contents

- [Install](#install)
- [How to Use](#how-to-use)
- [Configuration](#configuration)
- [Implementation](#implementation)
  1. [Trigger](#1-trigger)
  2. [Loading the Player's Farm](#2-loading-the-players-farm)
  3. [Find Grouped Crops](#3-find-grouped-crops)
  4. [Where to Stand](#4-where-to-stand)
  5. [The Traveling Water Man](#5-the-traveling-water-man)
  6. [Pet Bowls](#6-pet-bowls)
  7. [Out of Water!](#7-out-of-water)

# Install

1. Install the latest version of [SMAPI](https://smapi.io/).
2. Download this mod and unzip the contents.
3. Place the mod in your Mods folder.
4. Run the game using SMAPI.

# How to Use

Good morning!

Time to water your crops.

Pull out your **Watering Can**, and **right-click** on any of your beautiful crops as if you were watering them.

By a miracle of love for your budding crops, you're carried away into watering the rest of them without pushing so much as a button.

You automatically get more water to refill your watering can from instinct, still in a lucid state.

Snap out of it early by pressing any button.

Want to see what you're in for? Bind the **Preview key** in the config menu and press it with your watering can out: the route is drawn on the map, with where you'll stand, the tiles each use waters, and where you'll refill. Press it while watering to watch the stops still ahead.

You run between stops by default. Prefer a stroll? Turn off **Run between stops**, and the route is planned for walking pace (which favors bigger charged shapes, since every step costs more).

Don't worry, you won't knock yourself out from watering, you will stop before you run out of stamina

# Configuration

Change these in game with [Generic Mod Config Menu](https://www.nexusmods.com/stardewvalley/mods/5098), or in `config.json` after running the game once.

| Option | Default | What it does |
|---|---|---|
| Use small grouping | Off | Plan each standing spot on its own instead of field by field. Can be shorter on scattered crops. |
| Refill on finish | Off | Top up the watering can after finishing. |
| Refill if lower | 95 | Only top up if the can is below this percentage. |
| Redo path on refill | Off | Plan the route again after every refill instead of resuming it. |
| Water pet bowl | On | Fill empty pet bowls along the way. |
| Return to start | Off | Walk back to where you started once done. |
| Start key | Unbound | Start without right-clicking a crop (hold the watering can). |
| Preview key | Unbound | Show or hide the planned route on the map. |
| Stamina reserve | 2 | Stop before a use would leave your stamina below this. |
| Charged watering | On | Charge an upgraded can to water whole areas at once. |
| Max charge level | 5 | Highest charge level to use, up to what your can allows. |
| Watering speed | 100% | Speed of charging and the watering animation, up to 1000%. Walking speed never changes. |
| Run between stops | On | Run instead of walk between stops. |

# Implementation

### 1. Trigger

To begin the mod listens for whenever the player `right-clicks`. If the player is clicking a crop with their watering can, the bot starts.

### 2. Loading the Player's Farm

The bot finds every crop that needs water, in the ground and in garden pots, and marks the tiles around them:

| Trait     | Description                                         |
|-----------|-----------------------------------------------------|
| Waterable | Does the tile need to be watered                    |
| Block     | Does the tile allow the player to walk on top of it |
| Water     | Can the player refill the Watering Can here         |

Other tiles are only looked at when a search reaches them. A flood fill from the player then sets aside any crop the player can't reach, and the bot tells you how many.

<img src="https://raw.githubusercontent.com/andyruwruw/stardew-valley-water-bot/main/documentation/implementation/load_map.gif">

For the image above, the tiles are colors accordingly:

| Color      | Waterable | Block | Water |
|------------|-----------|-------|-------|
| Green      | True      | False | False |
| Dark Green | True      | True  | False |
| Turquoise  | False     | True  | True  |
| Dark Blue  | False     | False | True  |
| Red        | False     | True  | False |

### 3. Find Grouped Crops

Crops are grouped with depth-first search. Two crops belong to the same group when they are within two tiles of each other, since one spot between them can water both.

<img src="https://raw.githubusercontent.com/andyruwruw/stardew-valley-water-bot/main/documentation/implementation/find_groups.gif">

### 4. Where to Stand

From any spot you can water the tile you stand on and all 8 around it. Inside each group, the bot picks spots greedily: always the spot that reaches the most crops not yet covered. A 3x3 block needs one spot; a 3x6 block needs two.

The spots are then walked in rows, alternating direction like mowing a lawn, unless a nearest-neighbor walk is shorter for an odd-shaped group.

If a crop cannot be stood on (trellis crops, garden pots), it is simply watered from a neighboring spot.

With an upgraded can, the bot charges it like you would: a copper can waters a line of 3, steel a line of 5, gold a 3x3, iridium a 3 by 6 area, and the Reaching enchantment a 5x5, always starting at the tile in front of you. Every way of using the can from every spot becomes a candidate with a cost in time (charging, the watering animation, and the refill trips its water will need), and the bot repeatedly takes the use that waters new crops for the least time each. A 3-wide bed between paths gets watered 18 tiles at a time from the path. If charging doesn't pay for a field (scattered crops, say), the bot plans it with single taps instead.

<img src="https://raw.githubusercontent.com/andyruwruw/stardew-valley-water-bot/main/documentation/implementation/fill_group.gif">

### 5. The Traveling Water Man

We need a short walk through all the groups, starting at the player's current position.

Distances are real walking distances around fences and ponds, not straight lines.

<img src="https://raw.githubusercontent.com/andyruwruw/stardew-valley-water-bot/main/documentation/implementation/cost_matrix.gif">

The bot builds a greedy route first, entering each group from whichever end is closer, then improves it with 2-opt: it keeps reversing runs of groups while that makes the walk shorter.

### 6. Pet Bowls

Empty pet bowls are slotted into the route wherever they add the least walking, so a bowl next to your first field gets filled on the way.

### 7. Out of Water!

The bot plans refills before it starts. It knows how much water is in the can (and that a charged use takes one water per charge level, plus one), so it picks where to break off for water and which water to use, choosing the detour that adds the least walking. That might be a pond on the far side of the field you are about to water.

If the can runs dry anyway, the bot heads to the nearest water, refills, then returns to watering.

<img src="https://raw.githubusercontent.com/andyruwruw/stardew-valley-water-bot/main/documentation/implementation/refill_water.gif">
