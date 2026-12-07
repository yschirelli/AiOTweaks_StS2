using System;
using System.Collections.Generic;
using AIOTweaks.Core.Config;
using AIOTweaks.Core.Logging;

namespace AIOTweaks.Core.State;

/// <summary>
/// Tracks in-memory runtime session state, active director overrides, and ensures non-destructive lifecycle reset.
/// </summary>
public static class RuntimeStateManager
{
    private static readonly object LockObject = new();

    public static bool GodModeEnabled
    {
        get => ConfigManager.Current.CombatSandbox.GodMode;
        set => ConfigManager.Current.CombatSandbox.GodMode = value;
    }

    public static bool InfiniteEnergyEnabled
    {
        get => ConfigManager.Current.CombatSandbox.InfiniteEnergy;
        set => ConfigManager.Current.CombatSandbox.InfiniteEnergy = value;
    }

    public static bool OneHitKillEnabled
    {
        get => ConfigManager.Current.CombatSandbox.OneHitKill;
        set => ConfigManager.Current.CombatSandbox.OneHitKill = value;
    }

    public static bool InfinitePotionsEnabled
    {
        get => ConfigManager.Current.CombatSandbox.InfinitePotions;
        set => ConfigManager.Current.CombatSandbox.InfinitePotions = value;
    }

    public static bool NoCardExhaustEnabled
    {
        get => ConfigManager.Current.CombatSandbox.NoCardExhaust;
        set => ConfigManager.Current.CombatSandbox.NoCardExhaust = value;
    }

    public static bool InfiniteStarsEnabled
    {
        get => ConfigManager.Current.CombatSandbox.InfiniteStars;
        set => ConfigManager.Current.CombatSandbox.InfiniteStars = value;
    }

    public static bool KeepBlockEnabled
    {
        get => ConfigManager.Current.CombatSandbox.KeepBlockBetweenTurns;
        set => ConfigManager.Current.CombatSandbox.KeepBlockBetweenTurns = value;
    }

    public static bool NoEtherealExhaustEnabled
    {
        get => ConfigManager.Current.CombatSandbox.NoEtherealExhaust;
        set => ConfigManager.Current.CombatSandbox.NoEtherealExhaust = value;
    }

    public static bool NoCardAfflictionsEnabled
    {
        get => ConfigManager.Current.CombatSandbox.NoCardAfflictions;
        set => ConfigManager.Current.CombatSandbox.NoCardAfflictions = value;
    }

    public static bool FreeMapNavigationEnabled { get; set; } = false;

    public static int CurrentEndlessLoopCount { get; set; } = 0;

    public static string? ForcedNextEventId { get; set; } = null;
    public static int? ForcedGoldDropAmount { get; set; } = null;
    public static int? OverrideCardDrawCount { get; set; } = null;

    public static event Action? OnStateReset;

    public static float SetGameSpeed(float scale)
    {
        float clamped = Math.Clamp(scale, 0.5f, 4.0f);
        bool isDefault = Math.Abs(clamped - 1.0f) <= 0.001f;
        float normalized = isDefault ? 1.0f : clamped;

        if (ConfigManager.Current?.PreRunTweaks != null)
        {
            ConfigManager.Current.PreRunTweaks.GameSpeedMultiplier = normalized;
        }

        try
        {
            bool modEnabled = ConfigManager.Current?.General?.Enabled ?? true;
            Godot.Engine.TimeScale = (!modEnabled || isDefault) ? 1.0 : normalized;
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"SetGameSpeed notice: {ex.Message}");
        }

        ModLogger.Info($"RuntimeStateManager: Game speed set to {normalized:F2}x (Engine.TimeScale={(isDefault ? 1.0 : normalized):F2}).");
        return normalized;
    }

    public static void ResetEngineTimeScale()
    {
        try
        {
            Godot.Engine.TimeScale = 1.0;
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"ResetEngineTimeScale notice: {ex.Message}");
        }
    }

    public static float GetEffectivePlayerDamageMultiplier()
    {
        float baseDmg = AIOTweaks.Hooks.RunTweaksSaveManager.GetEffectivePreRunTweaks().PlayerDamageMultiplier;
        return Math.Max(0.0f, baseDmg);
    }

    public static float GetEffectivePlayerDefendMultiplier()
    {
        float baseDef = AIOTweaks.Hooks.RunTweaksSaveManager.GetEffectivePreRunTweaks().PlayerDefendMultiplier;
        return Math.Max(0.0f, baseDef);
    }

    public static float GetEffectiveEnemyHealthMultiplier()
    {
        var tweaks = AIOTweaks.Hooks.RunTweaksSaveManager.GetEffectivePreRunTweaks();
        return ModMath.ComputeEndlessMultiplier(tweaks.EnemyHealthMultiplier, tweaks.EndlessMode.Enabled, tweaks.EndlessMode.EnemyScalingMultiplier, CurrentEndlessLoopCount, 0.01f);
    }

    public static float GetEffectiveEnemyDamageMultiplier()
    {
        var tweaks = AIOTweaks.Hooks.RunTweaksSaveManager.GetEffectivePreRunTweaks();
        return ModMath.ComputeEndlessMultiplier(tweaks.EnemyDamageMultiplier, tweaks.EndlessMode.Enabled, tweaks.EndlessMode.EnemyScalingMultiplier, CurrentEndlessLoopCount, 0.0f);
    }

    public static float GetEffectiveEnemyDefendMultiplier()
    {
        var tweaks = AIOTweaks.Hooks.RunTweaksSaveManager.GetEffectivePreRunTweaks();
        return ModMath.ComputeEndlessMultiplier(tweaks.EnemyDefendMultiplier, tweaks.EndlessMode.Enabled, tweaks.EndlessMode.EnemyScalingMultiplier, CurrentEndlessLoopCount, 0.0f);
    }

    /// <summary>
    /// Resets all transient in-run cheats and director overrides back to clean defaults when returning to menu or starting run.
    /// </summary>
    public static void ResetSessionState()
    {
        ModLogger.Verbose("RuntimeStateManager", "ResetSessionState: Resetting all active cheats, overrides, and queues...");
        bool sandboxChanged;
        lock (LockObject)
        {
            sandboxChanged = GodModeEnabled || InfiniteEnergyEnabled || OneHitKillEnabled || InfinitePotionsEnabled || NoCardExhaustEnabled
                || InfiniteStarsEnabled || KeepBlockEnabled || NoEtherealExhaustEnabled || NoCardAfflictionsEnabled;
            GodModeEnabled = false;
            InfiniteEnergyEnabled = false;
            OneHitKillEnabled = false;
            InfinitePotionsEnabled = false;
            NoCardExhaustEnabled = false;
            InfiniteStarsEnabled = false;
            KeepBlockEnabled = false;
            NoEtherealExhaustEnabled = false;
            NoCardAfflictionsEnabled = false;
            FreeMapNavigationEnabled = false;
            CurrentEndlessLoopCount = AIOTweaks.Hooks.RunTweaksSaveManager.ActiveSnapshot?.EndlessLoopCount ?? 0;

            ForcedNextEventId = null;
            ForcedGoldDropAmount = null;
            OverrideCardDrawCount = null;
        }

        if (!(ConfigManager.Current?.General?.Enabled ?? true) ||
            Math.Abs((ConfigManager.Current?.PreRunTweaks?.GameSpeedMultiplier ?? 1.0f) - 1.0f) <= 0.001f)
        {
            ResetEngineTimeScale();
        }

        if (sandboxChanged)
        {
            ConfigManager.SaveConfig();
        }

        ModLogger.Info("RuntimeStateManager: Clean session reset executed. All cheats and overrides cleared.");
        OnStateReset?.Invoke();
    }
}
