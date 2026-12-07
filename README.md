```text
    ___    ____ ____  ______                    __        
   /   |  /  _// __ \/_  __/      _____  ____ _/ /_______ 
  / /| |  / / / / / / / / | | /| / / _ \/ __ `/ //_/ ___/ 
 / ___ |_/ / / /_/ / / /  | |/ |/ /  __/ /_/ / ,< (__  )  
/_/  |_/___/ \____/ /_/   |__/|__/\___/\__,_/_/|_/____/   
                                                          
           Slay the Spire 2 Mod & Sandbox Suite
```

[![Game](https://img.shields.io/badge/Game-Slay%20the%20Spire%202-red.svg)](https://store.steampowered.com/app/2868840/Slay_the_Spire_2/)
[![Engine](https://img.shields.io/badge/Engine-Godot%204.3%20%28Mono%29-blue.svg)](https://godotengine.org/)
[![Runtime](https://img.shields.io/badge/.NET-9.0-purple.svg)](https://dotnet.microsoft.com/)
[![Patching](https://img.shields.io/badge/Patching-HarmonyX-orange.svg)](https://github.com/BepInEx/HarmonyX)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)

**AIOTweaks** is an all-in-one suite of cheats, quality-of-life tweaks, and sandbox tools for **Slay the Spire 2**. Whether you want to test wild card combos, stack duplicate relics, push your deck to its limits with OP builds, craft custom challenges, embark on endless loop runs, or whatever your imagination comes up with, AIOTweaks puts complete control at your fingertips via an in-game GUI overlay.

---

## Screenshots

<p align="center">
  <img src="assets/screenshots/tweaks_multipliers_tab.png" alt="Tweaks, Multipliers & Hotkey Bindings" width="48%">
  <img src="assets/screenshots/player_sandbox_tab.png" alt="Player Sandbox & Event Director" width="48%">
</p>
<p align="center">
  <img src="assets/screenshots/relics_tab.png" alt="Relics Compendium" width="48%">
  <img src="assets/screenshots/available_cards_tab.png" alt="Available Cards & Spawning" width="48%">
</p>
<p align="center">
  <img src="assets/screenshots/deck_management_tab.png" alt="Live Deck & Pile Manipulation" width="48%">
  <img src="assets/screenshots/potions_tab.png" alt="Potion Inventory & Real-Time Slots" width="48%">
</p>

---

## Table of Contents
- [Screenshots](#screenshots)
- [Features](#features)
- [Keybindings & Controls](#keybindings--controls)
- [Console Commands](#console-commands)
- [Project Architecture](#project-architecture)
- [Required Dependencies](#required-dependencies)
- [Building from Source](#building-from-source)
- [Installation Guide](#installation-guide)
- [Configuration](#configuration)
- [Troubleshooting](#troubleshooting)
- [License](#license)

---

## Features

### In-Game GUI Overlay (`F3`)
- **Draggable & Resizable Window**: Freely movable panel with coordinate persistence across game restarts and quick layout reset.
- **Interactive Hotkey Rebinding**: Click to reassign any global or quick-action hotkey directly inside the UI.
- **Startup Console Option**: Toggle whether the Debug Console opens automatically on startup (`showDebugConsoleOnStart`).
- **Tweak Presets**: Save, load, and delete named Pre-Run Tweak & Combat Sandbox presets (`presets.json`).
- **Game Speed Control**: Live `0.5x`–`4.0x` engine time-scale slider (`gameSpeedMultiplier`) plus a dedicated quick-toggle hotkey (`quickGameSpeedKey`).
- **Run-Lock Protection**: Pre-run map generation options (map room count, node distribution weights) lock automatically during active runs to prevent map corruption.

### Pre-Run Tweaks & Modifiers
- **Run Modifiers**: Configure custom seeds (`customSeed`), bypass tutorial and compendium discovery locks (`bypassTutorialAndDiscoveryLocks`), adjust gold rewards, force gold drop amounts, adjust shop discounts, enable unlimited shop card removal (`unlimitedShopCardRemoval`) and auto-refilling shops (`autoRefillShop`), customize card draft pool size (`cardRewardCount`), pick multiple card rewards (`cardRewardPickCount` 1–5), guarantee potion drops (`guaranteedPotionDrops`), scale card upgrade odds (`cardUpgradeChanceMultiplier`), scale rest site healing (`restSiteHealMultiplier`), set starting gold/max HP, and force Neow encounters.
- **Combat & Scaling Multipliers**: Independent controls for player damage/defend, enemy health/damage/defend, orb value multiplier (`orbValueMultiplier`), bonus orb passive triggers (`bonusOrbPassiveTriggers`), summon amount multiplier (`summonAmountMultiplier`), bonus card play count (`bonusCardPlayCount`), and bonus X-cost value (`bonusXValue`).
- **Max Energy & Potion Slots**: Configure baseline energy and scale maximum potion slots from 1 to 10 with automatic top-bar layout anti-overlap shifting.
- **Allow Multiple Relics**: Option to keep collected relics in loot pools for multi-relic stacking builds.
- **Endless Mode**: Compounding loop scaling for enemies over infinite run loops with an in-game option to continue into loops at the Architect victory sequence.
- **Custom Map Generation & Navigation**: Adjust floor length (15–50 rooms), customize node distribution weights, or toggle Free Map Navigation ("Flying Boots" / Free Roam) to travel to any room freely on the map with seamless return to normal path selection upon deactivation.

### Card & Deck Director
- **Live Pile Views**: Inspect Master Deck, Hand, Draw Pile, Discard Pile, and Exhaust Pile with live counters and search filters.
- **Runtime & Per-Card Actions**: Add, remove, upgrade, downgrade, force-exhaust, set combat cost to `0`, duplicate to hand/deck, or randomly transform cards.
- **Bulk Deck Operations**: Upgrade all upgradable cards (`upgradeall`) or purge all Curses and Statuses (`removecurses`) in one click or command.
- **Keyword & Attribute Editor**: Toggle card keywords (Ethereal, Exhaust, Innate, Retain, Unplayable, etc.) at runtime.
- **Enchantments**: Apply or clear card enchantments with custom scalar amounts.

### Relics, Potions, Events & Room Spawner
- **Relic Compendium**: Search, equip, stack, and remove any relic in the game.
- **Potion Manager**: Compendium browser to grant potions, plus active slot controls to drink, discard, or clear slots.
- **Event Director**: Queue the next unknown-room event (`event`) or immediately transition into any event (`eventnow`).
- **Rooms, Encounters & Boss Spawner**: Open a randomized Merchant Shop (`shop`), Rest Site (`restsite`), or Treasure Room (`treasure`) anywhere mid-run, launch any combat/elite/boss encounter (`fight`), or override the active Act Boss (`setboss`).

### Combat Sandbox & Status Effects
- **Instant Toggles**: God mode, infinite energy, one-hit kill, infinite potions, no card exhaust, infinite stars, keep block between turns, no ethereal exhaust, no card afflictions, bonus draw / draw override, end turn, and kill all enemies.
- **Immediate Combat & Enemy Actions**: Grant energy/stars/draw/block, add orb slots, channel or evoke orbs, summon Osty, and modify individual or all active enemies (set HP, damage, heal, add block).
- **Status Effects Manager**: Browse and apply, modify, remove, or clear buffs/debuffs (Strength, Dexterity, Vulnerable, Weak, Poison, Artifact, etc.) on the player or active monsters.

### Debug Console (`F1`)
- Overlay command-line terminal with command history, `Tab` autocomplete for commands and IDs, log severity/search filtering, clipboard `Copy Log`, and real-time color-coded event logging.

---

## Keybindings & Controls

| Action | Config Key | Default Hotkey | Notes |
| :--- | :--- | :--- | :--- |
| Toggle AIOTweaks Debug Console | `consoleHotkey` | `F1` | Interactive terminal overlay |
| Toggle Tabbed Mod Settings & Sandbox GUI | `guiOverlayHotkey` | `F3` | Draggable & resizable settings dialog |
| Quick Toggle God Mode (Invulnerability) | `quickGodModeKey` | *Unassigned* | Instant combat god mode toggle |
| Quick Kill All Active Enemies | `quickKillEnemiesKey` | *Unassigned* | Defeats all active enemies with death animations |
| Quick Open Shop Anywhere | `quickOpenShopKey` | *Unassigned* | Opens randomized shop overlay mid-run |
| Quick Toggle Infinite Energy | `quickInfiniteEnergyKey` | *Unassigned* | Instant infinite combat energy toggle |
| Quick Toggle One-Hit Kill | `quickOneHitKillKey` | *Unassigned* | Instant fatal player attacks toggle |
| Quick Toggle Free Map Navigation | `quickFreeMapNavKey` | *Unassigned* | Toggles Free Roam map pathing and refreshes map visuals |
| Quick End Turn | `quickEndTurnKey` | *Unassigned* | Immediately concludes the player's current combat turn |
| Quick Toggle Game Speed | `quickGameSpeedKey` | *Unassigned* | Toggles engine speed between `1.0x` and configured/`2.0x` speed |

> [!TIP]
> Hotkeys can be interactively assigned in the **Mod Settings Dialog** (`Tweaks & Multipliers` tab), configured in `config.json`, or via BaseLib mod config menu. Default hotkeys (`F1` and `F3`) are automatically restored if left blank.

---

## Console Commands

Open the console with your configured keybind (`F1`) and execute any of the following commands:

| Command | Syntax / Example | Description |
| :--- | :--- | :--- |
| `help` | `help` | Lists all registered console commands with syntax. |
| `god` | `god` | Toggles God Mode (player becomes immune to all incoming damage). |
| `infenergy` | `infenergy` | Toggles Infinite Energy in combat. |
| `onehitkill` / `ohk` | `ohk` | Toggles One-Hit Kill (all player attacks deal fatal damage). |
| `killall` | `killall` | Instantly defeats all active enemies in combat. |
| `endturn` | `endturn` | Instantly forces the player's turn to conclude. |
| `infpotions` | `infpotions` | Toggles Infinite Potions (potions are not consumed on use). |
| `noexhaust` | `noexhaust` | Toggles No Card Exhaust (prevents played exhaust cards from exhausting). |
| `infstars` | `infstars` | Toggles Infinite Stars (cards cost 0 Stars in combat). |
| `keepblock` | `keepblock` | Toggles Keep Block Between Turns. |
| `noethereal` | `noethereal` | Toggles No Ethereal Exhaust (Ethereal cards stay in hand/discard). |
| `noafflict` | `noafflict` | Toggles No Card Afflictions (blocks enemy card afflictions). |
| `block` | `block 20`, `block 15 all` | Adds Block to player (default), enemy index (`0..n`), or `all` enemies. |
| `gold` | `gold 500` | Adds the specified amount of gold to player inventory. |
| `setgold` | `setgold 999` | Sets player gold to an exact value. |
| `forcegold` | `forcegold 250`, `forcegold clear` | Forces or clears fixed gold drop amounts from rewards. |
| `heal` | `heal 50` | Restores the specified amount of HP. |
| `damage` / `dmg` | `damage 20` | Deals direct damage to the player. |
| `setmaxhp` | `setmaxhp 120` | Modifies the player's maximum HP. |
| `energy` | `energy 2` | Adds specified energy points in combat. |
| `maxenergy` | `maxenergy 5` | Sets or displays the baseline Max Energy count. |
| `stars` | `stars 3` | Adds (or subtracts) Stars in combat. |
| `draw` | `draw 3` | Immediately draws specified number of cards in combat. |
| `bonusdraw` | `bonusdraw 2` | Sets or displays persistent bonus cards drawn per turn (`0-10`). |
| `setdraw` | `setdraw 7`, `setdraw clear` | Sets or clears an exact per-turn card draw count override. |
| `orbslot` | `orbslot 2` | Adds (or removes) Orb slots in combat. |
| `orb` | `orb Lightning` | Channels an orb by ID or name in combat. |
| `evoke` | `evoke` | Evokes the next channeled orb in combat. |
| `summon` | `summon 10` | Summons Osty with the specified HP amount in combat. |
| `relic` | `relic BurningBlood` | Adds a relic to the player by ID or class name. |
| `rmrelic` | `rmrelic BurningBlood` | Removes an active relic from the player. |
| `potion` | `potion FirePotion` | Grants a potion to the player (optional slot index). |
| `rmpotion` | `rmpotion FirePotion`, `rmpotion 0` | Removes an active potion by ID/name or slot index. |
| `clearpotions` | `clearpotions` | Discards all potions in the player's inventory. |
| `potionslots` | `potionslots 6` | Sets or displays maximum potion slots (`1-10`). |
| `status` / `power` | `status Strength 5`, `status Vulnerable 3 all` | Applies a status/power to player (default), enemy index (`0..n`), or `all` enemies. |
| `rmstatus` | `rmstatus Weak`, `rmstatus Strength 0` | Removes a specific status/power from player, enemy index, or `all` enemies. |
| `clearstatus` | `clearstatus`, `clearstatus all` | Clears all active statuses from player (default), enemy index, or `all` enemies. |
| `card` | `card Strike_R true` | Adds a card to the master deck (optional `true`/`false` for upgraded). |
| `handcard` | `handcard Defend_R` | Spawns a card directly into current combat hand. |
| `rmcard` / `removecard` | `rmcard Strike_R` | Removes a card instance from master deck. |
| `upcard` / `upgradecard` | `upcard Strike_R` | Toggles upgrade status of a card in master deck. |
| `upgradeall` | `upgradeall` | Upgrades all upgradable cards in the master deck. |
| `removecurses` | `removecurses` | Removes all Curse and Status cards from deck and active combat piles. |
| `exhaustcard` / `exhaust` | `exhaust Strike_R` | Exhausts a card from current hand/deck to exhaust pile. |
| `enchantcard` / `enchant` | `enchant Strike_R Swift 2` | Applies an enchantment with specified amount/multiplier. |
| `clearenchant` / `disenchant` | `disenchant Strike_R` | Clears all enchantments from specified card. |
| `attr` / `keyword` | `attr Strike_R Ethereal add` | Adds, removes, or toggles card keyword attributes (`add`, `remove`, `toggle`). |
| `event` | `event BigFish` | Forces the next rolled unknown room to be a specific event ID. |
| `eventnow` | `eventnow BigFish` | Immediately transitions into the specified event room. |
| `clearevent` | `clearevent` | Clears active forced event overrides. |
| `shop` / `openshop` / `merchant` | `shop` | Opens a randomized merchant shop overlay anywhere. |
| `restsite` | `restsite` | Immediately opens a Rest Site room. |
| `treasure` | `treasure` | Immediately opens a Treasure room. |
| `fight` | `fight JawWorm` | Immediately starts a combat/elite/boss encounter by ID or name. |
| `setboss` | `setboss Hexaghost` | Overrides the current Act's Boss encounter. |
| `endless` | `endless on` | Configures Endless Mode (`on`, `off`, `loop <count>`, `status`). |
| `freeroam` / `freemap` | `freeroam on` | Toggles Free Map Navigation (freely click any room or return to normal pathing). |
| `seed` | `seed ABC123`, `seed roll`, `seed clear` | Configures, rolls, clears, or inspects the pre-run/active run seed. |
| `proceed` / `nextact` | `nextact` | Advances to the next Act. |
| `playerdmg` / `dmgmult` | `playerdmg 2.5` | Sets or displays the player damage multiplier. |
| `playerdef` / `defmult` | `playerdef 2.0` | Sets or displays the player defend/block multiplier. |
| `enemyhp` | `enemyhp 0.5` | Sets or displays the enemy health multiplier (`>= 0.01`). |
| `enemydmg` | `enemydmg 2.0` | Sets or displays the enemy damage multiplier. |
| `enemydef` | `enemydef 1.5` | Sets or displays the enemy defend/block multiplier. |
| `speed` | `speed 2.0` | Sets or displays the game speed multiplier (`0.5-4.0`). |
| `verbose` / `debuglog` | `verbose` | Checks whether verbose diagnostic logging is active (enabled in `Debug` builds, compiled out in `Release` builds). |
| `lag` | `lag on`, `lag off`, `lag` | Toggles or checks the Lag-1 log deduplication engine. Collapses repeating spam into `↳ [Lag Group] (xN)`. |
| `clear` | `clear` | Clears text from the console log window (flushing active lag buffer first). |
| `reset` | `reset` | Clears all transient cheats and resets state to default. |

---

## Project Architecture

```text
AiOTweaks_StS2/
├── aiotweaks.sln                # .NET Solution file
├── AIOTweaks.json               # Slay the Spire 2 Mod Manifest
├── build.sh                     # Automated Linux build & assembly discovery script
├── README.md                    # Documentation & user guide
├── AGENTS.md                    # Architecture guidelines & agent rules
├── config/
│   └── default_config.json      # Default schema and fallback reference
├── assets/
│   └── icons/                   # UI texture icons & assets
│       └── README.md
├── tests/
│   └── AIOTweaks.Tests/         # Zero-dependency net9.0 unit tests (config, math, text formatting)
└── src/
    ├── AIOTweaks.csproj         # C# project targeting net9.0 + Godot Mono
    ├── Core/
    │   ├── ModEntry.cs          # Mod lifecycle entry point & scene injector
    │   ├── GameHelper.cs        # Reflection, room/encounter helpers & engine utilities
    │   ├── GameHelper.Catalog.cs# ModelDb catalog lookups (cards, relics, potions, orbs, encounters)
    │   ├── ModMath.cs           # Pure C# map, economy & Endless scaling math
    │   ├── TextFormatting.cs    # Compiled-regex BBCode & dynamic variable formatters
    │   ├── Logging/
    │   │   └── ModLogger.cs     # Centralized [AIOTweaks] logging & file diagnostics
    │   ├── Diagnostics/         # Debug-only crash dumps, breadcrumbs, watchdog & run logs
    │   ├── Config/              # Strongly typed JSON config & BaseLib provider
    │   │   ├── ModConfig.cs     # Configuration schema definitions
    │   │   ├── ConfigManager.cs # Config file persistence & fallback loader
    │   │   └── AIOTweaksBaseLibConfig.cs # BaseLib ModConfigRegistry provider
    │   └── State/
    │       └── RuntimeStateManager.cs # Transient cheat tracking & lifecycle resets
    ├── Hooks/                   # Harmony patching modules
    │   ├── CombatHooks.cs       # Invulnerability, energy, damage, def & draw hooks
    │   ├── EconomyHooks.cs      # Gold reward & shop price patches
    │   ├── EventHooks.cs        # Event manipulation & forcing
    │   ├── GameEventHooks.cs    # Debug-only event stream & breadcrumb hooks (#if DEBUG)
    │   ├── MapGenerationHooks.cs# Map weights, room length, free navigation, Neow & Endless loops
    │   ├── ModdingScreenHooks.cs# Modding screen, Mod Info container & Character select button injections
    │   ├── PauseMenuHooks.cs    # Safe Save & Quit handling & stale dead-run healing
    │   ├── RelicHooks.cs        # Allow Multiple Relics & TopBar anti-overlap layout patches
    │   ├── RunTweaksSaveManager.cs # Per-run immutable tweak snapshot persistence
    │   └── SaveSerializationHooks.cs # BaseLib custom save type JSON resolver
    ├── Cheats/                  # Domain-specific cheat managers
    │   ├── CardDirector.cs      # Deck, hand, pile, attribute & enchantment spawning
    │   ├── CombatDirector.cs    # Combat sandbox & turn management
    │   ├── EventDirector.cs     # Event routing and queue forcing
    │   ├── InventoryDirector.cs # Currency and HP operations
    │   ├── PotionDirector.cs    # Atomic potion grant/discard and slot management
    │   ├── RelicDirector.cs     # Atomic relic injection/removal
    │   └── StatusDirector.cs    # Real-time player and enemy power/status effects
    └── UI/                      # Godot scene overlays and controls
        ├── Menu/
        │   ├── ModSettingsDialog.cs           # Draggable/resizable Tabbed Mod Settings Dialog & presets
        │   ├── ModSettingsDialog.CardsTab.cs  # Deck, hand, pile & card editor tab
        │   ├── ModSettingsDialog.CombatTab.cs # Combat sandbox, orbs, enemy & status tab
        │   ├── ModSettingsDialog.PlayerTab.cs # Player sandbox, rooms, events & encounters tab
        │   ├── ModSettingsDialog.PotionsTab.cs# Potion compendium & slot manager tab
        │   └── ModSettingsDialog.RelicsTab.cs # Relic compendium & equip manager tab
        └── Overlay/
            └── DebugConsole.cs  # In-run CanvasLayer Debug Console
```

---

## Required Dependencies

- **[.NET 9.0 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)** (or later)
- **[Godot Engine 4.3+ (.NET / Mono Build)](https://godotengine.org/download)**
- **Slay the Spire 2** (Installed via Steam)
- NuGet packages (resolved automatically at compile-time):
  - `Lib.Harmony` (>= 2.3.3)

---

## Building from Source

### Quick Build (Linux / Steam Deck)
Run the root build script, which automatically detects your .NET SDK, locates Steam game assemblies across standard directories, compiles the binary, and displays the output location:

```bash
# Compile Release build (default)
./build.sh

# Compile Release build and deploy DLLs directly to game mod folder
./build.sh --deploy

# Compile Debug build (forcefully enables verbose logging and writes to aiotweaks_debug.log in mod root)
./build.sh debug --deploy

# Clean up / nuke all stale debug logs and crash dump snapshots
./build.sh --nuke-logs

# Clean previous logs, compile fresh Debug build, and deploy to game
./build.sh debug --deploy --nuke-logs
```

### Manual Build
1. Clone or open the repository:
   ```bash
   git clone https://github.com/yschirelli/AiOTweaks_StS2.git
   cd AiOTweaks_StS2
   ```

2. Restore dependencies and compile the binary:
   ```bash
   # Release build
   dotnet restore aiotweaks.sln
   dotnet build aiotweaks.sln -c Release

   # Debug build (with forced verbose logging and file logger)
   dotnet build aiotweaks.sln -c Debug
   ```

3. The compiled assembly and manifest will be output to:
   ```text
   src/.godot/mono/temp/bin/Release/  (or bin/Debug/)
   ├── AIOTweaks.dll
   ├── AIOTweaks.pdb
   └── AIOTweaks.json
   ```

4. Run the pure C# unit tests (no game assemblies or Godot runtime required):
   ```bash
   dotnet run --project tests/AIOTweaks.Tests/AIOTweaks.Tests.csproj
   ```

> [!NOTE]
> **Logging Behavior**: When built in `Debug` configuration, verbose logging, `GameEventHooks`, and file logging to `aiotweaks_debug.log` in the mod's root folder are forcefully enabled. In `Release` builds, debug/verbose logging and `GameEventHooks` are compiled out (`#if DEBUG`) for zero runtime overhead.

---

## Debugging Routine & Fast Bug Fixing

The mod includes an autonomous diagnostic pipeline designed for rapid bug triage and development reproduction.

### 1. The Debugging Routine Workflow
When investigating runtime errors, broken combat states, or game crashes:

```bash
# Step 1: Clean out all previous logs and crash dumps, build a fresh Debug DLL, and deploy to the game
./build.sh debug --deploy --nuke-logs

# Step 2: Launch Slay the Spire 2 and reproduce the issue or run with your test tweaks.

# Step 3: Inspect the generated log files and crash reports for rapid diagnosis.
```

If you only need to clean up accumulated logs without recompiling:
```bash
./build.sh --nuke-logs
```

### 2. Generated Diagnostics
- **Per-Run Isolated Logs (`logs/runs/aiotweaks_run_<character>_<seed>_<timestamp>.log`)**:
  - **Organized in Folders:** Stored cleanly under `<ModRootDirectory>/logs/runs/`.
  - **Full Run Metadata:** Captures character name, string seed, numeric seed, profile ID, and room count.
  - **Snapshot Tweaks Header:** Logs the exact parameters used during run creation (gold bonuses, HP bonuses, damage/defend multipliers, node distribution weights, endless loop scaling).
  - **Audited Post-Hook Calculations:** Every damage and block modification streams audited game values (`[CALC_AUDIT] Pre-Hook: X | Mult: Y | Post-Hook: Z`) comparing the original game engine calculation against the post-hook result.
  - **Cleaned Automatically:** Nuked completely when running `./build.sh --nuke-logs`.
- **Global Debug Log (`aiotweaks_debug.log`)**: Written to mod root (`mods/AIOTweaks/aiotweaks_debug.log`). In debug builds, auto-flushes every event with microsecond timestamps (`[HH:mm:ss.fff]`) and includes verbose function traces, hook calls, and state transitions.
- **Crash Dump Snapshots (`aiotweaks_crash_YYYYMMDD_HHmmss.txt`)**: Generated automatically upon any fatal unhandled AppDomain or task exception by `CrashDumpHandler`. Captures full thread exception stack traces, active player state, floor number, and active mod settings.
- **Breadcrumb Tracker Ring-Buffer**: Tracks recent state transitions (scenes, combat turn starts, card spawns, director invocations). Attached automatically to any caught exception logged via `ModLogger.Error(...)`.
- **Combat Watchdog**: Runs autonomously during combat and logs warnings if the combat state becomes stalled/softlocked (>15 seconds without action progress).

---

## Installation Guide

1. Obtain or build `AIOTweaks.dll` and `AIOTweaks.json`.
2. Locate your Slay the Spire 2 `mods` folder (create it in the game root if it does not exist):
   - **Windows:** `C:\Program Files (x86)\Steam\steamapps\common\Slay the Spire 2\mods\AIOTweaks\`
   - **Linux / Steam Deck:** `~/.local/share/Steam/steamapps/common/Slay the Spire 2/mods/AIOTweaks/`
3. Copy `AIOTweaks.dll` and `AIOTweaks.json` into the `mods/AIOTweaks/` directory.
4. Launch the game.

---

## Configuration

Settings persist directly inside the mod root directory (`mods/AIOTweaks/config.json`) so your preferences and window layouts persist across sessions (and saved tweak presets persist in `mods/AIOTweaks/presets.json`):

```json
{
  "general": {
    "enabled": true,
    "consoleHotkey": "F1",
    "guiOverlayHotkey": "F3",
    "quickGodModeKey": "",
    "quickKillEnemiesKey": "",
    "quickOpenShopKey": "",
    "quickInfiniteEnergyKey": "",
    "quickOneHitKillKey": "",
    "quickFreeMapNavKey": "",
    "quickEndTurnKey": "",
    "quickGameSpeedKey": ""
  },
  "preRunTweaks": {
    "customSeed": "",
    "bypassTutorialAndDiscoveryLocks": true,
    "goldRewardMultiplier": 1.0,
    "shopDiscountMultiplier": 1.0,
    "cardRewardCount": 3,
    "startingGoldBonus": 0,
    "startingMaxHpBonus": 0,
    "forceNeowBonus": true,
    "mapRoomCount": 15,
    "playerDamageMultiplier": 1.0,
    "playerDefendMultiplier": 1.0,
    "maxEnergy": 3,
    "enemyHealthMultiplier": 1.0,
    "enemyDamageMultiplier": 1.0,
    "enemyDefendMultiplier": 1.0,
    "allowMultipleRelics": false,
    "potionSlots": 3,
    "freeMapNavigation": false,
    "orbValueMultiplier": 1.0,
    "bonusOrbPassiveTriggers": 0,
    "summonAmountMultiplier": 1.0,
    "bonusCardPlayCount": 0,
    "bonusXValue": 0,
    "restSiteHealMultiplier": 1.0,
    "cardUpgradeChanceMultiplier": 1.0,
    "guaranteedPotionDrops": false,
    "cardRewardPickCount": 1,
    "unlimitedShopCardRemoval": false,
    "autoRefillShop": false,
    "gameSpeedMultiplier": 1.0,
    "endlessMode": {
      "enabled": false,
      "enemyScalingMultiplier": 2.0
    },
    "mapNodeDistribution": {
      "eliteWeightMultiplier": 1.0,
      "shopWeightMultiplier": 1.0,
      "eventWeightMultiplier": 1.0,
      "restSiteWeightMultiplier": 1.0,
      "combatWeightMultiplier": 1.0,
      "treasureRoomMultiplier": 1.0
    }
  },
  "combatSandbox": {
    "godMode": false,
    "infiniteEnergy": false,
    "oneHitKill": false,
    "bonusDrawPerTurn": 0,
    "infinitePotions": false,
    "noCardExhaust": false,
    "infiniteStars": false,
    "keepBlockBetweenTurns": false,
    "noEtherealExhaust": false,
    "noCardAfflictions": false
  },
  "ui": {
    "showDebugConsoleOnStart": false,
    "menuPosX": null,
    "menuPosY": null,
    "menuWidth": null,
    "menuHeight": null
  }
}
```

---

## Troubleshooting

- **Opening Mod Settings or Console:** Press `F3` for Mod Settings or `F1` for Debug Console. You can also access settings directly from the in-game **Mods** menu, **Character Select** screen, or customize keybindings in `config.json`.
- **Resetting Window Size / Layout:** If the settings dialog was resized or moved off-screen, click the "Reset GUI Position" action in BaseLib Mod Config or delete the `menuPosX`/`menuPosY`/`menuWidth`/`menuHeight` keys in `config.json`.
- **Resetting to Game Defaults:** The "Reset to Game Defaults" button in the mod settings dialog restores all gameplay tweaks, multipliers, and sandbox cheats back to vanilla game defaults without resetting your hotkeys or window layout.
- **Build error with missing Godot assemblies:** Ensure the Godot .NET SDK / targeting packs are installed and the .NET 9 SDK is active (`dotnet --version`).

---

## License

This project is licensed under the [MIT License](LICENSE).
