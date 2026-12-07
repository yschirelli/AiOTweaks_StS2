```text
    ___    ____ ____  ______                    __        
   /   |  /  _// __ \/_  __/      _____  ____ _/ /_______ 
  / /| |  / / / / / / / / | | /| / / _ \/ __ `/ //_/ ___/ 
 / ___ |_/ / / /_/ / / /  | |/ |/ /  __/ /_/ / ,< (__  )  
/_/  |_/___/ \____/ /_/   |__/|__/\___/\__,_/_/|_/____/   
                                                          
           Slay the Spire 2 Mod & Sandbox Suite
```

[![Game](https://img.shields.io/badge/Game-Slay%20the%20Spire%202-red.svg)](https://store.steampowered.com/app/2868840/Slay_the_Spire_2/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)

**AIOTweaks** is an all-in-one tweaks, cheats, and sandbox mod for **Slay the Spire 2**. Open the in-game menu (`F3`) or console (`F1`) to edit your deck, relics, potions, statuses, rooms, multipliers, and endless runs.

---

## Screenshots

<p align="center">
  <img src="assets/screenshots/tweaks_multipliers_tab.png" alt="Tweaks" width="48%">
  <img src="assets/screenshots/player_sandbox_tab.png" alt="Player" width="48%">
</p>
<p align="center">
  <img src="assets/screenshots/relics_tab.png" alt="Relics" width="48%">
  <img src="assets/screenshots/available_cards_tab.png" alt="Cards" width="48%">
</p>
<p align="center">
  <img src="assets/screenshots/deck_management_tab.png" alt="Deck" width="48%">
  <img src="assets/screenshots/potions_tab.png" alt="Potions" width="48%">
</p>

---

## Installation

Requires **Slay the Spire 2** and **[BaseLib](https://steamcommunity.com/app/2868840/workshop/) (`v3.4.8+`)**.

1. Copy `AIOTweaks.dll` and `AIOTweaks.json` into `mods/AIOTweaks/` inside your Slay the Spire 2 folder:
   - **Windows:** `C:\Program Files (x86)\Steam\steamapps\common\Slay the Spire 2\mods\AIOTweaks\`
   - **Linux / Steam Deck:** `~/.local/share/Steam/steamapps/common/Slay the Spire 2/mods/AIOTweaks/`
2. Launch the game.

---

## Features

- **Relics**: Search, add, stack, or remove any relic; view equipped relics and counters.
- **Cards**: Browse the catalog and manage your **Deck**, **Hand**, **Draw**, **Discard**, and **Exhaust** piles—add, remove, upgrade, downgrade, set cost to `0`, duplicate, transform, toggle keywords, or enchant cards, plus bulk **Upgrade All** and **Purge Curses**.
- **Potions**: Add or discard potions and adjust max potion slots (`1`–`10`) in real time.
- **Player**: Edit gold, heal, damage, max HP, and potion slots; open a randomized **Shop**, **Rest Site**, or **Treasure** room anywhere; force or queue events; launch any encounter or override the Act Boss.
- **Combat**: Toggle **God Mode**, **Infinite Energy**, **1-Hit Kill**, **Infinite Potions**, **No Exhaust**, **Infinite Stars**, **Keep Block**, **Keep Ethereal**, **No Afflictions**, and bonus draw; kill enemies, end turn, draw cards, add energy/stars/block, summon Osty, manage orbs, and inspect or apply player/enemy statuses.
- **Tweaks**: Save/load/delete named presets, rebind hotkeys, set game speed (`0.5x`–`4.0x`), enable **Endless Mode** and **Free Map Navigation**, and configure pre-run modifiers (map floors `15`–`50`, node weights, custom seed, starting gold/HP/potion slots, duplicate relics, Neow skip, tutorial lock bypass, enemy/player scaling, rest heal, upgrade odds, card picks, and shop tweaks). Pre-run map and starting settings lock automatically during an active run.
- **Console (`F1`)**: Command-line overlay with `Tab` autocomplete, command history, log filtering, and **Copy Log**.

> [!NOTE]
> Non-default gameplay tweaks mark runs as Custom (achievements disabled). Leaving everything at default (`1.0x`) keeps runs Standard.

---

## Hotkeys

Rebind hotkeys in the **Tweaks** tab (keyboard or **Mouse 4 / Mouse 5** thumb buttons) or configure `F1`/`F3` in BaseLib under **Hotkeys & UI**. Leaving Console or Menu Overlay blank restores `F1` / `F3`.

| Action | Default | Notes |
| :--- | :--- | :--- |
| Toggle Console | `F1` | Interactive command overlay |
| Toggle Menu | `F3` | Draggable & resizable settings window |
| God Mode | *Unassigned* | Toggle damage immunity |
| Kill All Enemies | *Unassigned* | Defeat all active enemies |
| Open Shop | *Unassigned* | Open a randomized shop anywhere |
| Infinite Energy | *Unassigned* | Toggle zero-cost energy in combat |
| 1-Hit Kill | *Unassigned* | Toggle lethal player attacks |
| Free Map Nav | *Unassigned* | Travel freely to any room on the map |
| End Turn | *Unassigned* | End current combat turn |
| Game Speed | *Unassigned* | Toggle between `1.0x` and configured/`2.0x` speed |

---

## Console Commands

Open the console (`F1`) and press `Tab` to autocomplete commands or IDs.

| Command | Example | Description |
| :--- | :--- | :--- |
| `help` | `help` | List all commands. |
| `god`, `infenergy`, `onehitkill` (`ohk`) | `ohk` | Toggle God Mode, Infinite Energy, or 1-Hit Kill. |
| `infpotions`, `noexhaust`, `infstars` | `noexhaust` | Toggle Infinite Potions, No Exhaust, or Infinite Stars. |
| `keepblock`, `noethereal`, `noafflict` | `keepblock` | Toggle Keep Block, Keep Ethereal, or No Afflictions. |
| `killall`, `endturn` | `killall` | Kill all enemies or end the current turn. |
| `block <amt> [player\|idx\|all]` | `block 20` | Add Block to player, enemy index, or all enemies. |
| `gold`, `setgold`, `forcegold <amt\|clear>` | `gold 500` | Add gold, set exact gold, or force gold reward drops. |
| `heal`, `damage` (`dmg`), `setmaxhp` | `heal 50` | Heal, damage, or set player Max HP. |
| `energy`, `maxenergy`, `stars` | `maxenergy 5` | Add energy/stars or set baseline Max Energy. |
| `draw`, `bonusdraw <0-10>`, `setdraw <n\|clear>` | `draw 3` | Draw cards, set bonus draw, or override per-turn draw. |
| `orbslot`, `orb <id> [count]` | `orb Lightning 2` | Add/remove orb slots or channel orbs. |
| `evoke [count\|all] [keep\|count]` | `evoke all 2` | Evoke next orb (optionally `keep`) or all orbs. |
| `summon <amt>` | `summon 10` | Summon Osty with specified HP. |
| `relic <id>`, `rmrelic <id>` | `relic BurningBlood` | Add or remove a relic. |
| `potion <id> [slot]`, `rmpotion <id\|slot>`, `clearpotions`, `potionslots <1-10>` | `potionslots 6` | Grant, discard, clear potions, or set max slots. |
| `status` (`power`), `rmstatus`, `clearstatus` | `status Strength 5` | Apply, remove, or clear statuses (`player\|idx\|all`). |
| `card <id> [true\|false]`, `handcard <id>` | `card Strike_R true` | Add card to deck (optional upgrade) or combat hand. |
| `rmcard`, `upcard`, `exhaust` | `upcard Strike_R` | Remove, toggle upgrade, or exhaust a deck card. |
| `upgradeall`, `removecurses` | `upgradeall` | Upgrade all cards or purge Curses and Statuses. |
| `enchant <card> <ench> [amt]`, `disenchant <card>` | `enchant Strike_R Swift 2` | Apply or clear card enchantments. |
| `attr <card> <kw> [add\|remove\|toggle]` | `attr Strike_R Ethereal add` | Modify card keywords. |
| `event <id>`, `eventnow <id>`, `clearevent` | `event BigFish` | Queue, trigger immediately, or clear event override. |
| `shop`, `restsite`, `treasure` | `shop` | Open a Shop, Rest Site, or Treasure room. |
| `fight <id>`, `setboss <id>` | `fight JawWorm` | Start an encounter or override the Act Boss. |
| `freeroam [on\|off]`, `endless [on\|off\|loop <n>\|status]` | `endless on` | Toggle Free Map Nav or manage Endless Mode. |
| `seed [val\|clear\|roll\|status]`, `proceed` (`nextact`) | `seed roll` | Set/inspect run seed or advance to the next Act. |
| `playerdmg`, `playerdef`, `enemyhp`, `enemydmg`, `enemydef` | `playerdmg 2.5` | Set or view combat scaling multipliers. |
| `speed <0.5-4.0>` | `speed 2.0` | Set or view game speed (`0.5`–`4.0`). |
| `clear`, `reset` | `reset` | Clear console log or reset active cheats. |

---

## Configuration & Troubleshooting

- **Settings & Presets**: Saved in `mods/AIOTweaks/config.json` and `mods/AIOTweaks/presets.json`. See [config/default_config.json](config/default_config.json) for all defaults.
- **Opening the Menu**: Press `F3`, click **AIOTweaks Settings** in the Mods menu, or click **AIOTweaks** on the Character Select screen.
- **Reset Window**: If the menu moves off-screen, open BaseLib's mod config and click **Reset Window** under **Hotkeys & UI**.
- **Reset Tweaks**: Click **Reset Defaults** at the bottom of the menu to restore gameplay tweaks and cheats without clearing hotkeys.

---

## Building from Source

Requires **.NET 9.0 SDK** and **Godot 4.3+ (.NET / Mono)**.

```bash
./build.sh            # Release build
./build.sh --deploy   # Build and copy DLL + manifest to game mods folder
dotnet run --project tests/AIOTweaks.Tests/AIOTweaks.Tests.csproj
```

---

## License

Licensed under the [MIT License](https://opensource.org/licenses/MIT).
