using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using Godot;
using AIOTweaks.Core.Logging;
using MegaCrit.Sts2.Core.DevConsole;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Debug;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;

using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Map;
using AIOTweaks.Core.Config;
using AIOTweaks.Hooks;

namespace AIOTweaks.Core;

public static partial class GameHelper
{
    private static readonly FieldInfo? DevConsoleField = typeof(NDevConsole).GetField("_devConsole", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo? RunStateField = typeof(NRun).GetField("_state", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly PropertyInfo? RunManagerStateProp = typeof(RunManager).GetProperty("State", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo? CombatTrackerStateField = typeof(CombatStateTracker).GetField("_state", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo? GoldRewardAmountField = typeof(GoldReward).GetField("<Amount>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo? NPlayerHandCombatStateField = typeof(MegaCrit.Sts2.Core.Nodes.Combat.NPlayerHand).GetField("_combatState", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo? NCreatureStateDisplayField = typeof(MegaCrit.Sts2.Core.Nodes.Combat.NCreature).GetField("_stateDisplay", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly Dictionary<Type, MethodInfo?> IntentUpdateVisualsMethods = new();
    private static readonly Dictionary<string, (Key? Key, MouseButton? Mouse)> HotkeyCache = new(StringComparer.Ordinal);
    private static readonly object HotkeyCacheLock = new();


    public static void ExecuteConsoleCommand(string command)
    {
        if (string.IsNullOrWhiteSpace(command)) return;

        ModLogger.Verbose("GameHelper", $"Dispatching engine console command: '{command}'");
        try
        {
            if (NDevConsole.Instance != null && DevConsoleField != null)
            {
                if (DevConsoleField.GetValue(NDevConsole.Instance) is DevConsole devConsole)
                {
                    devConsole.ProcessCommand(command);
                    ModLogger.Debug($"Executed DevConsole command: '{command}'");
                    return;
                }
            }
            ModLogger.Verbose("GameHelper", "NDevConsole.Instance or DevConsole field unavailable for direct command dispatch.");
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"ExecuteConsoleCommand notice: {ex.Message}");
        }
    }

    public static Player? GetActivePlayer()
    {
        try
        {
            if (RunManager.Instance != null && RunManagerStateProp != null)
            {
                if (RunManagerStateProp.GetValue(RunManager.Instance) is RunState runState && runState.Players is { Count: > 0 } runPlayers)
                {
                    var player = LocalContext.GetMe(runPlayers) ?? runPlayers[0];
                    if (player != null)
                    {
                        return player;
                    }
                }
            }

            if (CombatManager.Instance?.StateTracker != null && CombatTrackerStateField != null)
            {
                if (CombatTrackerStateField.GetValue(CombatManager.Instance.StateTracker) is CombatState combatState && combatState.Players is { Count: > 0 } combatPlayers)
                {
                    var player = LocalContext.GetMe(combatPlayers) ?? combatPlayers[0];
                    if (player != null)
                    {
                        return player;
                    }
                }
            }

            if (MegaCrit.Sts2.Core.Nodes.Combat.NPlayerHand.Instance != null)
            {
                if (NPlayerHandCombatStateField?.GetValue(MegaCrit.Sts2.Core.Nodes.Combat.NPlayerHand.Instance) is CombatState handCombatState && handCombatState.Players is { Count: > 0 } handPlayers)
                {
                    var player = LocalContext.GetMe(handPlayers) ?? handPlayers[0];
                    if (player != null)
                    {
                        return player;
                    }
                }
            }

            if (NRun.Instance != null && RunStateField != null)
            {
                if (RunStateField.GetValue(NRun.Instance) is RunState runState && runState.Players is { Count: > 0 } nrunPlayers)
                {
                    var player = LocalContext.GetMe(nrunPlayers) ?? nrunPlayers[0];
                    if (player != null)
                    {
                        return player;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetActivePlayer notice: {ex.Message}");
        }

        return null;
    }

    public static CombatState? GetCombatState()
    {
        try
        {
            if (CombatManager.Instance?.StateTracker != null && CombatTrackerStateField != null)
            {
                return CombatTrackerStateField.GetValue(CombatManager.Instance.StateTracker) as CombatState;
            }
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetCombatState notice: {ex.Message}");
        }
        return null;
    }

    public static IReadOnlyList<Creature>? GetActiveCombatEnemies()
    {
        try
        {
            var combatState = GetCombatState();
            if (combatState != null)
            {
                return combatState.Enemies;
            }
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetActiveCombatEnemies notice: {ex.Message}");
        }
        return null;
    }

    public static void SetGoldRewardAmount(GoldReward reward, int amount)
    {
        ModLogger.Verbose("GameHelper", $"SetGoldRewardAmount: setting amount to {amount}");
        try
        {
            GoldRewardAmountField?.SetValue(reward, amount);
            ModLogger.Debug($"Set GoldReward backing field amount to: {amount}");
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"SetGoldRewardAmount notice: {ex.Message}");
        }
    }

    private static readonly FieldInfo? RunStateGameModeField = typeof(RunState).GetField("<GameMode>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo? RunStateIsCustomGameField = typeof(RunState).GetField("<IsCustomGame>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly PropertyInfo? RunRngSetSeedProp = typeof(RunRngSet).GetProperty("Seed", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly ConstructorInfo? RngUlongCtor = typeof(MegaCrit.Sts2.Core.Random.Rng).GetConstructor(new[] { typeof(ulong), typeof(string) });
    private static readonly ConstructorInfo? RngUintCtor = typeof(MegaCrit.Sts2.Core.Random.Rng).GetConstructor(new[] { typeof(uint), typeof(string) });
    private static readonly MethodInfo? RunRngSetMockUlongMethod = typeof(RunRngSet).GetMethod("MockRng", new[] { typeof(MegaCrit.Sts2.Core.Entities.Rngs.RunRngType), typeof(ulong) });
    private static readonly MethodInfo? RunRngSetMockUintMethod = typeof(RunRngSet).GetMethod("MockRng", new[] { typeof(MegaCrit.Sts2.Core.Entities.Rngs.RunRngType), typeof(uint) });
    private static readonly MethodInfo? CreatureLoseHpBoolMethod = typeof(Creature).GetMethod("LoseHpInternal", new[] { typeof(decimal), typeof(bool) });
    private static readonly MethodInfo? CreatureLoseHpPropMethod = typeof(Creature).GetMethod("LoseHpInternal", new[] { typeof(decimal), typeof(MegaCrit.Sts2.Core.ValueProps.ValueProp) });

    // Reflects RunRngSet.Seed across uint (stable) and ulong (v0.113.0+ beta) to avoid JIT MissingMethodException.
    public static ulong? GetRunSeed(RunRngSet? rng)
    {
        if (rng == null || RunRngSetSeedProp == null) return null;
        object? value = RunRngSetSeedProp.GetValue(rng);
        return value != null ? Convert.ToUInt64(value) : null;
    }

    // Invokes Rng(ulong/uint, string) via reflection so stable (uint) and beta (ulong) builds share one binary.
    public static MegaCrit.Sts2.Core.Random.Rng CreateRng(ulong seed, string? context = null)
    {
        if (RngUlongCtor != null)
        {
            return (MegaCrit.Sts2.Core.Random.Rng)RngUlongCtor.Invoke(new object?[] { seed, context });
        }
        if (RngUintCtor != null)
        {
            return (MegaCrit.Sts2.Core.Random.Rng)RngUintCtor.Invoke(new object?[] { (uint)seed, context });
        }
        throw new MissingMethodException(nameof(MegaCrit.Sts2.Core.Random.Rng), ".ctor(uint/ulong, string)");
    }

    // Invokes RunRngSet.MockRng via reflection across uint (stable) and ulong (v0.113.0+ beta).
    public static void MockRunRng(RunRngSet? rng, MegaCrit.Sts2.Core.Entities.Rngs.RunRngType rngType, ulong seed)
    {
        if (rng == null) return;
        if (RunRngSetMockUlongMethod != null)
        {
            RunRngSetMockUlongMethod.Invoke(rng, new object[] { rngType, seed });
            return;
        }
        if (RunRngSetMockUintMethod != null)
        {
            RunRngSetMockUintMethod.Invoke(rng, new object[] { rngType, (uint)seed });
            return;
        }
        throw new MissingMethodException(nameof(RunRngSet), "MockRng(RunRngType, uint/ulong)");
    }

    // Cross-version bridge: StS2 changed Creature.LoseHpInternal(decimal, ValueProp) to (decimal, bool dryRun).
    public static void LoseHpInternal(Creature creature, decimal amount)
    {
        if (CreatureLoseHpBoolMethod != null)
            CreatureLoseHpBoolMethod.Invoke(creature, new object[] { amount, false });
        else if (CreatureLoseHpPropMethod != null)
            CreatureLoseHpPropMethod.Invoke(creature, new object[] { amount, MegaCrit.Sts2.Core.ValueProps.ValueProp.Unpowered });
    }

    public static void MarkRunStateCustom(RunState? runState)
    {
        if (runState == null) return;

        try
        {
            // v0.113.0+ (beta): RunState tracks custom mode via IsCustomGame bool alongside GameMode (Standard/Blitz/Dread)
            if (RunStateIsCustomGameField != null)
            {
                bool alreadyCustom = RunStateIsCustomGameField.GetValue(runState) is bool b && b;
                if (!alreadyCustom)
                {
                    RunStateIsCustomGameField.SetValue(runState, true);
                    ModLogger.Debug("GameHelper: Switched active RunState to IsCustomGame = true.");
                }
                return;
            }

            // v0.111.x and earlier (main): GameMode.Custom enum value
            if (runState.GameMode == GameMode.Standard && Enum.TryParse(typeof(GameMode), "Custom", out var customMode) && customMode != null)
            {
                RunStateGameModeField?.SetValue(runState, customMode);
                ModLogger.Debug("GameHelper: Switched active RunState to GameMode.Custom.");
            }
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"MarkRunStateCustom error: {ex.Message}");
        }
    }

    public static void EnsureCustomRunMode()
    {
        try
        {
            var player = GetActivePlayer();
            if (player?.RunState is RunState runState)
            {
                MarkRunStateCustom(runState);
            }
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"EnsureCustomRunMode error: {ex.Message}");
        }
    }

    /// <summary>
    /// Reads the current player's baseline Max Energy from the active game/player instance.
    /// Falls back to PreRunTweaksConfig or default 3 if not in an active run.
    /// </summary>
    public static int GetPlayerMaxEnergy()
    {
        try
        {
            var player = GetActivePlayer();
            if (player != null)
            {
                return player.MaxEnergy;
            }
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetPlayerMaxEnergy error: {ex.Message}");
        }

        return ConfigManager.Current.PreRunTweaks.MaxEnergy;
    }

    /// <summary>
    /// Updates the player's Max Energy in real-time, syncing both the player entity, in-combat energy, UI, and config.
    /// </summary>
    public static void SetPlayerMaxEnergy(int maxEnergy)
    {
        maxEnergy = Math.Max(1, maxEnergy);
        ConfigManager.Current.PreRunTweaks.MaxEnergy = maxEnergy;
        if (AIOTweaks.Hooks.RunTweaksSaveManager.ActiveSnapshot?.PreRunTweaks != null)
        {
            AIOTweaks.Hooks.RunTweaksSaveManager.ActiveSnapshot.PreRunTweaks.MaxEnergy = maxEnergy;
            if (maxEnergy != 3 || AIOTweaks.Hooks.RunTweaksSaveManager.IsCustomRun(AIOTweaks.Hooks.RunTweaksSaveManager.ActiveSnapshot.PreRunTweaks))
            {
                AIOTweaks.Hooks.RunTweaksSaveManager.EnsureActiveRunMarkedCustomIfNeeded();
            }
            AIOTweaks.Hooks.RunTweaksSaveManager.SaveActiveSnapshot();
        }

        try
        {
            var player = GetActivePlayer();
            if (player != null)
            {
                int oldMax = player.MaxEnergy;
                player.MaxEnergy = maxEnergy;
                ModLogger.Info($"GameHelper: Set active player MaxEnergy to {maxEnergy} (was {oldMax}).");

                if (player.PlayerCombatState != null)
                {
                    int delta = maxEnergy - oldMax;
                    if (delta > 0)
                    {
                        player.PlayerCombatState.Energy = Math.Min(player.PlayerCombatState.Energy + delta, player.PlayerCombatState.MaxEnergy);
                    }
                    else if (delta < 0)
                    {
                        player.PlayerCombatState.Energy = Math.Min(player.PlayerCombatState.Energy, player.PlayerCombatState.MaxEnergy);
                    }
                }
            }

            RefreshEnergyUi();
            RefreshAllVisibleCards();
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"SetPlayerMaxEnergy error: {ex.Message}");
        }
    }

    /// <summary>
    /// Forces real-time refresh of in-combat energy counters and UI displays on screen.
    /// </summary>
    public static void RefreshEnergyUi()
    {
        try
        {
            var tree = (SceneTree)Engine.GetMainLoop();
            if (tree?.Root != null)
            {
                RefreshEnergyCounterNodes(tree.Root);
            }
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"RefreshEnergyUi error: {ex.Message}");
        }
    }

    private static readonly MethodInfo? EnergyCounterRefreshLabelMethod = typeof(MegaCrit.Sts2.Core.Nodes.Combat.NEnergyCounter).GetMethod("RefreshLabel", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

    private static void RefreshEnergyCounterNodes(Node node)
    {
        if (node == null || !GodotObject.IsInstanceValid(node)) return;

        if (node is MegaCrit.Sts2.Core.Nodes.Combat.NEnergyCounter energyCounter && GodotObject.IsInstanceValid(energyCounter) && energyCounter.IsInsideTree())
        {
            try
            {
                EnergyCounterRefreshLabelMethod?.Invoke(energyCounter, null);
            }
            catch { }
        }

        int childCount = node.GetChildCount();
        for (int i = 0; i < childCount; i++)
        {
            var child = node.GetChild(i);
            if (child != null && GodotObject.IsInstanceValid(child))
            {
                RefreshEnergyCounterNodes(child);
            }
        }
    }

    /// <summary>
    /// Refreshes the visuals, description, and dynamic variable previews (including damage) on all active cards on screen in real time.
    /// </summary>
    public static void RefreshAllVisibleCards()
    {
        try
        {
            HashSet<MegaCrit.Sts2.Core.Nodes.Cards.NCard>? updatedCards = null;
            if (MegaCrit.Sts2.Core.Nodes.Combat.NPlayerHand.Instance != null)
            {
                var hand = MegaCrit.Sts2.Core.Nodes.Combat.NPlayerHand.Instance;
                var activeHolders = hand.ActiveHolders;
                if (activeHolders != null)
                {
                    updatedCards = new HashSet<MegaCrit.Sts2.Core.Nodes.Cards.NCard>();
                    foreach (var holder in activeHolders)
                    {
                        var card = holder?.CardNode;
                        if (card != null && GodotObject.IsInstanceValid(card) && card.IsInsideTree() && updatedCards.Add(card))
                        {
                            card.UpdateVisuals(card.DisplayingPile, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
                        }
                    }
                }
            }

            var runRoot = NRun.Instance as Node ?? ((SceneTree)Engine.GetMainLoop())?.Root;
            if (runRoot != null && GodotObject.IsInstanceValid(runRoot))
            {
                RefreshCardsInNode(runRoot, updatedCards);
            }
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"RefreshAllVisibleCards error: {ex.Message}");
        }
    }

    private static void RefreshCardsInNode(Node node, HashSet<MegaCrit.Sts2.Core.Nodes.Cards.NCard>? updatedCards)
    {
        if (node == null || !GodotObject.IsInstanceValid(node)) return;

        if (node is MegaCrit.Sts2.Core.Nodes.Cards.NCard ncard && GodotObject.IsInstanceValid(ncard) && ncard.IsInsideTree())
        {
            if (updatedCards == null || updatedCards.Add(ncard))
            {
                try
                {
                    ncard.UpdateVisuals(ncard.DisplayingPile, MegaCrit.Sts2.Core.Entities.Cards.CardPreviewMode.Normal);
                }
                catch { }
            }
        }

        int childCount = node.GetChildCount();
        for (int i = 0; i < childCount; i++)
        {
            var child = node.GetChild(i);
            if (child != null && GodotObject.IsInstanceValid(child))
            {
                RefreshCardsInNode(child, updatedCards);
            }
        }
    }

    private static Control? _prevScreenShakeTarget = null;

    private static void RestoreScreenShakeTarget()
    {
        try
        {
            if (_prevScreenShakeTarget != null && GodotObject.IsInstanceValid(_prevScreenShakeTarget) && _prevScreenShakeTarget.IsValid())
            {
                NGame.Instance?.SetScreenShakeTarget(_prevScreenShakeTarget);
                ModLogger.Verbose("GameHelper", "Restored previous ScreenShakeTarget.");
            }
            else
            {
                if (NCombatRoom.Instance != null && GodotObject.IsInstanceValid(NCombatRoom.Instance) && NCombatRoom.Instance.SceneContainer != null)
                {
                    NGame.Instance?.SetScreenShakeTarget(NCombatRoom.Instance.SceneContainer);
                    ModLogger.Verbose("GameHelper", "Restored ScreenShakeTarget to NCombatRoom.Instance.SceneContainer.");
                }
                else if (NRun.Instance?.EventRoom != null && GodotObject.IsInstanceValid(NRun.Instance.EventRoom))
                {
                    var eventContainer = NRun.Instance.EventRoom.GetNodeOrNull<Control>("EventContainer")
                                      ?? NRun.Instance.EventRoom.GetNodeOrNull<Control>("%EventContainer")
                                      ?? NRun.Instance.EventRoom.FindChild("EventContainer", true, false) as Control;
                    if (eventContainer != null)
                    {
                        NGame.Instance?.SetScreenShakeTarget(eventContainer);
                        ModLogger.Verbose("GameHelper", "Restored ScreenShakeTarget to NRun.Instance.EventRoom.EventContainer.");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            ModLogger.Error("Error in RestoreScreenShakeTarget", ex);
        }
        finally
        {
            _prevScreenShakeTarget = null;
        }
    }

    /// <summary>
    /// Completely tears down the standalone shop overlay, restores screen shake target,
    /// releases stale GUI focus, refreshes ActiveScreenContext, and ensures combat UI is enabled.
    /// </summary>
    public static void CleanUpShopOverlay(CanvasLayer? canvasLayer, NProceedButton? proceedButton, NMerchantInventory? inventoryNode)
    {
        try
        {
            if (proceedButton != null && GodotObject.IsInstanceValid(proceedButton))
            {
                try { proceedButton.Disable(); } catch { }
            }

            if (canvasLayer != null && GodotObject.IsInstanceValid(canvasLayer))
            {
                if (canvasLayer.GetParent() != null)
                {
                    canvasLayer.GetParent().RemoveChild(canvasLayer);
                }
                canvasLayer.QueueFree();
            }

            // Restore screen shake target to prevent screen shake breaking after shop closes
            RestoreScreenShakeTarget();

            try
            {
                var tree = Engine.GetMainLoop() as SceneTree;
                tree?.Root?.GetViewport()?.GuiReleaseFocus();
            }
            catch { }

            // Refresh active screen context so subsequent screens (like card selection overlays) become current
            try
            {
                ActiveScreenContext.Instance?.Update();
            }
            catch { }

            // Ensure combat room UI is re-enabled if in combat
            try
            {
                if (CombatManager.Instance != null && CombatManager.Instance.IsInProgress)
                {
                    NCombatRoom.Instance?.Ui?.Enable();
                }
            }
            catch { }

            ModLogger.Verbose("GameHelper", "Standalone shop overlay cleanly disposed, focus released, and combat UI refreshed.");
        }
        catch (Exception ex)
        {
            ModLogger.Error("Error during CleanUpShopOverlay", ex);
        }
    }

    /// <summary>
    /// Checks if the standalone shop overlay menu is currently open.
    /// </summary>
    public static bool IsShopMenuOpen()
    {
        try
        {
            var tree = (SceneTree)Engine.GetMainLoop();
            var existingLayer = tree?.Root?.GetNodeOrNull<CanvasLayer>("AIOTweaks_ShopCanvasLayer");
            return existingLayer != null && GodotObject.IsInstanceValid(existingLayer) && !existingLayer.IsQueuedForDeletion();
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Closes the standalone shop overlay menu if currently open.
    /// </summary>
    public static bool CloseShopMenu()
    {
        try
        {
            var tree = (SceneTree)Engine.GetMainLoop();
            var existingLayer = tree?.Root?.GetNodeOrNull<CanvasLayer>("AIOTweaks_ShopCanvasLayer");
            if (existingLayer != null && GodotObject.IsInstanceValid(existingLayer))
            {
                NMerchantInventory? inv = null;
                NProceedButton? proceedBtn = null;
                foreach (var child in existingLayer.GetChildren())
                {
                    if (child is NMerchantInventory i)
                    {
                        inv = i;
                    }
                    else if (child is NProceedButton pb)
                    {
                        proceedBtn = pb;
                    }
                }
                if (inv == null)
                {
                    inv = existingLayer.GetNodeOrNull<NMerchantInventory>("Inventory")
                       ?? existingLayer.GetNodeOrNull<NMerchantInventory>("%Inventory")
                       ?? existingLayer.FindChild("Inventory", true, false) as NMerchantInventory;
                }
                if (proceedBtn == null)
                {
                    proceedBtn = existingLayer.GetNodeOrNull<NProceedButton>("ProceedButton")
                              ?? existingLayer.GetNodeOrNull<NProceedButton>("%ProceedButton")
                              ?? existingLayer.FindChild("ProceedButton", true, false) as NProceedButton;
                }

                if (inv != null && GodotObject.IsInstanceValid(inv) && inv.IsOpen)
                {
                    CloseMerchantInventory(inv);
                }
                else
                {
                    CleanUpShopOverlay(existingLayer, proceedBtn, inv);
                }
                return true;
            }
        }
        catch (Exception ex)
        {
            ModLogger.Error($"CloseShopMenu failed with exception: {ex.Message}", ex);
        }
        return false;
    }

    /// <summary>
    /// Safely invokes Close on NMerchantInventory via Godot Call / reflection.
    /// </summary>
    public static void CloseMerchantInventory(NMerchantInventory? inv)
    {
        if (inv == null || !GodotObject.IsInstanceValid(inv)) return;
        try
        {
            inv.Call(NMerchantInventory.MethodName.Close);
        }
        catch
        {
            typeof(NMerchantInventory).GetMethod("Close", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)?.Invoke(inv, null);
        }
    }

    /// <summary>
    /// Opens an interactive merchant shop overlay popup anywhere during a run (even during combat) with freshly randomized items.
    /// If the shop is already open, toggles it closed cleanly.
    /// </summary>
    public static bool OpenShopMenu()
    {
        if (IsShopMenuOpen())
        {
            ModLogger.Debug("OpenShopMenu: Shop is already open. Toggling closed...");
            return CloseShopMenu();
        }

        var player = GetActivePlayer();
        if (player == null)
        {
            ModLogger.Warn("OpenShopMenu: No active player found. Must be inside a run to open the shop.");
            return false;
        }

        CanvasLayer? canvasLayer = null;
        NMerchantInventory? inventoryNode = null;
        NProceedButton? proceedButton = null;
        NMerchantRoom? tempRoom = null;

        try
        {
            var tree = (SceneTree)Engine.GetMainLoop();
            if (tree?.Root == null) return false;

            var existingLayer = tree.Root.GetNodeOrNull<CanvasLayer>("AIOTweaks_ShopCanvasLayer");
            if (existingLayer != null && GodotObject.IsInstanceValid(existingLayer))
            {
                CleanUpShopOverlay(existingLayer, null, null);
            }

            // Capture screen shake target AFTER cleaning up any prior overlay so RestoreScreenShakeTarget doesn't wipe it
            _prevScreenShakeTarget = NGame.Instance?.ScreenshakeTarget;

            PackedScene? packed = null;
            foreach (string scenePath in new[] { "res://scenes/rooms/standard_merchant_room.tscn", "res://scenes/rooms/merchant_room.tscn" })
            {
                if (ResourceLoader.Exists(scenePath))
                {
                    packed = GD.Load<PackedScene>(scenePath);
                }
                packed ??= PreloadManager.Cache?.GetScene(scenePath);
                if (packed != null) break;
            }
            if (packed == null)
            {
                ModLogger.Error("OpenShopMenu: Could not load standard_merchant_room.tscn or merchant_room.tscn");
                return false;
            }

            tempRoom = packed.Instantiate<NMerchantRoom>();
            if (tempRoom == null)
            {
                ModLogger.Error("OpenShopMenu: Instantiated scene is not NMerchantRoom");
                return false;
            }

            foreach (var child in tempRoom.GetChildren())
            {
                if (child is NMerchantInventory inv)
                {
                    inventoryNode = inv;
                    break;
                }
            }

            if (inventoryNode == null)
            {
                inventoryNode = tempRoom.GetNodeOrNull<NMerchantInventory>("Inventory")
                             ?? tempRoom.GetNodeOrNull<NMerchantInventory>("%Inventory")
                             ?? tempRoom.FindChild("Inventory", true, false) as NMerchantInventory;
            }

            if (inventoryNode == null)
            {
                ModLogger.Error("OpenShopMenu: NMerchantInventory not found in merchant_room.tscn");
                tempRoom.QueueFree();
                return false;
            }

            proceedButton = tempRoom.ProceedButton
                ?? tempRoom.GetNodeOrNull<NProceedButton>("%ProceedButton")
                ?? tempRoom.GetNodeOrNull<NProceedButton>("ProceedButton")
                ?? tempRoom.FindChild("ProceedButton", true, false) as NProceedButton;

            // Detach inventory and proceed button from their actual parents before freeing tempRoom
            inventoryNode.GetParent()?.RemoveChild(inventoryNode);
            proceedButton?.GetParent()?.RemoveChild(proceedButton);
            tempRoom.QueueFree();
            tempRoom = null;

            // Create CanvasLayer overlay with high layer order to display on top of combat/map/events
            canvasLayer = new CanvasLayer
            {
                Name = "AIOTweaks_ShopCanvasLayer",
                Layer = 100
            };

            // MUST add nodes to scene tree FIRST so Godot calls _Ready() and wires up internal node references!
            canvasLayer.AddChild(inventoryNode);
            if (proceedButton != null)
            {
                canvasLayer.AddChild(proceedButton);
            }
            tree.Root.AddChild(canvasLayer);

            var freshInventory = MerchantInventory.CreateForNormalMerchant(player);
            var dialogue = new MerchantDialogueSet();

            inventoryNode.Initialize(freshInventory, dialogue);

            if (proceedButton != null)
            {
                proceedButton.UpdateText(NProceedButton.ProceedLoc);
                proceedButton.SetPulseState(false);
                proceedButton.Enable();
                proceedButton.Connect(NClickableControl.SignalName.Released, Callable.From<NButton>(_ =>
                {
                    ModLogger.Verbose("OpenShopMenu", "Proceed/Close button clicked. Closing shop inventory...");
                    CloseMerchantInventory(inventoryNode);
                }));
            }

            inventoryNode.InventoryClosed += () =>
            {
                CleanUpShopOverlay(canvasLayer, proceedButton, inventoryNode);
            };

            inventoryNode.Open();
            ModLogger.Info("OpenShopMenu: Successfully opened randomized standalone shop overlay with close/proceed button.");
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"OpenShopMenu failed with exception: {ex.Message}", ex);
            if (tempRoom != null && GodotObject.IsInstanceValid(tempRoom))
            {
                tempRoom.QueueFree();
            }
            if (canvasLayer != null && GodotObject.IsInstanceValid(canvasLayer))
            {
                CleanUpShopOverlay(canvasLayer, proceedButton, inventoryNode);
            }
            else
            {
                if (inventoryNode != null && GodotObject.IsInstanceValid(inventoryNode))
                {
                    inventoryNode.QueueFree();
                }
                if (proceedButton != null && GodotObject.IsInstanceValid(proceedButton))
                {
                    proceedButton.QueueFree();
                }
                _prevScreenShakeTarget = null;
            }
            return false;
        }
    }

    /// <summary>
    /// Transitions into a Rest Site room during an active run.
    /// </summary>
    public static bool OpenRestSite()
    {
        try
        {
            if (RunManager.Instance != null && RunManager.Instance.IsInProgress)
            {
                TaskHelper.RunSafely(RunManager.Instance.EnterRoomDebug(RoomType.RestSite, MapPointType.RestSite, null, true));
                ModLogger.Info("OpenRestSite: Transitioning to Rest Site room.");
                return true;
            }
            ModLogger.Warn("OpenRestSite: No active run in progress.");
            return false;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"OpenRestSite failed: {ex.Message}", ex);
            return false;
        }
    }

    /// <summary>
    /// Transitions into a Treasure room during an active run.
    /// </summary>
    public static bool OpenTreasureRoom()
    {
        try
        {
            if (RunManager.Instance != null && RunManager.Instance.IsInProgress)
            {
                TaskHelper.RunSafely(RunManager.Instance.EnterRoomDebug(RoomType.Treasure, MapPointType.Treasure, null, true));
                ModLogger.Info("OpenTreasureRoom: Transitioning to Treasure room.");
                return true;
            }
            ModLogger.Warn("OpenTreasureRoom: No active run in progress.");
            return false;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"OpenTreasureRoom failed: {ex.Message}", ex);
            return false;
        }
    }

    /// <summary>
    /// Starts a specific combat encounter during an active run.
    /// </summary>
    public static bool StartEncounter(string encounterId)
    {
        if (string.IsNullOrWhiteSpace(encounterId))
        {
            ModLogger.Warn("StartEncounter: encounterId cannot be empty.");
            return false;
        }

        try
        {
            if (RunManager.Instance == null || !RunManager.Instance.IsInProgress)
            {
                ModLogger.Warn("StartEncounter: No active run in progress.");
                return false;
            }

            var canonical = FindCanonicalEncounterModel(encounterId);
            if (canonical != null)
            {
                var mutable = canonical.ToMutable();
                mutable.DebugRandomizeRng();
                TaskHelper.RunSafely(RunManager.Instance.EnterRoomDebug(mutable.RoomType, MapPointType.Unassigned, mutable, true));
                ModLogger.Info($"StartEncounter: Started encounter '{canonical.Id.Entry}' (RoomType={mutable.RoomType}).");
                return true;
            }

            ExecuteConsoleCommand($"fight {encounterId}");
            ModLogger.Info($"StartEncounter: Dispatched 'fight {encounterId}' via DevConsole fallback.");
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"StartEncounter failed for '{encounterId}': {ex.Message}", ex);
            return false;
        }
    }

    /// <summary>
    /// Replaces the current act's boss encounter with the specified boss EncounterModel.
    /// </summary>
    public static bool SetActBoss(string encounterId)
    {
        if (string.IsNullOrWhiteSpace(encounterId))
        {
            ModLogger.Warn("SetActBoss: encounterId cannot be empty.");
            return false;
        }

        try
        {
            var canonical = FindCanonicalEncounterModel(encounterId);
            if (canonical == null)
            {
                ModLogger.Warn($"SetActBoss: Encounter '{encounterId}' not found.");
                return false;
            }

            if (canonical.RoomType != RoomType.Boss)
            {
                ModLogger.Warn($"SetActBoss: Encounter '{canonical.Id.Entry}' has RoomType '{canonical.RoomType}', expected Boss.");
                return false;
            }

            var runState = MapGenerationHooks.GetRunState(RunManager.Instance) ?? GetActivePlayer()?.RunState as RunState;
            if (runState?.Act == null)
            {
                ModLogger.Warn("SetActBoss: No active RunState or Act found.");
                return false;
            }

            runState.Act.SetBossEncounter(canonical.ToMutable());
            try
            {
                NRun.Instance?.GlobalUi?.TopBar?.BossIcon?.RefreshBossIcon();
            }
            catch { }

            ModLogger.Info($"SetActBoss: Act boss set to '{canonical.Id.Entry}'.");
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"SetActBoss failed for '{encounterId}': {ex.Message}", ex);
            return false;
        }
    }

    public static void ModifyCreatureHealth(Creature creature, int currentHpChange, int maxHpChange = 0)
    {
        if (creature == null)
        {
            ModLogger.Verbose("GameHelper", "ModifyCreatureHealth: creature is null.");
            return;
        }

        ModLogger.Verbose("GameHelper", $"ModifyCreatureHealth: creature={creature.GetType().Name}, currentHpChange={currentHpChange}, maxHpChange={maxHpChange} (Pre: {creature.CurrentHp}/{creature.MaxHp})");
        try
        {
            if (maxHpChange != 0)
            {
                int newMax = Math.Max(1, creature.MaxHp + maxHpChange);
                creature.SetMaxHpInternal(newMax);
                ModLogger.Verbose("GameHelper", $"Updated MaxHp to {newMax}");
            }

            if (currentHpChange > 0)
            {
                TaskHelper.RunSafely(HealCreatureAsync(creature, currentHpChange));
            }
            else if (currentHpChange < 0)
            {
                int newCurrent = Math.Clamp(creature.CurrentHp + currentHpChange, 0, creature.MaxHp);
                creature.SetCurrentHpInternal(newCurrent);
                ModLogger.Verbose("GameHelper", $"Set current HP to {newCurrent}");
            }

            RefreshHealthUi(creature);
            ModLogger.Verbose("GameHelper", $"ModifyCreatureHealth complete: Post: {creature.CurrentHp}/{creature.MaxHp}");
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"ModifyCreatureHealth notice: {ex.Message}");
        }
    }

    public static void SetCreatureHealthExact(Creature creature, int currentHp, int maxHp)
    {
        if (creature == null)
        {
            ModLogger.Verbose("GameHelper", "SetCreatureHealthExact: creature is null.");
            return;
        }

        ModLogger.Verbose("GameHelper", $"SetCreatureHealthExact: currentHp={currentHp}, maxHp={maxHp} (Pre: {creature.CurrentHp}/{creature.MaxHp})");
        try
        {
            int safeMax = Math.Max(1, maxHp);
            int safeCurrent = Math.Clamp(currentHp, 0, safeMax);

            creature.SetMaxHpInternal(safeMax);
            creature.SetCurrentHpInternal(safeCurrent);

            RefreshHealthUi(creature);
            ModLogger.Verbose("GameHelper", $"SetCreatureHealthExact complete: Post: {creature.CurrentHp}/{creature.MaxHp}");
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"SetCreatureHealthExact notice: {ex.Message}");
        }
    }

    public static void RefreshHealthUi(Creature? creature = null)
    {
        ModLogger.Verbose("GameHelper", $"RefreshHealthUi invoked for creature: {creature?.GetType().Name ?? "all"}");
        try
        {
            if (NRun.Instance?.GlobalUi?.TopBar?.Hp != null)
            {
                try
                {
                    NRun.Instance.GlobalUi.TopBar.Hp.Call("UpdateHealth", 0, 0);
                    ModLogger.Verbose("GameHelper", "Invoked TopBar HP UpdateHealth via Godot Call.");
                }
                catch (Exception ex)
                {
                    ModLogger.Debug($"TopBar UpdateHealth notice: {ex.Message}");
                }
            }

            if (NRun.Instance?.CombatRoom != null)
            {
                var combatRoom = NRun.Instance.CombatRoom;
                if (creature != null)
                {
                    var node = combatRoom.GetCreatureNode(creature);
                    if (node != null)
                    {
                        if (NCreatureStateDisplayField?.GetValue(node) is GodotObject stateDisplay)
                        {
                            stateDisplay.Call("RefreshValues");
                            ModLogger.Verbose("GameHelper", "Invoked single creature stateDisplay RefreshValues.");
                        }
                    }
                }
                else
                {
                    foreach (var node in combatRoom.CreatureNodes)
                    {
                        if (node != null)
                        {
                            if (NCreatureStateDisplayField?.GetValue(node) is GodotObject stateDisplay)
                            {
                                stateDisplay.Call("RefreshValues");
                            }
                        }
                    }
                    ModLogger.Verbose("GameHelper", "Refreshed all combat room creature state displays.");
                }
            }
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"RefreshHealthUi notice: {ex.Message}");
        }
    }

    /// <summary>
    /// Forces real-time visual refresh of enemy attack intentions, state displays, and damage numbers across all combat creature nodes.
    /// </summary>
    public static void RefreshCombatIntents()
    {
        try
        {
            if (MegaCrit.Sts2.Core.Nodes.NRun.Instance?.CombatRoom != null)
            {
                var combatRoom = MegaCrit.Sts2.Core.Nodes.NRun.Instance.CombatRoom;
                foreach (var node in combatRoom.CreatureNodes)
                {
                    if (node != null && GodotObject.IsInstanceValid(node))
                    {
                        try
                        {
                            _ = node.RefreshIntents();
                        }
                        catch { }

                        try
                        {
                            if (NCreatureStateDisplayField?.GetValue(node) is GodotObject stateDisplay && GodotObject.IsInstanceValid(stateDisplay))
                            {
                                stateDisplay.Call("RefreshValues");
                            }
                        }
                        catch { }

                        try
                        {
                            var intentContainer = node.IntentContainer;
                            if (intentContainer != null && GodotObject.IsInstanceValid(intentContainer))
                            {
                                foreach (Node child in intentContainer.GetChildren())
                                {
                                    if (child != null && GodotObject.IsInstanceValid(child))
                                    {
                                        var childType = child.GetType();
                                        if (!IntentUpdateVisualsMethods.TryGetValue(childType, out var updateVisualsMethod))
                                        {
                                            updateVisualsMethod = childType.GetMethod("UpdateVisuals", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                                            IntentUpdateVisualsMethods[childType] = updateVisualsMethod;
                                        }
                                        updateVisualsMethod?.Invoke(child, null);
                                    }
                                }
                            }
                        }
                        catch { }
                    }
                }
                ModLogger.Verbose("GameHelper", "RefreshCombatIntents: successfully updated monster attack intentions across all active combatants.");
            }
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"RefreshCombatIntents notice: {ex.Message}");
        }
    }

    public static void RescaleActiveMonstersHp()
    {
        try
        {
            float hpMult = State.RuntimeStateManager.GetEffectiveEnemyHealthMultiplier();
            var enemies = GetActiveCombatEnemies();
            if (enemies != null)
            {
                foreach (var enemy in enemies)
                {
                    if (enemy != null && !enemy.IsPlayer && !enemy.IsDead)
                    {
                        if (!AIOTweaks.Hooks.CombatHooks.MonsterBaseHpTable.TryGetValue(enemy, out var box))
                        {
                            box = new System.Runtime.CompilerServices.StrongBox<int>(enemy.MaxHp);
                            AIOTweaks.Hooks.CombatHooks.MonsterBaseHpTable.Add(enemy, box);
                        }

                        int baseMax = box.Value;
                        int newMax = Math.Max(1, (int)Math.Round(baseMax * hpMult));
                        float currentRatio = enemy.MaxHp > 0 ? (float)enemy.CurrentHp / enemy.MaxHp : 1.0f;
                        int newCurrent = Math.Max(1, (int)Math.Round(newMax * currentRatio));

                        enemy.SetMaxHpInternal(newMax);
                        enemy.SetCurrentHpInternal(newCurrent);
                        ModLogger.Debug($"RescaleActiveMonstersHp: updated '{enemy.GetType().Name}' HP -> {newCurrent}/{newMax} (x{hpMult:F2})");
                    }
                }
            }
            RefreshCombatIntents();
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"RescaleActiveMonstersHp error: {ex.Message}");
        }
    }

    public static T? FindNodeOfType<T>(Node parent) where T : Node
    {
        if (parent is T match) return match;
        int count = parent.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            var child = parent.GetChild(i);
            var res = FindNodeOfType<T>(child);
            if (res != null) return res;
        }
        return null;
    }

    private static async System.Threading.Tasks.Task HealCreatureAsync(Creature creature, int amount)
    {
        try
        {
            await CreatureCmd.Heal(creature, amount, true);
            ModLogger.Verbose("GameHelper", $"Executed CreatureCmd.Heal for {amount} HP.");
        }
        catch
        {
            creature.HealInternal(amount);
            ModLogger.Verbose("GameHelper", $"Executed creature.HealInternal for {amount} HP.");
        }
        RefreshHealthUi(creature);
    }

    private static (Key? Key, MouseButton? Mouse) GetParsedHotkey(string? hotkey)
    {
        if (string.IsNullOrWhiteSpace(hotkey) || hotkey.Equals("None", StringComparison.OrdinalIgnoreCase))
        {
            return (null, null);
        }

        lock (HotkeyCacheLock)
        {
            if (HotkeyCache.TryGetValue(hotkey, out var cached))
            {
                return cached;
            }
        }

        Key? key = null;
        string trimmed = hotkey.Trim();
        if (Enum.TryParse<Key>(trimmed, true, out var parsedKey))
        {
            key = parsedKey;
        }
        else if (trimmed == "`" || trimmed == "~" || trimmed.Equals("Backquote", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("Grave", StringComparison.OrdinalIgnoreCase))
        {
            key = Key.Quoteleft;
        }
        else if (trimmed.Length == 1 && Enum.TryParse<Key>(trimmed.ToUpperInvariant(), true, out var charKey))
        {
            key = charKey;
        }

        string clean = trimmed.Replace(" ", "").ToLowerInvariant();
        int parenIdx = clean.IndexOf('(');
        if (parenIdx > 0)
        {
            clean = clean.Substring(0, parenIdx);
        }

        MouseButton? mouse = clean switch
        {
            "mouse4" or "mousebutton4" or "xbutton1" or "thumb1" or "mousethumb1" or "button4" or "back" => MouseButton.Xbutton1,
            "mouse5" or "mousebutton5" or "xbutton2" or "thumb2" or "mousethumb2" or "button5" or "forward" => MouseButton.Xbutton2,
            "mouse3" or "mousebutton3" or "middle" or "middlemouse" or "mousemiddle" or "wheelbutton" or "button3" => MouseButton.Middle,
            _ => null
        };

        var result = (key, mouse);
        lock (HotkeyCacheLock)
        {
            if (HotkeyCache.Count > 256) HotkeyCache.Clear();
            HotkeyCache[hotkey] = result;
        }
        return result;
    }

    public static bool IsKeyMatch(InputEventKey keyEvent, string? hotkey)
    {
        if (keyEvent == null) return false;
        var parsed = GetParsedHotkey(hotkey);
        return parsed.Key.HasValue && (keyEvent.Keycode == parsed.Key.Value || keyEvent.PhysicalKeycode == parsed.Key.Value);
    }

    public static bool IsMouseButtonMatch(InputEventMouseButton mouseEvent, string? hotkey)
    {
        if (mouseEvent == null) return false;
        var parsed = GetParsedHotkey(hotkey);
        return parsed.Mouse.HasValue && mouseEvent.ButtonIndex == parsed.Mouse.Value;
    }

    public static bool IsHotkeyMatch(InputEvent @event, string? hotkey)
    {
        if (string.IsNullOrWhiteSpace(hotkey) || hotkey.Equals("None", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo)
        {
            return IsKeyMatch(keyEvent, hotkey);
        }

        if (@event is InputEventMouseButton mouseEvent && mouseEvent.Pressed)
        {
            return IsMouseButtonMatch(mouseEvent, hotkey);
        }

        return false;
    }

    public static string? GetMouseButtonCanonicalName(MouseButton button)
    {
        return button switch
        {
            MouseButton.Xbutton1 => "Mouse4",
            MouseButton.Xbutton2 => "Mouse5",
            MouseButton.Middle => "Mouse3",
            _ => null
        };
    }

    public static string FormatHotkeyDisplay(string? keyVal, string fallbackDefault = "")
    {
        string val = !string.IsNullOrWhiteSpace(keyVal) ? keyVal.Trim() : fallbackDefault.Trim();
        if (string.IsNullOrWhiteSpace(val) || val.Equals("None", StringComparison.OrdinalIgnoreCase))
        {
            return "None";
        }

        string clean = val.Replace(" ", "").ToLowerInvariant();
        int parenIdx = clean.IndexOf('(');
        if (parenIdx > 0)
        {
            clean = clean.Substring(0, parenIdx);
        }

        if (clean is "mouse4" or "mousebutton4" or "xbutton1" or "thumb1" or "mousethumb1" or "button4" or "back")
        {
            return "Mouse 4 (Thumb 1)";
        }
        if (clean is "mouse5" or "mousebutton5" or "xbutton2" or "thumb2" or "mousethumb2" or "button5" or "forward")
        {
            return "Mouse 5 (Thumb 2)";
        }
        if (clean is "mouse3" or "mousebutton3" or "middle" or "middlemouse" or "mousemiddle" or "button3")
        {
            return "Mouse 3 (Middle)";
        }

        return val;
    }

    public static bool IsInCombat()
    {
        try
        {
            var mapScreen = MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapScreen.Instance;
            if (mapScreen != null && mapScreen.IsTravelEnabled)
            {
                return false;
            }

            if (CombatManager.Instance != null && (CombatManager.Instance.IsInProgress || CombatManager.Instance.IsStarting))
            {
                return true;
            }

            var syncState = RunManager.Instance?.ActionQueueSynchronizer?.CombatState;
            if (syncState.HasValue && syncState.Value != MegaCrit.Sts2.Core.Entities.Multiplayer.ActionSynchronizerCombatState.NotInCombat)
            {
                return true;
            }

            // PlayerCombatState remains non-null after combat ends, so do not use it as a combat indicator.
            return false;
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"IsInCombat error: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Configures a SpinBox's internal LineEdit to reject letter typing so only numbers are accepted.
    /// </summary>
    public static SpinBox MakeNumericOnly(this SpinBox spinBox)
    {
        if (spinBox == null) return spinBox!;
        var lineEdit = spinBox.GetLineEdit();
        if (lineEdit == null) return spinBox;

        bool allowDecimals = (spinBox.Step > 0 && Math.Abs(spinBox.Step - Math.Floor(spinBox.Step)) > 0.00001) ||
                             Math.Abs(spinBox.MinValue - Math.Floor(spinBox.MinValue)) > 0.00001 ||
                             Math.Abs(spinBox.MaxValue - Math.Floor(spinBox.MaxValue)) > 0.00001;
        bool allowNegative = spinBox.MinValue < 0;

        lineEdit.VirtualKeyboardType = allowDecimals
            ? LineEdit.VirtualKeyboardTypeEnum.NumberDecimal
            : LineEdit.VirtualKeyboardTypeEnum.Number;

        bool isUpdating = false;
        lineEdit.TextChanged += (newText) =>
        {
            if (isUpdating || string.IsNullOrEmpty(newText)) return;

            int oldCaret = lineEdit.CaretColumn;
            var filtered = new System.Text.StringBuilder(newText.Length);
            bool hasDecimal = false;

            for (int i = 0; i < newText.Length; i++)
            {
                char c = newText[i];
                if (char.IsDigit(c))
                {
                    filtered.Append(c);
                }
                else if (allowNegative && c == '-' && filtered.Length == 0)
                {
                    filtered.Append(c);
                }
                else if (allowDecimals && (c == '.' || c == ',') && !hasDecimal)
                {
                    filtered.Append('.');
                    hasDecimal = true;
                }
            }

            string filteredText = filtered.ToString();
            if (filteredText != newText)
            {
                isUpdating = true;
                int diff = newText.Length - filteredText.Length;
                lineEdit.Text = filteredText;
                lineEdit.CaretColumn = Math.Clamp(oldCaret - diff, 0, filteredText.Length);
                isUpdating = false;
            }
        };

        return spinBox;
    }
}
