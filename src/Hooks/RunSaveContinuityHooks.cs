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
/// Run lifecycle, fair-play embarkation checks, save-file deletion failsafes, and mid-room reload reconstruction.
/// </summary>
public static class RunSaveContinuityHooks
{
    private static readonly FieldInfo? SaveManagerSaveStoreField = typeof(SaveManager).GetField("_saveStore", BindingFlags.Instance | BindingFlags.NonPublic);

    /// <summary>
    /// Enforces fair play on singleplayer/new run embarkation:
    /// If tweaks are customized, marks the run as Custom (Seeded/Fair mode)
    /// to disable achievements and epoch unlocks.
    /// If defaults are used, preserves standard progression.
    /// </summary>
    [HarmonyPatch(typeof(RunState), nameof(RunState.CreateForNewRun))]
    public static class RunStateCreateForNewRunPatch
    {
        [HarmonyPrefix]
        public static void Prefix(ref string seed)
        {
            try
            {
                var customSeed = ConfigManager.Current.PreRunTweaks.CustomSeed?.Trim();
                if (!string.IsNullOrWhiteSpace(customSeed))
                {
                    string canonical = MegaCrit.Sts2.Core.Helpers.SeedHelper.CanonicalizeSeed(customSeed);
                    seed = canonical;
                    ModLogger.Debug($"SeedingSystem: Custom seed '{canonical}' applied to new run.");
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error applying custom seed in RunState.CreateForNewRun", ex);
            }
        }

        [HarmonyPostfix]
        public static void Postfix(RunState __result)
        {
            try
            {
                if (__result == null) return;

                var customSeed = ConfigManager.Current.PreRunTweaks.CustomSeed?.Trim();
                if (!string.IsNullOrWhiteSpace(customSeed) || RunTweaksSaveManager.IsCustomRunPending())
                {
                    GameHelper.MarkRunStateCustom(__result);
                    ModLogger.Debug($"Pre-run tweaks or custom seed active: Marked new run as Custom (Fair Mode). GameMode={__result.GameMode}, Seed={GameHelper.GetRunSeed(__result.Rng)}");
                }
                else
                {
                    ModLogger.Debug($"SeedingSystem: Fresh procedural random seed used for standard run (GameMode={__result.GameMode}).");
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error evaluating fair play custom state in RunState.CreateForNewRun", ex);
            }
        }
    }

    /// <summary>
    /// Prevents 'Seed should not be changed in standard mode!' NotImplementedException
    /// in NCharacterSelectScreen.SeedChanged when seeds are modified.
    /// </summary>
    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect.NCharacterSelectScreen), "SeedChanged")]
    public static class NCharacterSelectScreenSeedChangedPatch
    {
        [HarmonyPrefix]
        public static bool Prefix()
        {
            return false;
        }
    }

    /// <summary>
    /// Enforces fair play on shared/multiplayer run creation.
    /// </summary>
    [HarmonyPatch(typeof(RunState), "CreateShared")]
    public static class RunStateCreateSharedPatch
    {
        [HarmonyPostfix]
        public static void Postfix(RunState __result)
        {
            try
            {
                if (__result == null) return;

                ModLogger.Verbose("MapGenerationHooks", $"RunState.CreateShared postfix evaluating GameMode: {__result.GameMode}");
                if (RunTweaksSaveManager.IsCustomRunPending())
                {
                    GameHelper.MarkRunStateCustom(__result);
                    ModLogger.Debug($"Pre-run tweaks are modified: Marked shared run as Custom (Seeded/Fair Mode, GameMode={__result.GameMode}).");
                }
                else
                {
                    ModLogger.Debug("Shared map generation tweaks at game default: Proceeding with standard run.");
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error evaluating fair play custom state in RunState.CreateShared", ex);
            }
        }
    }

    #region Run Lifecycle & Persistence Patches

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.SetUpNewSingleplayer))]
    public static class RunManagerSetUpNewSingleplayerPatch
    {
        [HarmonyPrefix]
        public static void Prefix(RunState state)
        {
            try
            {
                RunTweaksSaveManager.StartNewRun(state);
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in RunManagerSetUpNewSingleplayerPatch snapshotting active run tweaks", ex);
            }
        }
    }

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.SetUpNewMultiplayer))]
    public static class RunManagerSetUpNewMultiplayerPatch
    {
        [HarmonyPrefix]
        public static void Prefix(RunState state)
        {
            try
            {
                RunTweaksSaveManager.StartNewRun(state);
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in RunManagerSetUpNewMultiplayerPatch snapshotting active run tweaks", ex);
            }
        }
    }

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.SetUpSavedSingleplayer))]
    public static class RunManagerSetUpSavedSingleplayerPatch
    {
        [HarmonyPrefix]
        public static void Prefix(RunState state, MegaCrit.Sts2.Core.Saves.SerializableRun save)
        {
            try
            {
                RunTweaksSaveManager.LoadSavedRun(state, save);
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in RunManagerSetUpSavedSingleplayerPatch loading active run tweaks snapshot", ex);
            }
        }
    }

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.SetUpSavedMultiplayer))]
    public static class RunManagerSetUpSavedMultiplayerPatch
    {
        [HarmonyPrefix]
        public static void Prefix(RunState state, MegaCrit.Sts2.Core.Multiplayer.Game.Lobby.LoadRunLobby lobby)
        {
            try
            {
                RunTweaksSaveManager.LoadSavedRun(state, lobby?.Run);
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in RunManagerSetUpSavedMultiplayerPatch loading active run tweaks snapshot", ex);
            }
        }
    }

    [HarmonyPatch(typeof(RunManager), "AbandonInternal")]
    public static class RunManagerAbandonPatch
    {
        [HarmonyPostfix]
        public static void Postfix()
        {
            try
            {
                RunTweaksSaveManager.ClearActiveRun("Abandon");
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in RunManagerAbandonPatch clearing active run snapshot", ex);
            }
        }
    }

    [HarmonyPatch(typeof(RunManager), "GuaranteeKillAllPlayers")]
    public static class RunManagerGuaranteeKillAllPlayersPatch
    {
        [HarmonyPostfix]
        public static void Postfix()
        {
            try
            {
                RunTweaksSaveManager.ClearActiveRun("PlayerDeath");
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in RunManagerGuaranteeKillAllPlayersPatch clearing active run snapshot", ex);
            }
        }
    }
    [HarmonyPatch(typeof(RunManager), "WinRun")]
    public static class RunManagerWinRunPatch
    {
        [HarmonyPostfix]
        public static void Postfix()
        {
            try
            {
                RunTweaksSaveManager.ClearActiveRun("WinRun");
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in RunManagerWinRunPatch clearing active run snapshot", ex);
            }
        }
    }

    #endregion

    #region Abandon Run & File Deletion Failsafes

    /// <summary>
    /// Forcefully deletes the current profile's active run save file from local storage and the save store.
    /// Scoped strictly to the active profile and save type (singleplayer vs multiplayer) to never touch other profiles,
    /// vanilla runs, or other Steam accounts.
    /// </summary>
    public static void ForceDeleteCurrentRunSaves(bool multiplayer = false)
    {
        try
        {
            if (MegaCrit.Sts2.Core.Saves.SaveManager.Instance?.IsProfileInitialized != true)
            {
                return;
            }

            int currentProfile = MegaCrit.Sts2.Core.Saves.SaveManager.Instance.CurrentProfileId;
            string[] relativeFiles = multiplayer
                ? new[] { "current_run_mp.save", "current_run_mp.save.backup" }
                : new[] { "current_run.save", "current_run.save.backup" };

            foreach (var file in relativeFiles)
            {
                try
                {
                    string scopedPath = MegaCrit.Sts2.Core.Saves.UserDataPathProvider.GetProfileScopedPath(currentProfile, $"saves/{file}", null, null);
                    DeletePhysicalFile(scopedPath);
                }
                catch { }

                try
                {
                    if (SaveManagerSaveStoreField?.GetValue(MegaCrit.Sts2.Core.Saves.SaveManager.Instance) is ISaveStore store)
                    {
                        store.DeleteFile(MegaCrit.Sts2.Core.Saves.Managers.RunSaveManager.GetRunSavePath(currentProfile, file));
                    }
                }
                catch { }
            }
        }
        catch (Exception ex)
        {
            ModLogger.Error("Error in ForceDeleteCurrentRunSaves", ex);
        }
    }

    public static void DeletePhysicalFile(string? godotOrOsPath)
    {
        try
        {
            if (string.IsNullOrEmpty(godotOrOsPath)) return;
            string globalPath = ProjectSettings.GlobalizePath(godotOrOsPath);
            if (File.Exists(globalPath))
            {
                File.Delete(globalPath);
                ModLogger.Debug($"DeletePhysicalFile: Deleted {globalPath}");
            }
            if (File.Exists(godotOrOsPath))
            {
                File.Delete(godotOrOsPath);
                ModLogger.Debug($"DeletePhysicalFile: Deleted {godotOrOsPath}");
            }
        }
        catch { }
    }

    [HarmonyPatch(typeof(GodotFileIo), nameof(GodotFileIo.DeleteFile))]
    public static class GodotFileIoDeleteFilePatch
    {
        [HarmonyPostfix]
        public static void Postfix(GodotFileIo __instance, string path)
        {
            try
            {
                string fullPath = __instance.GetFullPath(path);
                DeletePhysicalFile(fullPath);
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Saves.SaveManager), nameof(MegaCrit.Sts2.Core.Saves.SaveManager.DeleteCurrentRun))]
    public static class SaveManagerDeleteCurrentRunPatch
    {
        [HarmonyPrefix]
        public static bool Prefix()
        {
            if (PauseMenuHooks.IsSavingAndQuitting)
            {
                ModLogger.Debug("[SaveManagerDeleteCurrentRunPatch] Suppressed DeleteCurrentRun because Save & Quit is in progress.");
                return false;
            }
            return true;
        }

        [HarmonyPostfix]
        public static void Postfix()
        {
            if (PauseMenuHooks.IsSavingAndQuitting)
                return;

            try
            {
                ForceDeleteCurrentRunSaves();
                RunTweaksSaveManager.ClearActiveRun("DeleteCurrentRun");
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in SaveManagerDeleteCurrentRunPatch clearing active run snapshot", ex);
            }
        }
    }

    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Saves.SaveManager), nameof(MegaCrit.Sts2.Core.Saves.SaveManager.DeleteCurrentMultiplayerRun))]
    public static class SaveManagerDeleteCurrentMultiplayerRunPatch
    {
        [HarmonyPrefix]
        public static bool Prefix()
        {
            if (PauseMenuHooks.IsSavingAndQuitting)
            {
                ModLogger.Debug("[SaveManagerDeleteCurrentMultiplayerRunPatch] Suppressed DeleteCurrentMultiplayerRun because Save & Quit is in progress.");
                return false;
            }
            return true;
        }

        [HarmonyPostfix]
        public static void Postfix()
        {
            if (PauseMenuHooks.IsSavingAndQuitting)
                return;

            try
            {
                ForceDeleteCurrentRunSaves(multiplayer: true);
                RunTweaksSaveManager.ClearActiveRun("DeleteCurrentMultiplayerRun");
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in SaveManagerDeleteCurrentMultiplayerRunPatch clearing active run snapshot", ex);
            }
        }
    }

    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Nodes.CommonUi.NAbandonRunConfirmPopup), "OnYesButtonPressed")]
    public static class NAbandonRunConfirmPopupOnYesButtonPressedPatch
    {
        [HarmonyPrefix]
        public static void Prefix()
        {
            try
            {
                ForceDeleteCurrentRunSaves();
                RunTweaksSaveManager.ClearActiveRun("PopupYesButtonPressed");
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.NMainMenu), nameof(MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.NMainMenu.AbandonRun))]
    public static class NMainMenuAbandonRunPatch
    {
        [HarmonyPrefix]
        public static void Prefix(MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.NMainMenu __instance)
        {
            try
            {
                ForceDeleteCurrentRunSaves();
                RunTweaksSaveManager.ClearActiveRun("AbandonRun_Prefix");
            }
            catch { }
        }

        [HarmonyPostfix]
        public static void Postfix(MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.NMainMenu __instance)
        {
            try
            {
                ForceDeleteCurrentRunSaves();
                RunTweaksSaveManager.ClearActiveRun("AbandonRun_Postfix");

                // Ensure UI state reflects abandoned run even if RefreshButtons encountered an error
                var readRunSaveResultField = typeof(MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.NMainMenu).GetField("_readRunSaveResult", BindingFlags.Instance | BindingFlags.NonPublic);
                readRunSaveResultField?.SetValue(__instance, null);

                var singleplayerButtonField = typeof(MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.NMainMenu).GetField("_singleplayerButton", BindingFlags.Instance | BindingFlags.NonPublic);
                var singleplayerButton = singleplayerButtonField?.GetValue(__instance) as Control;
                if (singleplayerButton != null)
                {
                    singleplayerButton.Visible = true;
                    (singleplayerButton as MegaCrit.Sts2.Core.Nodes.GodotExtensions.NButton)?.Enable();
                }

                var abandonRunButtonField = typeof(MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.NMainMenu).GetField("_abandonRunButton", BindingFlags.Instance | BindingFlags.NonPublic);
                var abandonRunButton = abandonRunButtonField?.GetValue(__instance) as Control;
                if (abandonRunButton != null)
                {
                    abandonRunButton.Visible = false;
                }

                var continueButtonField = typeof(MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.NMainMenu).GetField("_continueButton", BindingFlags.Instance | BindingFlags.NonPublic);
                var continueButton = continueButtonField?.GetValue(__instance) as Control;
                if (continueButton != null)
                {
                    continueButton.Visible = false;
                    (continueButton as MegaCrit.Sts2.Core.Nodes.GodotExtensions.NButton)?.Disable();
                }

                var runInfoField = typeof(MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.NMainMenu).GetField("_runInfo", BindingFlags.Instance | BindingFlags.NonPublic);
                var runInfo = runInfoField?.GetValue(__instance);
                if (runInfo != null)
                {
                    var setResultMethod = runInfo.GetType().GetMethod("SetResult");
                    setResultMethod?.Invoke(runInfo, new object?[] { null });
                }

                var updateTimelineMethod = typeof(MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.NMainMenu).GetMethod("UpdateTimelineButtonBehavior", BindingFlags.Instance | BindingFlags.NonPublic);
                updateTimelineMethod?.Invoke(__instance, null);

                ActiveScreenContext.Instance?.Update();
                ModLogger.Debug("NMainMenuAbandonRunPatch: Main menu successfully forced to clean state.");
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in NMainMenuAbandonRunPatch.Postfix", ex);
            }
        }
    }

    #endregion

    /// <summary>
    /// Prevents duplicate increments to act visit counters (eventsVisited, normalEncountersVisited)
    /// when restoring an in-progress floor room from saved run history.
    /// </summary>
    [HarmonyPatch(typeof(ActModel), nameof(ActModel.MarkRoomVisited))]
    public static class ActModelMarkRoomVisitedPatch
    {
        public static bool SuppressNextMarkRoomVisited { get; set; } = false;

        [HarmonyPrefix]
        public static bool Prefix(RoomType roomType)
        {
            if (SuppressNextMarkRoomVisited)
            {
                SuppressNextMarkRoomVisited = false;
                ModLogger.Debug($"[ActModelMarkRoomVisitedPatch] Suppressed duplicate MarkRoomVisited for {roomType} to preserve act counter integrity.");
                return false;
            }
            return true;
        }
    }

    /// <summary>
    /// Harmony prefix on RunManager.EnterMapPointInternal.
    /// When continuing a run (!saveGame && preFinishedRoom == null), if the current floor has already
    /// been entered and recorded in MapPointHistory (e.g. from a previous mid-room quit or reload),
    /// reconstructs the exact original room (encounter, event, etc.) instead of letting STS2 roll a new room
    /// or advance to the next encounter/event.
    /// </summary>
    [HarmonyPatch(typeof(RunManager), "EnterMapPointInternal")]
    public static class RunManagerEnterMapPointInternalPatch
    {
        [HarmonyPrefix]
        public static void Prefix(RunManager __instance, int actFloor, ref MapPointType pointType, ref AbstractRoom? preFinishedRoom, bool saveGame)
        {
            try
            {
                // Only intervene when loading into a run (!saveGame) and no preFinishedRoom was provided by STS2 save data
                if (saveGame || preFinishedRoom != null)
                {
                    return;
                }

                var state = MapGenerationHooks.GetRunState(__instance);
                if (state == null)
                {
                    return;
                }

                int actIndex = state.CurrentActIndex;
                if (state.MapPointHistory == null || actIndex < 0 || actIndex >= state.MapPointHistory.Count)
                {
                    return;
                }

                var actHistory = state.MapPointHistory[actIndex];
                if (actHistory == null || actHistory.Count == 0)
                {
                    return;
                }

                MapPointHistoryEntry? historyEntry = null;
                if (RuntimeStateManager.CurrentEndlessLoopCount > 0)
                {
                    var latest = actHistory[^1];
                    if (latest != null && (latest.MapPointType == pointType || pointType == MapPointType.Unknown))
                    {
                        historyEntry = latest;
                    }
                }
                else
                {
                    int floorIndex = actFloor - 1;
                    if (floorIndex >= 0 && floorIndex < actHistory.Count)
                    {
                        var candidate = actHistory.Count > actFloor ? actHistory[^1] : actHistory[floorIndex];
                        if (candidate != null && (candidate.MapPointType == pointType || pointType == MapPointType.Unknown))
                        {
                            historyEntry = candidate;
                        }
                    }
                }

                if (historyEntry == null || historyEntry.Rooms == null || historyEntry.Rooms.Count == 0)
                {
                    return;
                }

                var roomEntry = historyEntry.Rooms[0];
                if (roomEntry == null)
                {
                    return;
                }

                ModLogger.Debug($"[RunManagerEnterMapPointInternalPatch] Detected pre-existing history entry for act {actIndex}, floor {actFloor}: RoomType={roomEntry.RoomType}, ModelId={roomEntry.ModelId}, MapPointType={historyEntry.MapPointType}");

                switch (roomEntry.RoomType)
                {
                    case RoomType.Monster:
                    case RoomType.Elite:
                    case RoomType.Boss:
                        if (roomEntry.ModelId != null)
                        {
                            var encounterModel = SaveUtil.EncounterOrDeprecated(roomEntry.ModelId);
                            if (encounterModel != null)
                            {
                                preFinishedRoom = new CombatRoom(encounterModel.ToMutable(), state);
                                pointType = historyEntry.MapPointType;
                                ActModelMarkRoomVisitedPatch.SuppressNextMarkRoomVisited = true;
                                ModLogger.Debug($"[RunManagerEnterMapPointInternalPatch] Restored preserved combat encounter '{encounterModel.Id.Entry}' for floor {actFloor} (pointType={pointType}).");
                            }
                        }
                        break;

                    case RoomType.Event:
                        if (roomEntry.ModelId != null)
                        {
                            var eventModel = SaveUtil.EventOrDeprecated(roomEntry.ModelId);
                            if (eventModel != null)
                            {
                                preFinishedRoom = new EventRoom(eventModel);
                                pointType = historyEntry.MapPointType;
                                ActModelMarkRoomVisitedPatch.SuppressNextMarkRoomVisited = true;
                                ModLogger.Debug($"[RunManagerEnterMapPointInternalPatch] Restored preserved event '{eventModel.Id.Entry}' for floor {actFloor} (pointType={pointType}).");
                            }
                        }
                        break;

                    case RoomType.Shop:
                        preFinishedRoom = new MerchantRoom();
                        pointType = historyEntry.MapPointType;
                        ActModelMarkRoomVisitedPatch.SuppressNextMarkRoomVisited = true;
                        ModLogger.Debug($"[RunManagerEnterMapPointInternalPatch] Restored preserved merchant room for floor {actFloor}.");
                        break;

                    case RoomType.RestSite:
                        preFinishedRoom = new RestSiteRoom();
                        pointType = historyEntry.MapPointType;
                        ActModelMarkRoomVisitedPatch.SuppressNextMarkRoomVisited = true;
                        ModLogger.Debug($"[RunManagerEnterMapPointInternalPatch] Restored preserved rest site room for floor {actFloor}.");
                        break;

                    case RoomType.Treasure:
                        preFinishedRoom = new TreasureRoom(state.CurrentActIndex);
                        pointType = historyEntry.MapPointType;
                        ActModelMarkRoomVisitedPatch.SuppressNextMarkRoomVisited = true;
                        ModLogger.Debug($"[RunManagerEnterMapPointInternalPatch] Restored preserved treasure room for floor {actFloor}.");
                        break;
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("[RunManagerEnterMapPointInternalPatch] Error while checking/restoring room from history", ex);
            }
        }

        [HarmonyFinalizer]
        public static Exception? Finalizer(Exception? __exception)
        {
            // Ensure a suppressed MarkRoomVisited flag can never leak to a subsequent room entry.
            ActModelMarkRoomVisitedPatch.SuppressNextMarkRoomVisited = false;
            return __exception;
        }
    }

}
