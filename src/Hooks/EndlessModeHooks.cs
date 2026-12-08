using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using AIOTweaks.Core;
using AIOTweaks.Core.Config;
using AIOTweaks.Core.Logging;
using AIOTweaks.Core.State;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Rngs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;

namespace AIOTweaks.Hooks;

/// <summary>
/// Endless Mode Architect cutscene, loop RNG re-seeding, act transition sync, and boss room proceed rescue.
/// </summary>
public static class EndlessModeHooks
{
    internal static readonly FieldInfo? ActChangeSyncLastActField = AccessTools.Field(typeof(ActChangeSynchronizer), "_lastTransitioningActIndex");
    private static readonly PropertyInfo? EventModelRngProp = typeof(EventModel).GetProperty("Rng", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo? RewardsDisableProceedField = AccessTools.Field(typeof(NRewardsScreen), "_disableProceedForever");
    private static readonly FieldInfo? RewardsProceedButtonField = AccessTools.Field(typeof(NRewardsScreen), "_proceedButton");
    private static readonly Callable BossProceedCallable = Callable.From<NButton>(OnRescuedBossProceedClicked);

    /// <summary>
    /// Intercepts NEventRoom.SetOptions in Endless Mode for TheArchitect.
    /// Replaces the vanilla proceed option (which would kill the player and end the run) with choices:
    /// Option 1: Continue (Victory) - proceeds as normal with the Architect cutscene killing you and the Victory screen.
    /// Option 2: [Endless] Continue Run (Loop to Act 1) - loops back to Act 1 keeping cards, stats, relics, gold, with compounding scaling and cumulative score.
    /// </summary>
    [HarmonyPatch(typeof(NEventRoom), "SetOptions")]
    public static class NEventRoomSetOptionsPatch
    {
        [HarmonyPrefix]
        public static void Prefix(NEventRoom __instance, EventModel eventModel)
        {
            try
            {
                if (eventModel is TheArchitect architect && RunTweaksSaveManager.IsEndlessModeActive())
                {
                    bool hasProceed = architect.IsFinished ||
                        (architect.CurrentOptions != null && architect.CurrentOptions.Any(o => o.TextKey.Equals("PROCEED", StringComparison.OrdinalIgnoreCase) || o.IsProceed));

                    if (hasProceed)
                    {
                        ModLogger.Debug("TheArchitect reached final proceed option in Endless Mode. Presenting Loop vs Victory choice.");
                        ModEntry.RegisterLocalizationStrings();

                        var vanillaProceed = architect.CurrentOptions?.FirstOrDefault(o => o.TextKey.Equals("PROCEED", StringComparison.OrdinalIgnoreCase) || o.IsProceed);

                        var endlessLeave = new EventOption(
                            architect,
                            () => OnEndlessLeaveChosen(architect, vanillaProceed),
                            "AIOTWEAKS_ENDLESS_LEAVE",
                            disableOnChosen: true,
                            isProceed: false
                        ).ThatWontSaveToChoiceHistory();

                        var endlessProceed = new EventOption(
                            architect,
                            () => OnEndlessProceedChosen(architect),
                            "AIOTWEAKS_ENDLESS_PROCEED",
                            disableOnChosen: true,
                            isProceed: false
                        ).ThatWontSaveToChoiceHistory();

                        // Reset _isFinished to false so NEventRoom populates our custom options
                        var isFinishedField = typeof(EventModel).GetField("_isFinished", BindingFlags.Instance | BindingFlags.NonPublic);
                        isFinishedField?.SetValue(architect, false);

                        var currentOptionsField = typeof(EventModel).GetField("_currentOptions", BindingFlags.Instance | BindingFlags.NonPublic);
                        if (currentOptionsField?.GetValue(architect) is List<EventOption> optionsList)
                        {
                            optionsList.Clear();
                            optionsList.Add(endlessLeave);
                            optionsList.Add(endlessProceed);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in NEventRoomSetOptionsPatch for Endless Mode", ex);
            }
        }
    }

    private static async Task PlayArchitectAttackAnimationsAsync(TheArchitect architect, bool includeArchitectAttack = true)
    {
        try
        {
            if (!LocalContext.IsMe(architect.Owner)) return;

            var dialogueProp = typeof(TheArchitect).GetProperty("Dialogue", BindingFlags.Instance | BindingFlags.NonPublic);
            var dialogue = dialogueProp?.GetValue(architect);
            if (dialogue == null) return;

            var endAttackersProp = dialogue.GetType().GetProperty("EndAttackers", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var endAttackers = endAttackersProp?.GetValue(dialogue);
            if (endAttackers == null) return;

            var animPlayerMethod = typeof(TheArchitect).GetMethod("AnimPlayerAttackIfNecessary", BindingFlags.Instance | BindingFlags.NonPublic);
            if (animPlayerMethod != null)
            {
                var task = (Task)animPlayerMethod.Invoke(architect, new object[] { endAttackers })!;
                await task;
            }

            if (includeArchitectAttack)
            {
                var animArchMethod = typeof(TheArchitect).GetMethod("AnimArchitectAttackIfNecessary", BindingFlags.Instance | BindingFlags.NonPublic);
                if (animArchMethod != null)
                {
                    var task = (Task)animArchMethod.Invoke(architect, new object[] { endAttackers })!;
                    await task;
                }
            }
        }
        catch (Exception ex)
        {
            ModLogger.Error("Error playing architect attack animations", ex);
        }
    }

    private static async Task OnEndlessProceedChosen(TheArchitect architect)
    {
        try
        {
            ModLogger.Debug("Player chose [[Endless] Continue Run (Loop to Act 1)] at Architect cutscene.");

            await PlayArchitectAttackAnimationsAsync(architect, includeArchitectAttack: false);

            try
            {
                if (architect.Owner?.RunState != null)
                {
                    int currentScore = ScoreUtility.CalculateScore(architect.Owner.RunState, won: true);
                    StatsManager.IncrementArchitectDamage(currentScore);
                    ModLogger.Debug($"Recorded {currentScore} loop damage to global Architect stats.");
                }
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"Failed to increment global Architect damage: {ex.Message}");
            }

            try
            {
                var speechBubbleProp = typeof(TheArchitect).GetProperty("SpeechBubble", BindingFlags.Instance | BindingFlags.NonPublic);
                var speechBubble = speechBubbleProp?.GetValue(architect);
                if (speechBubble != null)
                {
                    var animOutMethod = speechBubble.GetType().GetMethod("AnimOut");
                    if (animOutMethod != null && animOutMethod.Invoke(speechBubble, null) is Task task)
                    {
                        await task;
                    }
                    speechBubbleProp?.SetValue(architect, null);
                }
            }
            catch { }

            // Reset TheArchitect state cleanly for future loops
            try
            {
                var currentLineIndexProp = typeof(TheArchitect).GetProperty("CurrentLineIndex", BindingFlags.Instance | BindingFlags.NonPublic);
                currentLineIndexProp?.SetValue(architect, 0);

                var isFinishedField = typeof(EventModel).GetField("_isFinished", BindingFlags.Instance | BindingFlags.NonPublic);
                isFinishedField?.SetValue(architect, false);

                var currentOptionsField = typeof(EventModel).GetField("_currentOptions", BindingFlags.Instance | BindingFlags.NonPublic);
                var optionsList = currentOptionsField?.GetValue(architect) as List<EventOption>;
                optionsList?.Clear();

                var layout = NEventRoom.Instance?.Layout;
                layout?.ClearOptions();
            }
            catch { }

            // Ensure player health is alive and healthy
            if (architect.Owner?.Creature != null)
            {
                architect.Owner.Creature.SetCurrentHpInternal(Math.Max(1, architect.Owner.Creature.CurrentHp));
            }

            RunTweaksSaveManager.IncrementEndlessLoop();
            ModLogger.Info($"Endless Mode looping back to Act 1 (Loop #{RuntimeStateManager.CurrentEndlessLoopCount}) with preserved cards, relics, gold, and cumulative score.");

            // Execute EnterAct deferred so this option task completes immediately,
            // avoiding the deadlock with EventSynchronizer.AwaitPendingOptionTasks()!
            Callable.From(() =>
            {
                _ = ExecuteDeferredEnterAct();
            }).CallDeferred();
        }
        catch (Exception ex)
        {
            ModLogger.Error("Error in OnEndlessProceedChosen", ex);
        }
    }

    private static readonly MethodInfo? GenerateRooms4Arg = typeof(ActModel).GetMethod(
        nameof(ActModel.GenerateRooms),
        new[] { typeof(Rng), typeof(UnlockState), typeof(bool), typeof(bool) });
    private static readonly MethodInfo? GenerateRooms3Arg = typeof(ActModel).GetMethod(
        nameof(ActModel.GenerateRooms),
        new[] { typeof(Rng), typeof(UnlockState), typeof(bool) });

    private static async Task ExecuteDeferredEnterAct()
    {
        try
        {
            ModLogger.Debug("Starting deferred EnterAct(0, true)...");
            var state = MapGenerationHooks.GetRunState(RunManager.Instance);
            if (RunManager.Instance != null && state != null)
            {
                int loop = RuntimeStateManager.CurrentEndlessLoopCount;
                bool isMultiplayer = state.Players.Count > 1;
                bool isBlitz = string.Equals(state.GameMode.ToString(), "Blitz", StringComparison.OrdinalIgnoreCase);

                uint loopSeed = (uint)((GameHelper.GetRunSeed(state.Rng) ?? 0UL) ^ ((uint)loop * 0x9E3779B9u));
                var loopRng = GameHelper.CreateRng(loopSeed, $"endless_loop_{loop}");

                foreach (var act in state.Acts)
                {
                    if (GenerateRooms4Arg != null)
                    {
                        GenerateRooms4Arg.Invoke(act, new object[] { loopRng, state.UnlockState, isMultiplayer, isBlitz });
                    }
                    else if (GenerateRooms3Arg != null)
                    {
                        GenerateRooms3Arg.Invoke(act, new object[] { loopRng, state.UnlockState, isMultiplayer });
                    }
                    else
                    {
                        act.GenerateRooms(loopRng, state.UnlockState, isMultiplayer);
                    }
                }

                // Also re-seed all sub-RNGs in RunRngSet so combat rewards, monsters, drops, and treasures advance for the new loop!
                foreach (RunRngType rngType in Enum.GetValues<RunRngType>())
                {
                    uint typeSeed = (uint)(loopSeed + (uint)StringHelper.GetDeterministicHashCode(rngType.ToString()));
                    GameHelper.MockRunRng(state.Rng, rngType, typeSeed);
                }

                // ALSO re-seed player RNGs so card rewards, shops, and relic offerings roll brand new items for this loop!
                string loopSeedStr = !string.IsNullOrEmpty(state.Rng?.StringSeed)
                    ? $"{state.Rng.StringSeed}_loop_{loop}"
                    : $"endless_{loop}_{loopSeed}";

                foreach (var player in state.Players)
                {
                    player.InitializeSeed(loopSeedStr);
                }

                ModLogger.Debug($"Endless Mode: Regenerated fresh rooms, encounters, bosses, sub-RNGs, and player RNGs for loop #{loop} (Blitz={isBlitz}).");

                // Ensure combat and action queues are cleanly reset before entering Act 0
                CombatManager.Instance?.Reset(graceful: true);
                RunManager.Instance.ActionQueueSynchronizer?.SetCombatState(ActionSynchronizerCombatState.NotInCombat);
                RunManager.Instance.ActionQueueSet?.UnpauseAllPlayerQueues();
                RunManager.Instance.ActionExecutor?.Unpause();

                // Reset ActChangeSynchronizer's _lastTransitioningActIndex so act transitions in the new loop are never blocked
                if (RunManager.Instance.ActChangeSynchronizer != null)
                {
                    ActChangeSyncLastActField?.SetValue(RunManager.Instance.ActChangeSynchronizer, -1);
                }

                await RunManager.Instance.EnterAct(0, true);
                ModLogger.Debug($"Deferred EnterAct(0, true) completed successfully for Endless Loop #{loop}.");
            }
        }
        catch (Exception ex)
        {
            ModLogger.Error("Error executing deferred EnterAct(0, true)", ex);
        }
    }

    private static async Task OnEndlessLeaveChosen(TheArchitect architect, EventOption? vanillaProceed)
    {
        try
        {
            ModLogger.Debug("Player chose [Continue (Victory)] at Architect cutscene. Proceeding with vanilla Architect animation, dialogue, and Victory screen.");

            RunTweaksSaveManager.ClearActiveRun("EndlessModeVictory");

            // Execute TheArchitect's vanilla WinRun method so the scene proceeds as normal
            // player attacks -> architect attacks & kills player -> RunManager.WinRun() -> Victory screen
            if (vanillaProceed != null)
            {
                await vanillaProceed.Chosen();
            }
            else
            {
                var winRunMethod = typeof(TheArchitect).GetMethod("WinRun", BindingFlags.Instance | BindingFlags.NonPublic);
                if (winRunMethod != null)
                {
                    var task = (Task)winRunMethod.Invoke(architect, null)!;
                    await task;
                }
                else
                {
                    await PlayArchitectAttackAnimationsAsync(architect, includeArchitectAttack: true);
                    if (RunManager.Instance != null)
                    {
                        var runMgrWinMethod = AccessTools.Method(typeof(RunManager), "WinRun");
                        if (runMgrWinMethod?.Invoke(RunManager.Instance, null) is System.Threading.Tasks.Task task)
                        {
                            await task;
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            ModLogger.Error("Error in OnEndlessLeaveChosen", ex);
        }
    }

    /// <summary>
    /// Fixes vanilla RunState bug in Endless Mode where CurrentMapPointHistoryEntry
    /// always evaluates to _mapPointHistory.LastOrDefault()?.LastOrDefault(), which
    /// points to Act 3 after looping back to Act 1.
    /// This ensures current room stats, gold, and visited points accumulate to the CURRENT act.
    /// </summary>
    [HarmonyPatch(typeof(RunState), "CurrentMapPointHistoryEntry", MethodType.Getter)]
    public static class RunStateCurrentMapPointHistoryEntryPatch
    {
        [HarmonyPrefix]
        public static bool Prefix(RunState __instance, ref MapPointHistoryEntry? __result)
        {
            try
            {
                if (__instance != null && __instance.CurrentActIndex >= 0 && __instance.CurrentActIndex < __instance.MapPointHistory.Count)
                {
                    var actEntries = __instance.MapPointHistory[__instance.CurrentActIndex];
                    if (actEntries != null && actEntries.Count > 0)
                    {
                        __result = actEntries[actEntries.Count - 1];
                        return false;
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in RunStateCurrentMapPointHistoryEntryPatch", ex);
            }
            return true;
        }
    }
    private static void OnRescuedBossProceedClicked(NButton btn)
    {
        try
        {
            btn.Disable();
            ModLogger.Debug("Rescued Boss Room Proceed Button clicked! Initiating act transition.");
            if (RunManager.Instance?.ActChangeSynchronizer != null)
            {
                ActChangeSyncLastActField?.SetValue(RunManager.Instance.ActChangeSynchronizer, -1);
                RunManager.Instance.ActChangeSynchronizer.SetLocalPlayerReady();
            }
            else if (RunManager.Instance != null)
            {
                TaskHelper.RunSafely(RunManager.Instance.EnterNextAct());
            }
        }
        catch (Exception ex)
        {
            ModLogger.Error("Error handling Boss Proceed button click", ex);
        }
    }

    public static void HideCombatRoomProceedButton()
    {
        try
        {
            var combatRoom = NCombatRoom.Instance;
            if (combatRoom != null && GodotObject.IsInstanceValid(combatRoom) && combatRoom.Mode != CombatRoomMode.VisualOnly)
            {
                var proceedBtn = combatRoom.ProceedButton;
                if (proceedBtn != null && GodotObject.IsInstanceValid(proceedBtn) && proceedBtn.Visible)
                {
                    proceedBtn.Visible = false;
                    proceedBtn.Disable();
                }
            }
        }
        catch { }
    }

    public static void RescueBossRoomProceed()
    {
        if (RuntimeStateManager.CurrentEndlessLoopCount <= 0) return;

        try
        {
            var runManager = RunManager.Instance;
            var runState = runManager?.DebugOnlyGetState();
            if (runManager == null || runState == null) return;

            var currentRoom = runState.CurrentRoom;
            if (currentRoom == null || currentRoom.RoomType != RoomType.Boss) return;

            if (currentRoom is CombatRoom combatRoomData && !combatRoomData.IsPreFinished)
            {
                HideCombatRoomProceedButton();
                return;
            }

            if (GameHelper.IsInCombat())
            {
                HideCombatRoomProceedButton();
                return;
            }

            var combatRoomCheck = NCombatRoom.Instance;
            if (combatRoomCheck != null && GodotObject.IsInstanceValid(combatRoomCheck) && combatRoomCheck.Mode == CombatRoomMode.ActiveCombat)
            {
                HideCombatRoomProceedButton();
                return;
            }

            bool wasStuck = false;
            if (runManager.ActChangeSynchronizer != null && ActChangeSyncLastActField != null)
            {
                int lastAct = (int)(ActChangeSyncLastActField.GetValue(runManager.ActChangeSynchronizer) ?? -1);
                if (lastAct > runState.CurrentActIndex)
                {
                    ActChangeSyncLastActField.SetValue(runManager.ActChangeSynchronizer, -1);
                    wasStuck = true;
                    ModLogger.Debug($"RescueBossRoomProceed: Reset _lastTransitioningActIndex from {lastAct} to -1.");
                }
            }

            var topOverlay = NOverlayStack.Instance?.Peek();
            if (topOverlay is NRewardsScreen rewardsScreen && GodotObject.IsInstanceValid(rewardsScreen))
            {
                var proceedBtn = RewardsProceedButtonField?.GetValue(rewardsScreen) as NProceedButton;

                if (proceedBtn != null && GodotObject.IsInstanceValid(proceedBtn) && wasStuck)
                {
                    bool isForeverDisabled = (bool)(RewardsDisableProceedField?.GetValue(rewardsScreen) ?? false);
                    if (isForeverDisabled || !proceedBtn.IsEnabled)
                    {
                        RewardsDisableProceedField?.SetValue(rewardsScreen, false);
                        proceedBtn.Visible = true;
                        proceedBtn.UpdateText(NProceedButton.ProceedLoc);
                        proceedBtn.Enable();
                        proceedBtn.SetPulseState(true);
                    }
                }
                return;
            }

            // Do not expose background combat Proceed button behind reward/relic/card overlays
            if (topOverlay != null) return;

            var combatRoom = NCombatRoom.Instance;
            if (combatRoom != null && GodotObject.IsInstanceValid(combatRoom))
            {
                var proceedBtn = combatRoom.ProceedButton;
                if (proceedBtn != null && GodotObject.IsInstanceValid(proceedBtn))
                {
                    if (!proceedBtn.Visible || !proceedBtn.IsEnabled)
                    {
                        proceedBtn.Visible = true;
                        proceedBtn.UpdateText(NProceedButton.ProceedLoc);
                        proceedBtn.Enable();
                        proceedBtn.SetPulseState(true);

                        if (!proceedBtn.IsConnected(NClickableControl.SignalName.Released, BossProceedCallable))
                        {
                            proceedBtn.Connect(NClickableControl.SignalName.Released, BossProceedCallable);
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            ModLogger.Error("Error in RescueBossRoomProceed", ex);
        }
    }

    private static readonly Dictionary<string, int> _eventVisitCounts = new();

    public static void ResetEventVisitCounts()
    {
        lock (_eventVisitCounts)
        {
            _eventVisitCounts.Clear();
        }
    }

    private static void ApplyEventRngSeed(EventModel eventModel)
    {
        try
        {
            if (eventModel?.Owner?.RunState?.Rng == null) return;

            int loop = RuntimeStateManager.CurrentEndlessLoopCount;
            int slot = eventModel.IsShared ? 0 : eventModel.Owner.RunState.GetPlayerSlotIndex(eventModel.Owner);
            string eventId = eventModel.Id?.Entry ?? "EVENT";
            string key = $"{eventId}_slot{slot}";

            int visitCount;
            lock (_eventVisitCounts)
            {
                _eventVisitCounts.TryGetValue(key, out visitCount);
                _eventVisitCounts[key] = visitCount + 1;
            }

            // On loop 0, visit 0, preserve vanilla deterministic seed
            if (loop == 0 && visitCount == 0)
            {
                return;
            }

            uint baseSeed = (uint)(GameHelper.GetRunSeed(eventModel.Owner.RunState.Rng) ?? 0UL);
            uint eventHash = (uint)StringHelper.GetDeterministicHashCode(eventId);

            uint seed = (uint)(baseSeed + (uint)slot + eventHash);
            if (loop > 0)
            {
                seed ^= ((uint)loop * 0x9E3779B9u);
            }
            if (visitCount > 0)
            {
                seed ^= ((uint)visitCount * 0xBF58476Du);
            }
            int floor = eventModel.Owner.RunState.TotalFloor;
            if (floor > 0)
            {
                seed ^= ((uint)floor * 0xD1B54A32u);
            }

            var newRng = GameHelper.CreateRng(seed, $"{eventId}_loop{loop}_v{visitCount}");
            EventModelRngProp?.GetSetMethod(true)?.Invoke(eventModel, new object[] { newRng });

            ModLogger.Debug($"MapGenerationHooks: Re-seeded {eventId} for Loop #{loop}, Visit #{visitCount}, Floor #{floor} -> Seed: {seed}");
        }
        catch (Exception ex)
        {
            ModLogger.Error("Error in ApplyEventRngSeed", ex);
        }
    }

    /// <summary>
    /// Re-seeds Ancient events (Neow, Pael, Tezcatara, etc.) dynamically during Endless Mode loops
    /// and repeated visits so each loop rolls fresh, distinct relics/options instead of repeating identically.
    /// </summary>
    [HarmonyPatch(typeof(AncientEventModel), "GenerateInitialOptionsWrapper")]
    public static class AncientEventModelGenerateInitialOptionsWrapperPatch
    {
        [HarmonyPrefix]
        public static void Prefix(AncientEventModel __instance)
        {
            ApplyEventRngSeed(__instance);
        }
    }

    /// <summary>
    /// Re-seeds standard events dynamically during Endless Mode loops and repeated visits.
    /// </summary>
    [HarmonyPatch(typeof(EventModel), "GenerateInitialOptionsWrapper")]
    public static class EventModelGenerateInitialOptionsWrapperPatch
    {
        [HarmonyPrefix]
        public static void Prefix(EventModel __instance)
        {
            if (!(__instance is AncientEventModel))
            {
                ApplyEventRngSeed(__instance);
            }
        }
    }

    /// <summary>
    /// Ensures Neow does not offer duplicate relics on subsequent loops unless 'Allow Multiple Relics' is explicitly enabled.
    /// </summary>
    [HarmonyPatch(typeof(RelicModel), "IsAllowedAtNeow")]
    public static class RelicModelIsAllowedAtNeowPatch
    {
        [HarmonyPostfix]
        public static void Postfix(RelicModel __instance, Player player, ref bool __result)
        {
            if (!__result) return;
            if (RunTweaksSaveManager.GetEffectivePreRunTweaks().AllowMultipleRelics) return;

            // In Endless mode or repeated visits, Neow should always offer fresh relics not yet owned by the player
            if (player?.Relics != null && player.Relics.Any(r => r.Id == __instance.Id))
            {
                __result = false;
            }
        }
    }

    #region Act Synchronization & Endless Boss Proceed Patches

    /// <summary>
    /// Resets ActChangeSynchronizer's _lastTransitioningActIndex if it would block transitioning from the current act.
    /// In vanilla, acts only increment monotonically (0 -> 1 -> 2).
    /// In Endless Mode, when looping from Act 3 back to Act 1, _lastTransitioningActIndex remains 2, causing
    /// ActChangeSynchronizer.OnPlayerReady to reject the player's ready vote as an outdated act packet.
    /// </summary>
    [HarmonyPatch(typeof(ActChangeSynchronizer), nameof(ActChangeSynchronizer.OnPlayerReady))]
    public static class ActChangeSynchronizerOnPlayerReadyPatch
    {
        [HarmonyPrefix]
        public static void Prefix(ActChangeSynchronizer __instance, int actIndex)
        {
            if (RuntimeStateManager.CurrentEndlessLoopCount <= 0) return;

            try
            {
                if (ActChangeSyncLastActField != null)
                {
                    int lastAct = (int)(ActChangeSyncLastActField.GetValue(__instance) ?? -1);
                    if (lastAct > actIndex)
                    {
                        ModLogger.Debug($"ActChangeSynchronizerOnPlayerReadyPatch: Resetting _lastTransitioningActIndex from {lastAct} to -1 for actIndex={actIndex} (Endless Mode).");
                        ActChangeSyncLastActField.SetValue(__instance, -1);
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in ActChangeSynchronizerOnPlayerReadyPatch", ex);
            }
        }
    }

    /// <summary>
    /// Ensures that whenever an act is loaded or set (e.g. entering Act 0 on loop),
    /// _lastTransitioningActIndex is cleared if it exceeds the new act index.
    /// </summary>
    [HarmonyPatch(typeof(RunManager), nameof(RunManager.SetActInternal))]
    public static class RunManagerSetActInternalPatch
    {
        [HarmonyPostfix]
        public static void Postfix(RunManager __instance, int actIndex)
        {
            try
            {
                if (__instance.ActChangeSynchronizer != null && ActChangeSyncLastActField != null)
                {
                    int lastAct = (int)(ActChangeSyncLastActField.GetValue(__instance.ActChangeSynchronizer) ?? -1);
                    if (lastAct >= actIndex)
                    {
                        ActChangeSyncLastActField.SetValue(__instance.ActChangeSynchronizer, -1);
                        ModLogger.Debug($"RunManagerSetActInternalPatch: Reset _lastTransitioningActIndex from {lastAct} to -1 for act {actIndex}.");
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in RunManagerSetActInternalPatch", ex);
            }
        }
    }

    /// <summary>
    /// Ensures that when the player clicks Proceed on the rewards screen in a boss room,
    /// _lastTransitioningActIndex is guaranteed to be reset before SetLocalPlayerReady is called.
    /// </summary>
    [HarmonyPatch(typeof(NRewardsScreen), "OnProceedButtonPressed")]
    public static class NRewardsScreenOnProceedButtonPressedPatch
    {
        [HarmonyPrefix]
        public static void Prefix(NRewardsScreen __instance)
        {
            try
            {
                var runState = RunManager.Instance?.DebugOnlyGetState();
                if (RunManager.Instance?.ActChangeSynchronizer != null && runState != null && ActChangeSyncLastActField != null)
                {
                    int lastAct = (int)(ActChangeSyncLastActField.GetValue(RunManager.Instance.ActChangeSynchronizer) ?? -1);
                    if (lastAct >= runState.CurrentActIndex)
                    {
                        ActChangeSyncLastActField.SetValue(RunManager.Instance.ActChangeSynchronizer, -1);
                        ModLogger.Debug($"NRewardsScreenOnProceedButtonPressedPatch: Resetting _lastTransitioningActIndex from {lastAct} to -1.");
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in NRewardsScreenOnProceedButtonPressedPatch", ex);
            }
        }
    }

    /// <summary>
    /// When entering or reloading a combat room, if it is a completed Boss room, ensure the Proceed button is available.
    /// If it is an active combat room (e.g. at the start of boss combat), explicitly ensure ProceedButton is hidden.
    /// </summary>
    [HarmonyPatch(typeof(NCombatRoom), nameof(NCombatRoom._Ready))]
    public static class NCombatRoomReadyPatch
    {
        [HarmonyPostfix]
        public static void Postfix(NCombatRoom __instance)
        {
            try
            {
                if (__instance.Mode == CombatRoomMode.FinishedCombat)
                {
                    RescueBossRoomProceed();
                }
                else if (__instance.Mode != CombatRoomMode.VisualOnly)
                {
                    var proceedBtn = __instance.ProceedButton;
                    if (proceedBtn != null && GodotObject.IsInstanceValid(proceedBtn) && proceedBtn.Visible)
                    {
                        proceedBtn.Visible = false;
                        proceedBtn.Disable();
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in NCombatRoomReadyPatch", ex);
            }
        }
    }

    /// <summary>
    /// When NRewardsScreen updates its state (e.g. all rewards collected or screen completing),
    /// ensure the boss room proceed button is safely enabled.
    /// </summary>
    [HarmonyPatch(typeof(NRewardsScreen), "UpdateScreenState")]
    public static class NRewardsScreenUpdateScreenStatePatch
    {
        [HarmonyPostfix]
        public static void Postfix(NRewardsScreen __instance)
        {
            try
            {
                RescueBossRoomProceed();
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in NRewardsScreenUpdateScreenStatePatch", ex);
            }
        }
    }

    #endregion
}
