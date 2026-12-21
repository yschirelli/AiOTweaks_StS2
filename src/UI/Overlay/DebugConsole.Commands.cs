using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using AIOTweaks.Core;
using AIOTweaks.Core.Config;
using AIOTweaks.Core.Logging;
using AIOTweaks.Core.State;
using AIOTweaks.Cheats;
using AIOTweaks.Hooks;
using AIOTweaks.UI.Menu;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;

namespace AIOTweaks.UI.Overlay;

public partial class DebugConsole : CanvasLayer
{
    private void ExecuteCommand(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return;

        HideAutocomplete();
        string trimmed = input.Trim();
        ModLogger.Verbose("DebugConsole", $"ExecuteCommand: '{trimmed}'");
        _commandHistory.Add(trimmed);
        _historyIndex = _commandHistory.Count;
        if (_commandInput != null) _commandInput.Text = string.Empty;

        LogColored($"> {trimmed}", "yellow");

        string[] parts = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string cmd = parts[0].ToLowerInvariant();

        switch (cmd)
        {
            case "help":
                LogColored("Commands available:\n" +
                           "  [Combat & Toggles]\n" +
                           "    god, infenergy, onehitkill (ohk), killall, endturn, infpotions, noexhaust\n" +
                           "    infstars, keepblock, noethereal, noafflict, block <amount> [player|enemyIdx|all]\n" +
                           "  [Player, Resources & Orbs]\n" +
                           "    gold <amt>, setgold <amt>, forcegold <amt|clear>, heal <amt>, damage <amt> (dmg)\n" +
                           "    setmaxhp <amt>, energy <amt>, maxenergy <amt>, stars <amt>, draw <count>\n" +
                           "    bonusdraw <0-10>, setdraw <count|clear>, orbslot <amt>, orb <orbId> [count], evoke [count|all] [keep|count], summon <amt>\n" +
                           "  [Cards & Deck]\n" +
                           "    card <id> [true/false], handcard <id>, rmcard <id>, upcard <id> [+/-levels], upgradeall, removecurses\n" +
                           "    exhaust <id>, movecard <id> <hand|draw|discard|exhaust>, enchant <cardId> <enchId> [amt], disenchant <id>, attr <cardId> <kw> [add|remove|toggle]\n" +
                           "  [Loadouts]\n" +
                           "    loadout <list|save <name>|load <name> [replace|append]|delete <name>|export <name>|import <code> [replace|append]>\n" +
                           "  [Relics, Potions & Statuses]\n" +
                           "    relic <id>, rmrelic <id>, potion <id> [slot], rmpotion <id|slot>, clearpotions, potionslots <1-10>\n" +
                           "    status <powerId> <amt> [player|enemyIdx|all] (power), rmstatus <powerId> [player|enemyIdx|all], clearstatus [player|enemyIdx|all]\n" +
                           "  [Multipliers & Speed]\n" +
                           "    playerdmg <mult>, playerdef <mult>, enemyhp <mult>, enemydmg <mult>, enemydef <mult>, speed <0.5-4.0>\n" +
                           "  [Events, Rooms & Navigation]\n" +
                           "    event <id>, eventnow <id>, clearevent, shop, restsite, treasure, fight <encounterId>, setboss <encounterId>\n" +
                           "    freeroam [on/off], endless [on/off/loop <n>/status], seed [val/clear/roll/status], proceed (nextact)\n" +
                           "  [System]\n" +
                           "    help, verbose, lag [on/off/status], clear, reset", "cyan");
                break;

            case "proceed":
            case "nextact":
                if (RunManager.Instance?.ActChangeSynchronizer != null)
                {
                    EndlessModeHooks.ActChangeSyncLastActField
                        ?.SetValue(RunManager.Instance.ActChangeSynchronizer, -1);
                    RunManager.Instance.ActChangeSynchronizer.SetLocalPlayerReady();
                    LogToConsole("[color=green]Invoked ActChangeSynchronizer.SetLocalPlayerReady(). Transitioning to next act...[/color]");
                }
                else if (RunManager.Instance != null)
                {
                    TaskHelper.RunSafely(RunManager.Instance.EnterNextAct());
                    LogToConsole("[color=green]Invoked RunManager.EnterNextAct(). Transitioning to next act...[/color]");
                }
                else
                {
                    LogError("No active RunManager instance found.", ErrorType.NotFound);
                }
                break;

            case "verbose":
            case "debuglog":
#if DEBUG
                LogToConsole($"[color=green]Debug Build: Verbose debugging is forcefully ENABLED by default (Log: {ModLogger.LogFilePath}).[/color]");
#else
                LogToConsole("[color=yellow]Release Build: Debug messages are disabled in release configuration.[/color]");
#endif
                break;

            case "god":
                CombatDirector.ToggleGodMode();
                break;

            case "infenergy":
                CombatDirector.ToggleInfiniteEnergy();
                break;

            case "onehitkill":
            case "ohk":
                CombatDirector.ToggleOneHitKill();
                break;

            case "killall":
                CombatDirector.KillAllEnemies();
                break;

            case "endturn":
                CombatDirector.EndTurn();
                break;

            case "gold":
                if (parts.Length > 1 && int.TryParse(parts[1], out int goldAmt))
                    InventoryDirector.AddGold(goldAmt);
                else
                    LogError("Usage: gold <amount>", ErrorType.Syntax);
                break;

            case "setgold":
                if (parts.Length > 1 && int.TryParse(parts[1], out int sGold))
                    InventoryDirector.SetGold(sGold);
                else
                    LogError("Usage: setgold <amount>", ErrorType.Syntax);
                break;

            case "heal":
                if (parts.Length > 1 && int.TryParse(parts[1], out int healAmt))
                    InventoryDirector.Heal(healAmt);
                else
                    LogError("Usage: heal <amount>", ErrorType.Syntax);
                break;

            case "damage":
            case "dmg":
                if (parts.Length > 1 && int.TryParse(parts[1], out int dmgAmt))
                    InventoryDirector.DamagePlayer(dmgAmt);
                else
                    LogError("Usage: damage <amount>", ErrorType.Syntax);
                break;

            case "setmaxhp":
                if (parts.Length > 1 && int.TryParse(parts[1], out int maxHp))
                    InventoryDirector.SetMaxHp(maxHp);
                else
                    LogError("Usage: setmaxhp <amount>", ErrorType.Syntax);
                break;

            case "relic":
                if (parts.Length > 1)
                    RelicDirector.AddRelic(parts[1]);
                else
                    LogError("Usage: relic <relic_id>", ErrorType.Syntax);
                break;

            case "rmrelic":
                if (parts.Length > 1)
                    RelicDirector.RemoveRelic(parts[1]);
                else
                    LogError("Usage: rmrelic <relic_id>", ErrorType.Syntax);
                break;

            case "card":
                if (parts.Length > 1)
                {
                    bool up = parts.Length > 2 && bool.TryParse(parts[2], out bool u) && u;
                    CardDirector.AddCardToDeck(parts[1], up);
                }
                else
                {
                    LogError("Usage: card <card_id> [true/false]", ErrorType.Syntax);
                }
                break;

            case "handcard":
                if (parts.Length > 1)
                    CardDirector.SpawnCardInHand(parts[1]);
                else
                    LogError("Usage: handcard <card_id>", ErrorType.Syntax);
                break;

            case "rmcard":
            case "removecard":
                if (parts.Length > 1)
                    CardDirector.RemoveCardFromDeck(parts[1]);
                else
                    LogError("Usage: rmcard <card_id>", ErrorType.Syntax);
                break;

            case "upcard":
            case "upgradecard":
                if (parts.Length > 1)
                {
                    int delta = 1;
                    if (parts.Length > 2 && !int.TryParse(parts[2].TrimStart('+'), out delta))
                    {
                        LogError("Usage: upcard <card_id> [+/-levels]", ErrorType.Syntax);
                        break;
                    }
                    if (delta != 0)
                    {
                        CardDirector.AdjustUpgradeInDeck(parts[1], delta);
                    }
                }
                else
                {
                    LogError("Usage: upcard <card_id> [+/-levels]", ErrorType.Syntax);
                }
                break;

            case "exhaustcard":
            case "exhaust":
                if (parts.Length > 1)
                    CardDirector.ExhaustCardFromDeck(parts[1]);
                else
                    LogError("Usage: exhaustcard <card_id>", ErrorType.Syntax);
                break;

            case "movecard":
                if (parts.Length > 2)
                {
                    string pileArg = parts[^1].ToLowerInvariant();
                    string cardIdArg = string.Join(" ", parts.Skip(1).Take(parts.Length - 2));
                    MegaCrit.Sts2.Core.Entities.Cards.PileType? destPile = pileArg switch
                    {
                        "hand" => MegaCrit.Sts2.Core.Entities.Cards.PileType.Hand,
                        "draw" => MegaCrit.Sts2.Core.Entities.Cards.PileType.Draw,
                        "discard" => MegaCrit.Sts2.Core.Entities.Cards.PileType.Discard,
                        "exhaust" => MegaCrit.Sts2.Core.Entities.Cards.PileType.Exhaust,
                        _ => null
                    };

                    if (destPile == null)
                    {
                        LogError($"Invalid destination pile '{parts[^1]}'. Expected: hand, draw, discard, exhaust.", ErrorType.Validation);
                        break;
                    }

                    if (CardDirector.MoveCardToPile(cardIdArg, destPile.Value))
                        LogToConsole($"[color=green]Moved '{cardIdArg}' to {destPile.Value}.[/color]");
                    else
                        LogError($"Failed to move '{cardIdArg}' to {destPile.Value} (check combat state and card ID).", ErrorType.NotFound);
                }
                else
                {
                    LogError("Usage: movecard <cardId> <hand|draw|discard|exhaust>", ErrorType.Syntax);
                }
                break;

            case "loadout":
                ExecuteLoadoutCommand(parts);
                break;

            case "enchantcard":
            case "enchant":
                if (parts.Length > 2)
                {
                    decimal amt = 1;
                    if (parts.Length > 3 && decimal.TryParse(parts[3], NumberStyles.Number, CultureInfo.InvariantCulture, out decimal a)) amt = a;
                    CardDirector.EnchantCardInDeck(parts[1], parts[2], amt);
                }
                else
                {
                    LogError("Usage: enchant <card_id> <enchantment_id> [amount]", ErrorType.Syntax);
                }
                break;

            case "clearenchant":
            case "disenchant":
                if (parts.Length > 1)
                    CardDirector.ClearEnchantmentInDeck(parts[1]);
                else
                    LogError("Usage: disenchant <card_id>", ErrorType.Syntax);
                break;

            case "attr":
            case "attribute":
            case "keyword":
                if (parts.Length > 2)
                {
                    if (Enum.TryParse<MegaCrit.Sts2.Core.Entities.Cards.CardKeyword>(parts[2], true, out var kw))
                    {
                        string op = parts.Length > 3 ? parts[3].ToLowerInvariant() : "toggle";
                        if (op == "add") CardDirector.AddKeywordToDeck(parts[1], kw);
                        else if (op == "remove" || op == "rm") CardDirector.RemoveKeywordFromDeck(parts[1], kw);
                        else CardDirector.ToggleKeywordInDeck(parts[1], kw);
                    }
                    else
                    {
                        LogError($"Unknown keyword '{parts[2]}'. Valid: {string.Join(", ", GameHelper.GetAllCardKeywords())}", ErrorType.Validation);
                    }
                }
                else
                {
                    LogError("Usage: attr <card_id> <keyword> [add|remove|toggle]", ErrorType.Syntax);
                }
                break;

            case "event":
                if (parts.Length > 1)
                    EventDirector.ForceNextEvent(parts[1]);
                else
                    LogError("Usage: event <event_id>", ErrorType.Syntax);
                break;

            case "clearevent":
                EventDirector.ClearForcedEvent();
                break;

            case "draw":
                if (parts.Length > 1 && int.TryParse(parts[1], out int drawCount))
                    CombatDirector.DrawCards(drawCount);
                else
                    LogError("Usage: draw <count>", ErrorType.Syntax);
                break;

            case "energy":
                if (parts.Length > 1 && int.TryParse(parts[1], out int engAmt))
                    CombatDirector.AddEnergy(engAmt);
                else
                    LogError("Usage: energy <amount>", ErrorType.Syntax);
                break;

            case "maxenergy":
                if (parts.Length > 1 && int.TryParse(parts[1], out int newMaxEng))
                {
                    GameHelper.SetPlayerMaxEnergy(newMaxEng);
                    LogToConsole($"[color=green]Max Energy set to {newMaxEng}.[/color]");
                }
                else
                {
                    LogToConsole($"[color=yellow]Current Max Energy: {GameHelper.GetPlayerMaxEnergy()}[/color]");
                    LogError("Usage: maxenergy <amount>", ErrorType.Syntax);
                }
                break;

            case "endless":
                if (parts.Length > 1)
                {
                    string sub = parts[1].ToLowerInvariant();
                    if (sub == "on" || sub == "true" || sub == "enable")
                    {
                        if (ConfigManager.Current.PreRunTweaks.EndlessMode != null)
                            ConfigManager.Current.PreRunTweaks.EndlessMode.Enabled = true;

                        var snap = RunTweaksSaveManager.ActiveSnapshot;
                        if (snap?.PreRunTweaks?.EndlessMode != null)
                        {
                            snap.PreRunTweaks.EndlessMode.Enabled = true;
                            RunTweaksSaveManager.EnsureActiveRunMarkedCustomIfNeeded();
                            RunTweaksSaveManager.SaveActiveSnapshot();
                        }
                        ConfigManager.SaveConfig();
                        LogToConsole("[color=green]Endless Mode ENABLED for current run and future runs.[/color]");
                    }
                    else if (sub == "off" || sub == "false" || sub == "disable")
                    {
                        if (ConfigManager.Current.PreRunTweaks.EndlessMode != null)
                            ConfigManager.Current.PreRunTweaks.EndlessMode.Enabled = false;

                        var snap = RunTweaksSaveManager.ActiveSnapshot;
                        if (snap?.PreRunTweaks?.EndlessMode != null)
                        {
                            snap.PreRunTweaks.EndlessMode.Enabled = false;
                            RunTweaksSaveManager.SaveActiveSnapshot();
                        }
                        ConfigManager.SaveConfig();
                        LogToConsole("[color=yellow]Endless Mode DISABLED.[/color]");
                    }
                    else if (sub == "loop" && parts.Length > 2 && int.TryParse(parts[2], out int targetLoop))
                    {
                        RuntimeStateManager.CurrentEndlessLoopCount = Math.Max(0, targetLoop);
                        var snap = RunTweaksSaveManager.ActiveSnapshot;
                        if (snap != null)
                        {
                            snap.EndlessLoopCount = RuntimeStateManager.CurrentEndlessLoopCount;
                            RunTweaksSaveManager.SaveActiveSnapshot();
                        }
                        LogToConsole($"[color=cyan]Endless Loop Count set to {RuntimeStateManager.CurrentEndlessLoopCount}.[/color]");
                    }
                    else if (sub == "status")
                    {
                        bool active = RunTweaksSaveManager.IsEndlessModeActive();
                        int loop = RuntimeStateManager.CurrentEndlessLoopCount;
                        float mult = RunTweaksSaveManager.ActiveSnapshot?.PreRunTweaks?.EndlessMode?.EnemyScalingMultiplier ?? ConfigManager.Current.PreRunTweaks.EndlessMode?.EnemyScalingMultiplier ?? 2.0f;
                        double scale = Math.Pow(mult, loop);
                        LogToConsole($"[color=cyan]Endless Mode: {(active ? "ACTIVE" : "INACTIVE")} | Loop #{loop} | Multiplier: {mult:F1}x (Current Enemy Scale: {scale:F2}x)[/color]");
                    }
                    else
                    {
                        LogError("Usage: endless <on|off|loop <count>|status>", ErrorType.Syntax);
                    }
                }
                else
                {
                    bool active = RunTweaksSaveManager.IsEndlessModeActive();
                    int loop = RuntimeStateManager.CurrentEndlessLoopCount;
                    LogToConsole($"[color=cyan]Endless Mode is {(active ? "ENABLED" : "DISABLED")} (Current Loop: {loop}). Usage: endless <on|off|loop <count>|status>[/color]");
                }
                break;

            case "freeroam":
            case "freemap":
                if (parts.Length > 1)
                {
                    string sub = parts[1].ToLowerInvariant();
                    if (sub == "on" || sub == "true" || sub == "enable" || sub == "1")
                    {
                        RunTweaksSaveManager.SetFreeMapNavigation(true);
                        FreeMapNavigationHooks.RefreshMapNavigationState(true);
                        ConfigManager.SaveConfig();
                        LogToConsole("[color=green]Free Map Navigation ENABLED (Free Roam). Click ANY room freely on the map.[/color]");
                    }
                    else if (sub == "off" || sub == "false" || sub == "disable" || sub == "0")
                    {
                        RunTweaksSaveManager.SetFreeMapNavigation(false);
                        FreeMapNavigationHooks.RefreshMapNavigationState(false);
                        ConfigManager.SaveConfig();
                        LogToConsole("[color=yellow]Free Map Navigation DISABLED. Returned to normal path selection.[/color]");
                    }
                    else
                    {
                        LogError("Usage: freeroam <on|off>", ErrorType.Syntax);
                    }
                }
                else
                {
                    bool active = RunTweaksSaveManager.IsFreeMapNavigationActive();
                    bool newState = !active;
                    RunTweaksSaveManager.SetFreeMapNavigation(newState);
                    FreeMapNavigationHooks.RefreshMapNavigationState(newState);
                    ConfigManager.SaveConfig();
                    LogToConsole($"[color=cyan]Free Map Navigation toggled: {(newState ? "[color=green]ENABLED[/color]" : "[color=yellow]DISABLED[/color]")}[/color]");
                }
                break;

            case "seed":
                if (parts.Length > 1)
                {
                    string sub = parts[1];
                    string subLower = sub.ToLowerInvariant();
                    if (subLower == "clear" || subLower == "none" || subLower == "random")
                    {
                        ConfigManager.Current.PreRunTweaks.CustomSeed = "";
                        ConfigManager.SaveConfig();
                        LogToConsole("[color=green]Pre-run custom seed cleared. Next run will use a procedural random seed.[/color]");
                    }
                    else if (subLower == "roll" || subLower == "new")
                    {
                        string rand = MegaCrit.Sts2.Core.Helpers.SeedHelper.GetRandomSeed();
                        ConfigManager.Current.PreRunTweaks.CustomSeed = rand;
                        ConfigManager.SaveConfig();
                        LogToConsole($"[color=green]Rolled new pre-run custom seed: '{rand}'. Next run will use this seed.[/color]");
                    }
                    else if (subLower == "status")
                    {
                        string preRunSeed = ConfigManager.Current.PreRunTweaks.CustomSeed;
                        string? activeSeed = RunTweaksSaveManager.GetActiveRunSeed();
                        LogToConsole($"[color=cyan]Active Run Seed: {(string.IsNullOrEmpty(activeSeed) ? "(None / No active run)" : activeSeed)} | Configured Pre-Run Seed: {(string.IsNullOrEmpty(preRunSeed) ? "(Procedural / Random)" : preRunSeed)}[/color]");
                    }
                    else
                    {
                        string canonical = MegaCrit.Sts2.Core.Helpers.SeedHelper.CanonicalizeSeed(sub);
                        ConfigManager.Current.PreRunTweaks.CustomSeed = canonical;
                        ConfigManager.SaveConfig();
                        LogToConsole($"[color=green]Set pre-run custom seed to '{canonical}'. Next run will start in Custom Mode with this seed.[/color]");
                    }
                }
                else
                {
                    string preRunSeed = ConfigManager.Current.PreRunTweaks.CustomSeed;
                    string? activeSeed = RunTweaksSaveManager.GetActiveRunSeed();
                    LogToConsole($"[color=cyan]Seed Status: Active Run = {(string.IsNullOrEmpty(activeSeed) ? "(None)" : activeSeed)}, Pre-Run Config = {(string.IsNullOrEmpty(preRunSeed) ? "(Procedural)" : preRunSeed)}\nUsage: seed <value | clear | roll | status>[/color]");
                }
                break;

            case "playerdmg":
            case "dmgmult":
                if (parts.Length > 1 && float.TryParse(parts[1], System.Globalization.CultureInfo.InvariantCulture, out float dmgMult))
                {
                    float clampedDmg = Math.Max(0f, dmgMult);
                    ConfigManager.Current.PreRunTweaks.PlayerDamageMultiplier = clampedDmg;
                    if (RunTweaksSaveManager.ActiveSnapshot?.PreRunTweaks != null)
                    {
                        RunTweaksSaveManager.ActiveSnapshot.PreRunTweaks.PlayerDamageMultiplier = clampedDmg;
                        RunTweaksSaveManager.EnsureActiveRunMarkedCustomIfNeeded();
                        RunTweaksSaveManager.SaveActiveSnapshot();
                    }
                    ConfigManager.SaveConfig();
                    GameHelper.RefreshAllVisibleCards();
                    LogToConsole($"[color=green]Player damage multiplier set to {clampedDmg:F2}x. Card damage updated.[/color]");
                }
                else
                {
                    LogToConsole($"[color=yellow]Current Player Damage Multiplier: {RuntimeStateManager.GetEffectivePlayerDamageMultiplier():F2}x[/color]");
                    LogError("Usage: playerdmg <multiplier>", ErrorType.Syntax);
                }
                break;

            case "playerdef":
            case "defmult":
                if (parts.Length > 1 && float.TryParse(parts[1], System.Globalization.CultureInfo.InvariantCulture, out float defMult))
                {
                    float clampedDef = Math.Max(0f, defMult);
                    ConfigManager.Current.PreRunTweaks.PlayerDefendMultiplier = clampedDef;
                    if (RunTweaksSaveManager.ActiveSnapshot?.PreRunTweaks != null)
                    {
                        RunTweaksSaveManager.ActiveSnapshot.PreRunTweaks.PlayerDefendMultiplier = clampedDef;
                        RunTweaksSaveManager.EnsureActiveRunMarkedCustomIfNeeded();
                        RunTweaksSaveManager.SaveActiveSnapshot();
                    }
                    ConfigManager.SaveConfig();
                    GameHelper.RefreshAllVisibleCards();
                    LogToConsole($"[color=green]Player defend multiplier set to {clampedDef:F2}x. Card block values updated.[/color]");
                }
                else
                {
                    LogToConsole($"[color=yellow]Current Player Defend Multiplier: {RuntimeStateManager.GetEffectivePlayerDefendMultiplier():F2}x[/color]");
                    LogError("Usage: playerdef <multiplier>", ErrorType.Syntax);
                }
                break;

            case "shop":
            case "openshop":
            case "merchant":
                if (GameHelper.OpenShopMenu())
                {
                    SetConsoleVisibility(false);
                    LogToConsole("[color=green]Opened randomized merchant shop overlay.[/color]");
                }
                else
                {
                    LogError("Failed to open shop overlay. Ensure you are in an active run.", ErrorType.NotFound);
                }
                break;

            case "potion":
                if (parts.Length > 1)
                {
                    int slot = parts.Length > 2 && int.TryParse(parts[2], out int sIdx) ? sIdx : -1;
                    if (!PotionDirector.AddPotion(parts[1], slot))
                        LogError($"Failed to add potion '{parts[1]}'.", ErrorType.NotFound);
                }
                else
                {
                    LogError("Usage: potion <potion_id> [slot_index]", ErrorType.Syntax);
                }
                break;

            case "rmpotion":
                if (parts.Length > 1)
                {
                    string query = string.Join(" ", parts.Skip(1));
                    var slots = PotionDirector.GetCurrentPotionSlots();
                    var match = slots?.FirstOrDefault(p => p != null && (
                        p.GetType().Name.Equals(query, StringComparison.OrdinalIgnoreCase) ||
                        p.Id.Entry.Equals(query, StringComparison.OrdinalIgnoreCase) ||
                        (p.Title?.GetFormattedText()?.Equals(query, StringComparison.OrdinalIgnoreCase) ?? false)));
                    if (match != null && PotionDirector.RemovePotion(match))
                    {
                        LogToConsole($"[color=green]Removed potion '{match.GetType().Name}'.[/color]");
                    }
                    else if (int.TryParse(parts[1], out int slotIdx) && PotionDirector.RemovePotionAt(slotIdx))
                    {
                        LogToConsole($"[color=green]Removed potion at slot {slotIdx}.[/color]");
                    }
                    else
                    {
                        LogError($"Potion '{query}' not found in active slots.", ErrorType.NotFound);
                    }
                }
                else
                {
                    LogError("Usage: rmpotion <potion_id|slot_index>", ErrorType.Syntax);
                }
                break;

            case "clearpotions":
                if (PotionDirector.ClearAllPotions())
                    LogToConsole("[color=green]Cleared all potions from player inventory.[/color]");
                else
                    LogError("Failed to clear potions. Ensure you are in an active run.", ErrorType.NotFound);
                break;

            case "potionslots":
                if (parts.Length > 1 && int.TryParse(parts[1], out int pSlots))
                {
                    int clamped = Math.Clamp(pSlots, 1, 10);
                    PotionDirector.SetMaxPotionSlots(clamped);
                    ConfigManager.SaveConfig();
                    LogToConsole($"[color=green]Max potion slots set to {clamped}.[/color]");
                }
                else
                {
                    LogToConsole($"[color=yellow]Current Max Potion Slots: {PotionDirector.GetMaxPotionSlots()}[/color]");
                    LogError("Usage: potionslots <1-10>", ErrorType.Syntax);
                }
                break;

            case "status":
            case "power":
                if (parts.Length > 2 && int.TryParse(parts[2], out int statusAmt))
                {
                    string? targetArg = parts.Length > 3 ? parts[3] : null;
                    var targets = ResolveTargetCreatures(targetArg, out string? targetErr);
                    if (targetErr != null)
                    {
                        LogError(targetErr, ErrorType.Validation);
                        break;
                    }
                    int applied = 0;
                    foreach (var t in targets)
                    {
                        if (StatusDirector.ApplyStatus(t, parts[1], statusAmt)) applied++;
                    }
                    if (applied > 0)
                        LogToConsole($"[color=green]Applied status '{parts[1]}' ({statusAmt}) to {applied} target(s).[/color]");
                    else
                        LogError($"Failed to apply status '{parts[1]}'.", ErrorType.NotFound);
                }
                else
                {
                    LogError("Usage: status <powerId> <amount> [player|enemyIdx|all]", ErrorType.Syntax);
                }
                break;

            case "rmstatus":
                if (parts.Length > 1)
                {
                    string? targetArg = parts.Length > 2 ? parts[2] : null;
                    var targets = ResolveTargetCreatures(targetArg, out string? targetErr);
                    if (targetErr != null)
                    {
                        LogError(targetErr, ErrorType.Validation);
                        break;
                    }
                    int removed = 0;
                    foreach (var t in targets)
                    {
                        if (StatusDirector.RemoveStatus(t, parts[1])) removed++;
                    }
                    if (removed > 0)
                        LogToConsole($"[color=green]Removed status '{parts[1]}' from {removed} target(s).[/color]");
                    else
                        LogError($"Status '{parts[1]}' not found on target(s).", ErrorType.NotFound);
                }
                else
                {
                    LogError("Usage: rmstatus <powerId> [player|enemyIdx|all]", ErrorType.Syntax);
                }
                break;

            case "clearstatus":
                {
                    string? targetArg = parts.Length > 1 ? parts[1] : null;
                    var targets = ResolveTargetCreatures(targetArg, out string? targetErr);
                    if (targetErr != null)
                    {
                        LogError(targetErr, ErrorType.Validation);
                        break;
                    }
                    int cleared = 0;
                    foreach (var t in targets)
                    {
                        if (StatusDirector.ClearAllStatuses(t)) cleared++;
                    }
                    if (cleared > 0)
                        LogToConsole($"[color=green]Cleared all statuses from {cleared} target(s).[/color]");
                    else
                        LogError("Failed to clear statuses.", ErrorType.NotFound);
                }
                break;

            case "infpotions":
                CombatDirector.ToggleInfinitePotions();
                LogToConsole($"[color=cyan]Infinite Potions: {(RuntimeStateManager.InfinitePotionsEnabled ? "[color=green]ENABLED[/color]" : "[color=yellow]DISABLED[/color]")}[/color]");
                break;

            case "noexhaust":
                CombatDirector.ToggleNoCardExhaust();
                LogToConsole($"[color=cyan]No Card Exhaust: {(RuntimeStateManager.NoCardExhaustEnabled ? "[color=green]ENABLED[/color]" : "[color=yellow]DISABLED[/color]")}[/color]");
                break;

            case "bonusdraw":
                if (parts.Length > 1 && int.TryParse(parts[1], out int bonusDraw))
                {
                    int clamped = Math.Clamp(bonusDraw, 0, 10);
                    ConfigManager.Current.CombatSandbox.BonusDrawPerTurn = clamped;
                    ConfigManager.SaveConfig();
                    LogToConsole($"[color=green]Bonus draw per turn set to {clamped}.[/color]");
                }
                else
                {
                    LogToConsole($"[color=yellow]Current Bonus Draw Per Turn: {ConfigManager.Current.CombatSandbox.BonusDrawPerTurn}[/color]");
                    LogError("Usage: bonusdraw <0-10>", ErrorType.Syntax);
                }
                break;

            case "setdraw":
                if (parts.Length > 1)
                {
                    string arg = parts[1].ToLowerInvariant();
                    if (arg == "clear" || arg == "off" || arg == "none")
                    {
                        RuntimeStateManager.OverrideCardDrawCount = null;
                        LogToConsole("[color=green]Cleared per-turn card draw override.[/color]");
                    }
                    else if (int.TryParse(parts[1], out int drawOverride))
                    {
                        int clamped = Math.Max(0, drawOverride);
                        RuntimeStateManager.OverrideCardDrawCount = clamped;
                        LogToConsole($"[color=green]Per-turn card draw override set to {clamped}.[/color]");
                    }
                    else
                    {
                        LogError("Usage: setdraw <count|clear>", ErrorType.Syntax);
                    }
                }
                else
                {
                    string cur = RuntimeStateManager.OverrideCardDrawCount?.ToString() ?? "None";
                    LogToConsole($"[color=yellow]Current Draw Override: {cur}[/color]");
                    LogError("Usage: setdraw <count|clear>", ErrorType.Syntax);
                }
                break;

            case "infstars":
                CombatDirector.ToggleInfiniteStars();
                LogToConsole($"[color=cyan]Infinite Stars: {(RuntimeStateManager.InfiniteStarsEnabled ? "[color=green]ENABLED[/color]" : "[color=yellow]DISABLED[/color]")}[/color]");
                break;

            case "stars":
                if (parts.Length > 1 && int.TryParse(parts[1], out int starAmt))
                {
                    if (CombatDirector.AddStars(starAmt))
                        LogToConsole($"[color=green]Adjusted Stars by {starAmt}.[/color]");
                    else
                        LogError("Failed to adjust Stars (ensure player is in combat and amount != 0).", ErrorType.Validation);
                }
                else
                {
                    LogError("Usage: stars <amount>", ErrorType.Syntax);
                }
                break;

            case "keepblock":
                CombatDirector.ToggleKeepBlock();
                LogToConsole($"[color=cyan]Keep Block Between Turns: {(RuntimeStateManager.KeepBlockEnabled ? "[color=green]ENABLED[/color]" : "[color=yellow]DISABLED[/color]")}[/color]");
                break;

            case "noethereal":
                CombatDirector.ToggleNoEtherealExhaust();
                LogToConsole($"[color=cyan]No Ethereal Exhaust: {(RuntimeStateManager.NoEtherealExhaustEnabled ? "[color=green]ENABLED[/color]" : "[color=yellow]DISABLED[/color]")}[/color]");
                break;

            case "noafflict":
                CombatDirector.ToggleNoCardAfflictions();
                LogToConsole($"[color=cyan]No Card Afflictions: {(RuntimeStateManager.NoCardAfflictionsEnabled ? "[color=green]ENABLED[/color]" : "[color=yellow]DISABLED[/color]")}[/color]");
                break;

            case "block":
                if (parts.Length > 1 && int.TryParse(parts[1], out int blockAmt))
                {
                    string? targetArg = parts.Length > 2 ? parts[2] : null;
                    var targets = ResolveTargetCreatures(targetArg, out string? targetErr);
                    if (targetErr != null)
                    {
                        LogError(targetErr, ErrorType.Validation);
                        break;
                    }
                    int applied = 0;
                    foreach (var t in targets)
                    {
                        if (CombatDirector.AddBlock(t, blockAmt)) applied++;
                    }
                    if (applied > 0)
                        LogToConsole($"[color=green]Added {blockAmt} Block to {applied} target(s).[/color]");
                    else
                        LogError("Failed to add block (amount must be > 0 and target alive).", ErrorType.Validation);
                }
                else
                {
                    LogError("Usage: block <amount> [player|enemyIdx|all]", ErrorType.Syntax);
                }
                break;

            case "orbslot":
                if (parts.Length > 1 && int.TryParse(parts[1], out int orbSlotAmt))
                {
                    if (CombatDirector.AddOrbSlots(orbSlotAmt))
                        LogToConsole($"[color=green]Adjusted Orb slots by {orbSlotAmt}.[/color]");
                    else
                        LogError("Failed to adjust Orb slots (ensure player is in combat and amount != 0).", ErrorType.NotFound);
                }
                else
                {
                    LogError("Usage: orbslot <amount>", ErrorType.Syntax);
                }
                break;

            case "orb":
                if (parts.Length > 1)
                {
                    int orbCount = 1;
                    string orbQuery;
                    if (parts.Length > 2 && int.TryParse(parts[^1], out int parsedCount))
                    {
                        orbCount = Math.Clamp(parsedCount, 1, 20);
                        orbQuery = string.Join(" ", parts.Skip(1).Take(parts.Length - 2));
                    }
                    else
                    {
                        orbQuery = string.Join(" ", parts.Skip(1));
                    }

                    if (CombatDirector.ChannelOrb(orbQuery, orbCount))
                        LogToConsole($"[color=green]Channeled orb '{orbQuery}' x{orbCount}.[/color]");
                    else
                        LogError($"Failed to channel orb '{orbQuery}' (not found or player not in combat).", ErrorType.NotFound);
                }
                else
                {
                    LogError("Usage: orb <orbId> [count]", ErrorType.Syntax);
                }
                break;

            case "evoke":
                if (parts.Length > 1 && parts[1].Equals("all", StringComparison.OrdinalIgnoreCase))
                {
                    int perOrb = 1;
                    if (parts.Length > 2 && (!int.TryParse(parts[2], out perOrb) || perOrb <= 0))
                    {
                        LogError("Usage: evoke all [count]", ErrorType.Syntax);
                        break;
                    }
                    if (CombatDirector.EvokeAllOrbs(perOrb))
                        LogToConsole($"[color=green]Evoked all orbs x{Math.Clamp(perOrb, 1, 99)}.[/color]");
                    else
                        LogError("Failed to evoke orbs (no channeled orbs or not in combat).", ErrorType.NotFound);
                }
                else
                {
                    int evokeCount = 1;
                    bool keepOrb = false;
                    bool validArgs = true;
                    for (int i = 1; i < parts.Length; i++)
                    {
                        if (parts[i].Equals("keep", StringComparison.OrdinalIgnoreCase))
                        {
                            keepOrb = true;
                        }
                        else if (int.TryParse(parts[i], out int parsedEvoke) && parsedEvoke > 0)
                        {
                            evokeCount = parsedEvoke;
                        }
                        else
                        {
                            validArgs = false;
                            break;
                        }
                    }

                    if (!validArgs)
                    {
                        LogError("Usage: evoke [count|all] [keep|count]", ErrorType.Syntax);
                        break;
                    }

                    if (CombatDirector.EvokeNextOrb(evokeCount, keepOrb))
                        LogToConsole($"[color=green]Evoked next orb x{Math.Clamp(evokeCount, 1, 99)}{(keepOrb ? " (kept)" : "")}.[/color]");
                    else
                        LogError("Failed to evoke orb (no channeled orbs or not in combat).", ErrorType.NotFound);
                }
                break;

            case "summon":
                if (parts.Length > 1 && int.TryParse(parts[1], out int summonAmt))
                {
                    if (CombatDirector.SummonOsty(summonAmt))
                        LogToConsole($"[color=green]Summoned Osty ({summonAmt}).[/color]");
                    else
                        LogError("Failed to summon Osty (ensure amount > 0 and player is in combat).", ErrorType.Validation);
                }
                else
                {
                    LogError("Usage: summon <amount>", ErrorType.Syntax);
                }
                break;

            case "forcegold":
                if (parts.Length > 1)
                {
                    string arg = parts[1].ToLowerInvariant();
                    if (arg == "clear" || arg == "off" || arg == "none")
                    {
                        RuntimeStateManager.ForcedGoldDropAmount = null;
                        LogToConsole("[color=green]Cleared forced gold drop amount.[/color]");
                    }
                    else if (int.TryParse(parts[1], out int fgAmt))
                    {
                        int clamped = Math.Max(0, fgAmt);
                        RuntimeStateManager.ForcedGoldDropAmount = clamped;
                        LogToConsole($"[color=green]Forced gold drop amount set to {clamped}.[/color]");
                    }
                    else
                    {
                        LogError("Usage: forcegold <amount|clear>", ErrorType.Syntax);
                    }
                }
                else
                {
                    string cur = RuntimeStateManager.ForcedGoldDropAmount?.ToString() ?? "None";
                    LogToConsole($"[color=yellow]Current Forced Gold Drop: {cur}[/color]");
                    LogError("Usage: forcegold <amount|clear>", ErrorType.Syntax);
                }
                break;

            case "enemyhp":
                if (parts.Length > 1 && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float eHpMult))
                {
                    float clamped = Math.Max(0.01f, eHpMult);
                    ConfigManager.Current.PreRunTweaks.EnemyHealthMultiplier = clamped;
                    if (RunTweaksSaveManager.ActiveSnapshot?.PreRunTweaks != null)
                    {
                        RunTweaksSaveManager.ActiveSnapshot.PreRunTweaks.EnemyHealthMultiplier = clamped;
                        RunTweaksSaveManager.EnsureActiveRunMarkedCustomIfNeeded();
                        RunTweaksSaveManager.SaveActiveSnapshot();
                    }
                    ConfigManager.SaveConfig();
                    GameHelper.RescaleActiveMonstersHp();
                    LogToConsole($"[color=green]Enemy health multiplier set to {clamped:F2}x.[/color]");
                }
                else
                {
                    LogToConsole($"[color=yellow]Current Enemy Health Multiplier: {RuntimeStateManager.GetEffectiveEnemyHealthMultiplier():F2}x[/color]");
                    LogError("Usage: enemyhp <multiplier>", ErrorType.Syntax);
                }
                break;

            case "enemydmg":
                if (parts.Length > 1 && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float eDmgMult))
                {
                    float clamped = Math.Max(0f, eDmgMult);
                    ConfigManager.Current.PreRunTweaks.EnemyDamageMultiplier = clamped;
                    if (RunTweaksSaveManager.ActiveSnapshot?.PreRunTweaks != null)
                    {
                        RunTweaksSaveManager.ActiveSnapshot.PreRunTweaks.EnemyDamageMultiplier = clamped;
                        RunTweaksSaveManager.EnsureActiveRunMarkedCustomIfNeeded();
                        RunTweaksSaveManager.SaveActiveSnapshot();
                    }
                    ConfigManager.SaveConfig();
                    CombatDirector.RefreshCombatIntents();
                    LogToConsole($"[color=green]Enemy damage multiplier set to {clamped:F2}x.[/color]");
                }
                else
                {
                    LogToConsole($"[color=yellow]Current Enemy Damage Multiplier: {RuntimeStateManager.GetEffectiveEnemyDamageMultiplier():F2}x[/color]");
                    LogError("Usage: enemydmg <multiplier>", ErrorType.Syntax);
                }
                break;

            case "enemydef":
                if (parts.Length > 1 && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float eDefMult))
                {
                    float clamped = Math.Max(0f, eDefMult);
                    ConfigManager.Current.PreRunTweaks.EnemyDefendMultiplier = clamped;
                    if (RunTweaksSaveManager.ActiveSnapshot?.PreRunTweaks != null)
                    {
                        RunTweaksSaveManager.ActiveSnapshot.PreRunTweaks.EnemyDefendMultiplier = clamped;
                        RunTweaksSaveManager.EnsureActiveRunMarkedCustomIfNeeded();
                        RunTweaksSaveManager.SaveActiveSnapshot();
                    }
                    ConfigManager.SaveConfig();
                    CombatDirector.RefreshCombatIntents();
                    LogToConsole($"[color=green]Enemy defend multiplier set to {clamped:F2}x.[/color]");
                }
                else
                {
                    LogToConsole($"[color=yellow]Current Enemy Defend Multiplier: {RuntimeStateManager.GetEffectiveEnemyDefendMultiplier():F2}x[/color]");
                    LogError("Usage: enemydef <multiplier>", ErrorType.Syntax);
                }
                break;

            case "upgradeall":
                {
                    int count = CardDirector.UpgradeAllCardsInDeck();
                    LogToConsole($"[color=green]Upgraded {count} card(s) in Master Deck.[/color]");
                }
                break;

            case "removecurses":
                {
                    int count = CardDirector.RemoveAllCursesAndStatuses();
                    LogToConsole($"[color=green]Removed {count} Curse/Status card(s).[/color]");
                }
                break;

            case "eventnow":
                if (parts.Length > 1)
                {
                    EventDirector.ForceImmediateEvent(parts[1]);
                    SetConsoleVisibility(false);
                    LogToConsole($"[color=green]Forced immediate event '{parts[1]}'.[/color]");
                }
                else
                {
                    LogError("Usage: eventnow <event_id>", ErrorType.Syntax);
                }
                break;

            case "fight":
                if (parts.Length > 1)
                {
                    string encId = string.Join(" ", parts.Skip(1));
                    if (GameHelper.StartEncounter(encId))
                    {
                        SetConsoleVisibility(false);
                        LogToConsole($"[color=green]Started encounter '{encId}'.[/color]");
                    }
                    else
                    {
                        LogError($"Failed to start encounter '{encId}'. Ensure you are in an active run.", ErrorType.NotFound);
                    }
                }
                else
                {
                    LogError("Usage: fight <encounter_id>", ErrorType.Syntax);
                }
                break;

            case "setboss":
                if (parts.Length > 1)
                {
                    string bossId = string.Join(" ", parts.Skip(1));
                    if (GameHelper.SetActBoss(bossId))
                    {
                        LogToConsole($"[color=green]Act boss set to '{bossId}'.[/color]");
                    }
                    else
                    {
                        LogError($"Failed to set act boss to '{bossId}'. Ensure it is a valid Boss encounter in an active run.", ErrorType.Validation);
                    }
                }
                else
                {
                    LogError("Usage: setboss <encounter_id>", ErrorType.Syntax);
                }
                break;

            case "restsite":
                if (GameHelper.OpenRestSite())
                {
                    SetConsoleVisibility(false);
                    LogToConsole("[color=green]Opened Rest Site room.[/color]");
                }
                else
                {
                    LogError("Failed to open Rest Site. Ensure you are in an active run.", ErrorType.NotFound);
                }
                break;

            case "treasure":
                if (GameHelper.OpenTreasureRoom())
                {
                    SetConsoleVisibility(false);
                    LogToConsole("[color=green]Opened Treasure room.[/color]");
                }
                else
                {
                    LogError("Failed to open Treasure room. Ensure you are in an active run.", ErrorType.NotFound);
                }
                break;

            case "speed":
                if (parts.Length > 1 && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float spd))
                {
                    float normalized = RuntimeStateManager.SetGameSpeed(spd);
                    if (Math.Abs(normalized - 1.0f) > 0.05f)
                    {
                        _lastNonDefaultGameSpeed = normalized;
                    }
                    ConfigManager.SaveConfig();
                    LogToConsole($"[color=green]Game speed set to {normalized:F2}x.[/color]");
                }
                else
                {
                    LogToConsole($"[color=yellow]Current Game Speed: {ConfigManager.Current.PreRunTweaks.GameSpeedMultiplier:F2}x[/color]");
                    LogError("Usage: speed <0.5-4.0>", ErrorType.Syntax);
                }
                break;

            case "clear":
                ClearLog();
                break;

            case "lag":
                if (parts.Length > 1)
                {
                    if (parts[1].Equals("on", StringComparison.OrdinalIgnoreCase))
                        ModLogger.LagDeduplicationEnabled = true;
                    else if (parts[1].Equals("off", StringComparison.OrdinalIgnoreCase))
                        ModLogger.LagDeduplicationEnabled = false;
                    else if (parts[1].Equals("status", StringComparison.OrdinalIgnoreCase))
                    {
                        LogToConsole($"[color=cyan]Lag deduplication filter is currently {(ModLogger.LagDeduplicationEnabled ? "ENABLED" : "DISABLED")}.[/color]");
                        break;
                    }
                }
                else
                {
                    ModLogger.LagDeduplicationEnabled = !ModLogger.LagDeduplicationEnabled;
                }
                LogToConsole($"[color=cyan]Lag deduplication filter is now {(ModLogger.LagDeduplicationEnabled ? "ENABLED (consecutive duplicate logs collapsed)" : "DISABLED (all raw logs emitted)")}.[/color]");
                break;

            case "reset":
                RuntimeStateManager.ResetSessionState();
                LogToConsole("[color=green]Session cheats reset to default state.[/color]");
                break;

            default:
                GameHelper.ExecuteConsoleCommand(trimmed);
                LogColored($"Dispatched '{trimmed}' to engine command processor.", "gray");
                break;
        }
    }

    private void ExecuteLoadoutCommand(string[] parts)
    {
        const string usage = "Usage: loadout <list|save <name>|load <name> [replace|append]|delete <name>|export <name>|import <code> [replace|append]>";
        if (parts.Length < 2)
        {
            LogError(usage, ErrorType.Syntax);
            return;
        }

        string sub = parts[1].ToLowerInvariant();
        string loadoutsPath = ConfigManager.GetLoadoutsFilePath();

        switch (sub)
        {
            case "list":
                {
                    var names = LoadoutStore.List(loadoutsPath, ModLogger.Error);
                    if (names.Count == 0)
                    {
                        LogToConsole("[color=yellow]No saved build loadouts found.[/color]");
                        break;
                    }

                    var lines = new List<string> { $"[color=cyan]Saved Loadouts ({names.Count}):[/color]" };
                    foreach (var n in names)
                    {
                        var l = LoadoutStore.Get(loadoutsPath, n, ModLogger.Error);
                        string summary = l != null ? LoadoutDirector.FormatLoadoutSummary(l) : "(unreadable)";
                        lines.Add($"  • [color=white]{n}[/color] — {summary}");
                    }
                    LogToConsole(string.Join("\n", lines));
                    break;
                }

            case "save":
                {
                    if (parts.Length < 3)
                    {
                        LogError("Usage: loadout save <name>", ErrorType.Syntax);
                        break;
                    }

                    string name = string.Join(" ", parts.Skip(2)).Trim();
                    var captured = LoadoutDirector.CaptureCurrentBuild(name);
                    if (captured == null)
                    {
                        LogError("Cannot save loadout: no active run detected.", ErrorType.NotFound);
                        break;
                    }

                    if (LoadoutStore.Save(loadoutsPath, name, captured, ModLogger.Error))
                        LogToConsole($"[color=green]Saved loadout '{name}' ({LoadoutDirector.FormatLoadoutSummary(captured)}).[/color]");
                    else
                        LogError($"Failed to save loadout '{name}'. Check logs.", ErrorType.Validation);
                    break;
                }

            case "load":
                {
                    if (parts.Length < 3)
                    {
                        LogError("Usage: loadout load <name> [replace|append]", ErrorType.Syntax);
                        break;
                    }

                    bool replaceExisting = true;
                    string name;
                    string lastArg = parts[^1].ToLowerInvariant();
                    if (parts.Length >= 4 && (lastArg == "replace" || lastArg == "append"))
                    {
                        replaceExisting = lastArg == "replace";
                        name = string.Join(" ", parts.Skip(2).Take(parts.Length - 3)).Trim();
                    }
                    else
                    {
                        name = string.Join(" ", parts.Skip(2)).Trim();
                    }

                    var loadout = LoadoutStore.Get(loadoutsPath, name, ModLogger.Error);
                    if (loadout == null)
                    {
                        LogError($"Loadout '{name}' not found.", ErrorType.NotFound);
                        break;
                    }

                    if (GameHelper.GetActivePlayer() == null)
                    {
                        LogError("Cannot apply loadout: no active run detected.", ErrorType.NotFound);
                        break;
                    }

                    LoadoutDirector.ApplyLoadout(loadout, new LoadoutApplyOptions { ReplaceExisting = replaceExisting });
                    LogToConsole($"[color=green]Applying loadout '{loadout.Name}' ({(replaceExisting ? "replace" : "append")}) — {LoadoutDirector.FormatLoadoutSummary(loadout)}.[/color]");
                    break;
                }

            case "delete":
            case "rm":
                {
                    if (parts.Length < 3)
                    {
                        LogError("Usage: loadout delete <name>", ErrorType.Syntax);
                        break;
                    }

                    string name = string.Join(" ", parts.Skip(2)).Trim();
                    if (LoadoutStore.Delete(loadoutsPath, name, ModLogger.Error))
                        LogToConsole($"[color=green]Deleted loadout '{name}'.[/color]");
                    else
                        LogError($"Loadout '{name}' not found or could not be deleted.", ErrorType.NotFound);
                    break;
                }

            case "export":
                {
                    if (parts.Length < 3)
                    {
                        LogError("Usage: loadout export <name>", ErrorType.Syntax);
                        break;
                    }

                    string name = string.Join(" ", parts.Skip(2)).Trim();
                    var loadout = LoadoutStore.Get(loadoutsPath, name, ModLogger.Error);
                    if (loadout == null)
                    {
                        LogError($"Loadout '{name}' not found.", ErrorType.NotFound);
                        break;
                    }

                    string code = LoadoutCodec.Encode(loadout);
                    DisplayServer.ClipboardSet(code);
                    LogToConsole($"[color=green]Exported '{loadout.Name}' ({code.Length} chars) and copied to clipboard.[/color]");
                    break;
                }

            case "import":
                {
                    if (parts.Length < 3)
                    {
                        LogError("Usage: loadout import <code> [replace|append]", ErrorType.Syntax);
                        break;
                    }

                    bool replaceExisting = true;
                    if (parts.Length >= 4)
                    {
                        string mode = parts[^1].ToLowerInvariant();
                        if (mode == "replace") replaceExisting = true;
                        else if (mode == "append") replaceExisting = false;
                        else
                        {
                            LogError("Usage: loadout import <code> [replace|append]", ErrorType.Syntax);
                            break;
                        }
                    }

                    if (!LoadoutCodec.TryDecode(parts[2], out var decoded, out string err) || decoded == null)
                    {
                        LogError($"Invalid loadout code: {err}", ErrorType.Validation);
                        break;
                    }

                    if (GameHelper.GetActivePlayer() == null)
                    {
                        LogError("Cannot apply imported loadout: no active run detected.", ErrorType.NotFound);
                        break;
                    }

                    LoadoutDirector.ApplyLoadout(decoded, new LoadoutApplyOptions { ReplaceExisting = replaceExisting });
                    LogToConsole($"[color=green]Importing '{decoded.Name}' ({(replaceExisting ? "replace" : "append")}) — {LoadoutDirector.FormatLoadoutSummary(decoded)}.[/color]");
                    break;
                }

            default:
                LogError(usage, ErrorType.Syntax);
                break;
        }
    }

    private static List<Creature> ResolveTargetCreatures(string? targetArg, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(targetArg) ||
            targetArg.Equals("player", StringComparison.OrdinalIgnoreCase) ||
            targetArg.Equals("p", StringComparison.OrdinalIgnoreCase) ||
            targetArg.Equals("self", StringComparison.OrdinalIgnoreCase))
        {
            var playerCreature = GameHelper.GetActivePlayer()?.Creature;
            if (playerCreature == null)
            {
                error = "No active player creature found.";
                return new List<Creature>();
            }
            return new List<Creature> { playerCreature };
        }

        var enemies = GameHelper.GetActiveCombatEnemies();
        if (enemies == null || enemies.Count == 0)
        {
            error = "No active combat enemies found.";
            return new List<Creature>();
        }

        if (targetArg.Equals("all", StringComparison.OrdinalIgnoreCase) ||
            targetArg.Equals("enemies", StringComparison.OrdinalIgnoreCase))
        {
            var alive = enemies.Where(e => e != null && !e.IsDead).ToList();
            if (alive.Count == 0)
            {
                error = "No alive combat enemies found.";
            }
            return alive;
        }

        if (int.TryParse(targetArg, out int idx))
        {
            if (idx < 0 || idx >= enemies.Count)
            {
                error = $"Enemy index {idx} out of range (valid: 0..{enemies.Count - 1}).";
                return new List<Creature>();
            }
            var target = enemies[idx];
            if (target == null || target.IsDead)
            {
                error = $"Enemy at index {idx} is dead or unavailable.";
                return new List<Creature>();
            }
            return new List<Creature> { target };
        }

        error = $"Invalid target '{targetArg}'. Expected 'player', 'all', or enemy index (0..{enemies.Count - 1}).";
        return new List<Creature>();
    }

    private const int MaxConsoleLogLines = 500;

}
