using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using AIOTweaks.Core;
using AIOTweaks.Core.Config;
using AIOTweaks.Core.Logging;
using AIOTweaks.Core.State;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace AIOTweaks.Hooks;

[JsonSerializable(typeof(ActiveRunTweaksSnapshot))]
[JsonSerializable(typeof(CardCostOverrideEntry))]
[JsonSerializable(typeof(List<CardCostOverrideEntry>))]
[JsonSourceGenerationOptions(WriteIndented = true, PropertyNameCaseInsensitive = true)]
internal partial class ActiveRunTweaksJsonContext : JsonSerializerContext
{
}

/// <summary>
/// Serializable data container representing the immutable pre-run configuration snapshot bound to an active run.
/// Persists across game restarts, quits, relogs, and endless loops.
/// </summary>
public sealed class ActiveRunTweaksSnapshot
{
    [JsonPropertyName("profileId")]
    public int ProfileId { get; set; } = 0;

    [JsonPropertyName("startTime")]
    public long StartTime { get; set; } = 0;

    [JsonPropertyName("runSeed")]
    public string RunSeed { get; set; } = "";

    [JsonPropertyName("isCustom")]
    public bool IsCustom { get; set; } = false;

    [JsonPropertyName("endlessLoopCount")]
    public int EndlessLoopCount { get; set; } = 0;

    [JsonPropertyName("savedAtUtc")]
    public DateTime SavedAtUtc { get; set; } = DateTime.UtcNow;

    [JsonPropertyName("preRunTweaks")]
    public PreRunTweaksConfig PreRunTweaks { get; set; } = new();

    [JsonPropertyName("customCardCosts")]
    public List<CardCostOverrideEntry> CustomCardCosts { get; set; } = new();

    public static PreRunTweaksConfig ClonePreRunTweaks(PreRunTweaksConfig source)
    {
        return source?.Clone() ?? new PreRunTweaksConfig();
    }
}

/// <summary>
/// Manages persistence, lifecycle, and retrieval of active run pre-run tweaks.
/// Ensures runs generated with custom map generation parameters remain immutable across sessions,
/// endless loops inherit the original snapshot, and default vanilla runs remain non-custom.
/// </summary>
public static class RunTweaksSaveManager
{
    private const string SnapshotFilePrefix = "active_run_tweaks_p";
    private static readonly object FileLock = new();
    private static readonly ConditionalWeakTable<CardModel, StrongBox<int>> CustomCardCostTable = new();

    private static readonly JsonSerializerOptions JsonOpts = new(ActiveRunTweaksJsonContext.Default.Options)
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static ActiveRunTweaksSnapshot? ActiveSnapshot { get; private set; } = null;
    public static bool HasActiveRunSnapshot => ActiveSnapshot != null;

    public static string GetSnapshotPath(int profileId)
    {
        string rootDir = ModLogger.GetModRootDirectory();
        return Path.Combine(rootDir, $"{SnapshotFilePrefix}{profileId}.json");
    }

    public static int GetCurrentProfileId()
    {
        try
        {
            if (MegaCrit.Sts2.Core.Saves.SaveManager.Instance != null)
            {
                return MegaCrit.Sts2.Core.Saves.SaveManager.Instance.CurrentProfileId;
            }
        }
        catch { }
        return 0;
    }

    public static void Initialize()
    {
        ModLogger.Verbose("RunTweaksSaveManager", "Initializing RunTweaksSaveManager subsystem...");
        TryLoadFromDisk(GetCurrentProfileId());
    }

    public static bool TryLoadFromDisk(int profileId)
    {
        lock (FileLock)
        {
            try
            {
                string path = GetSnapshotPath(profileId);
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    var loaded = JsonSerializer.Deserialize<ActiveRunTweaksSnapshot>(json, JsonOpts);
                    if (loaded != null)
                    {
                        ActiveSnapshot = loaded;
                        RuntimeStateManager.CurrentEndlessLoopCount = loaded.EndlessLoopCount;
                        ModLogger.Debug($"RunTweaksSaveManager: Loaded persisted active run snapshot for profile {profileId} (IsCustom={loaded.IsCustom}, RoomCount={loaded.PreRunTweaks.MapRoomCount}, Endless={loaded.PreRunTweaks.EndlessMode.Enabled}, Loop={loaded.EndlessLoopCount})");
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error($"RunTweaksSaveManager: Error reading snapshot for profile {profileId}", ex);
            }
            return false;
        }
    }

    public static void SaveActiveSnapshot()
    {
        if (ActiveSnapshot == null) return;
        lock (FileLock)
        {
            try
            {
                string path = GetSnapshotPath(ActiveSnapshot.ProfileId);
                string? dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                string json = JsonSerializer.Serialize(ActiveSnapshot, JsonOpts);
                string tmpPath = path + ".tmp";
                File.WriteAllText(tmpPath, json);
                File.Move(tmpPath, path, overwrite: true);
                ModLogger.Debug($"RunTweaksSaveManager: Saved active run tweaks snapshot to {path}");
            }
            catch (Exception ex)
            {
                ModLogger.Error("RunTweaksSaveManager: Failed to write active run tweaks snapshot", ex);
            }
        }
    }

    public static void StartNewRun(RunState runState)
    {
        int profileId = GetCurrentProfileId();
        var pendingTweaks = ConfigManager.Current.PreRunTweaks;

        bool isCustom = IsCustomRun(pendingTweaks);

        var snapshot = new ActiveRunTweaksSnapshot
        {
            ProfileId = profileId,
            StartTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            RunSeed = runState?.Rng?.StringSeed ?? GameHelper.GetRunSeed(runState?.Rng)?.ToString() ?? "",
            IsCustom = isCustom,
            EndlessLoopCount = 0,
            SavedAtUtc = DateTime.UtcNow,
            PreRunTweaks = ActiveRunTweaksSnapshot.ClonePreRunTweaks(pendingTweaks)
        };

        ActiveSnapshot = snapshot;
        CustomCardCostTable.Clear();
        RuntimeStateManager.CurrentEndlessLoopCount = 0;
        RuntimeStateManager.FreeMapNavigationEnabled = snapshot.PreRunTweaks.FreeMapNavigation;
        PauseMenuHooks.ResetDeadRunCheckCache();
        EndlessModeHooks.ResetEventVisitCounts();
        SaveActiveSnapshot();

#if DEBUG
        AIOTweaks.Core.Diagnostics.RunDiagnosticLogger.StartRunSession(runState, snapshot, ConfigManager.Current);
#endif

        ModLogger.Debug($"RunTweaksSaveManager: Started NEW run snapshot (Profile={profileId}, IsCustom={isCustom}, RoomCount={snapshot.PreRunTweaks.MapRoomCount}, Endless={snapshot.PreRunTweaks.EndlessMode.Enabled})");
    }

    public static void LoadSavedRun(RunState runState, MegaCrit.Sts2.Core.Saves.SerializableRun? save)
    {
        int profileId = GetCurrentProfileId();
        ModLogger.Verbose("RunTweaksSaveManager", $"Loading saved run for profile {profileId}...");

        bool loaded = TryLoadFromDisk(profileId);
        if (loaded && ActiveSnapshot != null)
        {
            string runSeed = runState?.Rng?.StringSeed ?? GameHelper.GetRunSeed(runState?.Rng)?.ToString() ?? "";
            if (!string.IsNullOrEmpty(ActiveSnapshot.RunSeed) &&
                !string.IsNullOrEmpty(runSeed) &&
                !string.Equals(ActiveSnapshot.RunSeed, runSeed, StringComparison.OrdinalIgnoreCase))
            {
                ModLogger.Warn($"RunTweaksSaveManager: Discarding stale snapshot (seed '{ActiveSnapshot.RunSeed}') that does not match loaded run (seed '{runSeed}').");
                ActiveSnapshot = null;
                loaded = false;
            }
        }

        if (!loaded)
        {
            // If no custom snapshot was saved on disk for this run, the run was started as a vanilla default run.
            // Create a clean default snapshot so pending modified menu tweaks do NOT contaminate this existing run.
            ModLogger.Debug($"RunTweaksSaveManager: No custom snapshot found on disk for profile {profileId}. Binding clean default snapshot (GameMode.Standard).");
            ActiveSnapshot = new ActiveRunTweaksSnapshot
            {
                ProfileId = profileId,
                StartTime = save?.StartTime ?? 0,
                IsCustom = false,
                EndlessLoopCount = 0,
                PreRunTweaks = new PreRunTweaksConfig()
            };
            RuntimeStateManager.CurrentEndlessLoopCount = 0;
            RuntimeStateManager.FreeMapNavigationEnabled = false;
        }
        else if (ActiveSnapshot != null)
        {
            RuntimeStateManager.CurrentEndlessLoopCount = ActiveSnapshot.EndlessLoopCount;
            RuntimeStateManager.FreeMapNavigationEnabled = ActiveSnapshot.PreRunTweaks.FreeMapNavigation;
        }
        ApplySavedCustomCardCosts(runState);
        PauseMenuHooks.ResetDeadRunCheckCache();
        EndlessModeHooks.ResetEventVisitCounts();

#if DEBUG
        AIOTweaks.Core.Diagnostics.RunDiagnosticLogger.StartRunSession(runState, ActiveSnapshot, ConfigManager.Current);
#endif
    }

    public static void ClearActiveRun(string reason)
    {
        int profileId = ActiveSnapshot?.ProfileId ?? GetCurrentProfileId();
        ModLogger.Debug($"RunTweaksSaveManager: Clearing active run snapshot (Reason: {reason}, Profile: {profileId}).");

#if DEBUG
        AIOTweaks.Core.Diagnostics.RunDiagnosticLogger.CloseRunSession(reason);
#endif

        ActiveSnapshot = null;
        CustomCardCostTable.Clear();
        RuntimeStateManager.CurrentEndlessLoopCount = 0;
        RuntimeStateManager.FreeMapNavigationEnabled = false;
        EndlessModeHooks.ResetEventVisitCounts();

        lock (FileLock)
        {
            try
            {
                string path = GetSnapshotPath(profileId);
                if (File.Exists(path))
                {
                    File.Delete(path);
                    ModLogger.Verbose("RunTweaksSaveManager", $"Deleted snapshot file: {path}");
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error($"RunTweaksSaveManager: Failed to delete snapshot file for profile {profileId}", ex);
            }
        }
    }

    public static string? GetActiveRunSeed()
    {
        string? s = ActiveSnapshot?.RunSeed;
        if (!string.IsNullOrEmpty(s)) return s;
        if (RunManager.Instance != null)
        {
            var runState = MapGenerationHooks.GetRunState(RunManager.Instance);
            return runState?.Rng?.StringSeed;
        }
        return null;
    }

    public static void IncrementEndlessLoop()
    {
        if (ActiveSnapshot != null)
        {
            ActiveSnapshot.PreRunTweaks.EndlessMode.Enabled = true;
            ActiveSnapshot.EndlessLoopCount++;
            RuntimeStateManager.CurrentEndlessLoopCount = ActiveSnapshot.EndlessLoopCount;
            SaveActiveSnapshot();
            ModLogger.Debug($"RunTweaksSaveManager: Endless loop incremented to {ActiveSnapshot.EndlessLoopCount} (Scaling factor: {Math.Pow(ActiveSnapshot.PreRunTweaks.EndlessMode.EnemyScalingMultiplier, ActiveSnapshot.EndlessLoopCount):F2}x)");
        }
        else
        {
            RuntimeStateManager.CurrentEndlessLoopCount++;
        }
    }

    public static bool IsEndlessModeActive()
    {
        if (ActiveSnapshot != null)
        {
            return ActiveSnapshot.PreRunTweaks.EndlessMode.Enabled;
        }
        return ConfigManager.Current?.PreRunTweaks?.EndlessMode?.Enabled ?? false;
    }

    public static bool IsFreeMapNavigationActive()
    {
        if (ActiveSnapshot != null)
        {
            return ActiveSnapshot.PreRunTweaks.FreeMapNavigation || RuntimeStateManager.FreeMapNavigationEnabled;
        }
        return RuntimeStateManager.FreeMapNavigationEnabled || (ConfigManager.Current?.PreRunTweaks?.FreeMapNavigation ?? false);
    }

    public static void SetFreeMapNavigation(bool enabled)
    {
        RuntimeStateManager.FreeMapNavigationEnabled = enabled;
        if (ConfigManager.Current?.PreRunTweaks != null)
        {
            ConfigManager.Current.PreRunTweaks.FreeMapNavigation = enabled;
        }
        if (ActiveSnapshot?.PreRunTweaks != null)
        {
            ActiveSnapshot.PreRunTweaks.FreeMapNavigation = enabled;
            if (enabled)
            {
                EnsureActiveRunMarkedCustomIfNeeded();
            }
            SaveActiveSnapshot();
        }
        else if (enabled)
        {
            GameHelper.EnsureCustomRunMode();
        }
        ModLogger.Debug($"RunTweaksSaveManager: FreeMapNavigation set to {enabled} (ActiveSnapshot={(ActiveSnapshot != null ? "updated" : "none")})");
    }

    public static PreRunTweaksConfig GetEffectivePreRunTweaks()
    {
        return ActiveSnapshot?.PreRunTweaks ?? ConfigManager.Current.PreRunTweaks;
    }

    public static bool IsMapTweakModified(PreRunTweaksConfig preRun) => preRun?.IsMapTweakModified() ?? false;

    public static bool IsCustomRun(PreRunTweaksConfig preRun) => preRun?.IsCustomRun() ?? false;

    public static bool IsCustomRunPending() => IsCustomRun(ConfigManager.Current.PreRunTweaks);

    public static bool AreMapTweaksModified() => IsMapTweakModified(GetEffectivePreRunTweaks());

    public static bool IsRunActiveAndCustom() => ActiveSnapshot?.IsCustom == true;

    /// <summary>
    /// Marks the active run (both RunState and ActiveSnapshot) as Custom when a gameplay tweak
    /// is enabled or modified mid-run so achievements/leaderboards are guarded consistently.
    /// </summary>
    public static void EnsureActiveRunMarkedCustomIfNeeded()
    {
        GameHelper.EnsureCustomRunMode();
        if (ActiveSnapshot == null || ActiveSnapshot.IsCustom)
        {
            return;
        }

        ActiveSnapshot.IsCustom = true;
        SaveActiveSnapshot();
        ModLogger.Debug("RunTweaksSaveManager: Marked active run snapshot as Custom due to live tweak modification.");
    }

    public static void RecordCustomCardCost(CardModel? deckCard, int cost)
    {
        if (deckCard == null) return;
        int safeCost = Math.Max(0, cost);
        if (CustomCardCostTable.TryGetValue(deckCard, out var box))
        {
            box.Value = safeCost;
        }
        else
        {
            CustomCardCostTable.Add(deckCard, new StrongBox<int>(safeCost));
        }
        SyncCustomCardCostsToSnapshot(GameHelper.GetActivePlayer(), saveToDisk: true);
    }

    public static void ClearCustomCardCost(CardModel? deckCard)
    {
        if (deckCard == null) return;
        CustomCardCostTable.Remove(deckCard);
        SyncCustomCardCostsToSnapshot(GameHelper.GetActivePlayer(), saveToDisk: true);
    }

    public static bool TryGetCustomCardCost(CardModel? card, out int cost)
    {
        if (card != null)
        {
            if (CustomCardCostTable.TryGetValue(card, out var box))
            {
                cost = box.Value;
                return true;
            }
            if (card.DeckVersion != null && CustomCardCostTable.TryGetValue(card.DeckVersion, out var deckBox))
            {
                cost = deckBox.Value;
                return true;
            }
        }
        cost = 0;
        return false;
    }

    public static void SyncCustomCardCostsToSnapshot(MegaCrit.Sts2.Core.Entities.Players.Player? player, bool saveToDisk = true)
    {
        if (ActiveSnapshot == null) return;

        var entries = new List<CardCostOverrideEntry>();
        var deckCards = player?.Deck?.Cards;
        if (deckCards != null)
        {
            for (int i = 0; i < deckCards.Count; i++)
            {
                var card = deckCards[i];
                if (card != null && CustomCardCostTable.TryGetValue(card, out var box))
                {
                    entries.Add(new CardCostOverrideEntry
                    {
                        DeckIndex = i,
                        CardType = card.GetType().Name,
                        Cost = box.Value
                    });
                }
            }
        }

        var previous = ActiveSnapshot.CustomCardCosts;
        if (previous != null && previous.Count == entries.Count)
        {
            bool identical = true;
            for (int i = 0; i < entries.Count; i++)
            {
                if (previous[i].DeckIndex != entries[i].DeckIndex ||
                    previous[i].Cost != entries[i].Cost ||
                    !string.Equals(previous[i].CardType, entries[i].CardType, StringComparison.OrdinalIgnoreCase))
                {
                    identical = false;
                    break;
                }
            }
            if (identical) return;
        }

        ActiveSnapshot.CustomCardCosts = entries;
        if (saveToDisk)
        {
            SaveActiveSnapshot();
        }
    }

    private static void ApplySavedCustomCardCosts(RunState? runState)
    {
        CustomCardCostTable.Clear();
        var entries = ActiveSnapshot?.CustomCardCosts;
        if (entries == null || entries.Count == 0 || runState?.Players == null) return;

        var player = LocalContext.GetMe(runState.Players) ?? runState.Players.FirstOrDefault(p => p != null);

        var deckCards = player?.Deck?.Cards;
        if (deckCards == null || deckCards.Count == 0) return;

        foreach (var entry in entries)
        {
            if (entry == null || entry.DeckIndex < 0 || entry.DeckIndex >= deckCards.Count) continue;
            var card = deckCards[entry.DeckIndex];
            if (card == null || !card.GetType().Name.Equals(entry.CardType, StringComparison.OrdinalIgnoreCase)) continue;
            if (card.EnergyCost == null || card.EnergyCost.CostsX) continue;

            int safeCost = Math.Max(0, entry.Cost);
            try
            {
                card.EnergyCost.SetCustomBaseCost(safeCost);
                CustomCardCostTable.AddOrUpdate(card, new StrongBox<int>(safeCost));
            }
            catch { }
        }

        if (player?.PlayerCombatState?.AllCards != null)
        {
            foreach (var combatCard in player.PlayerCombatState.AllCards)
            {
                if (combatCard?.DeckVersion != null && CustomCardCostTable.TryGetValue(combatCard.DeckVersion, out var box))
                {
                    try { combatCard.EnergyCost?.SetCustomBaseCost(box.Value); } catch { }
                }
            }
        }
    }
}
