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

    public static bool FreeMapNavigationEnabled { get; set; } = false;

    public static int CurrentEndlessLoopCount { get; set; } = 0;

    public static string? ForcedNextEventId { get; set; } = null;
    public static int? ForcedGoldDropAmount { get; set; } = null;
    public static int? OverrideBonusEnergy { get; set; } = null;
    public static int? OverrideCardDrawCount { get; set; } = null;

    public static event Action? OnStateReset;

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
            sandboxChanged = GodModeEnabled || InfiniteEnergyEnabled || OneHitKillEnabled || InfinitePotionsEnabled || NoCardExhaustEnabled;
            GodModeEnabled = false;
            InfiniteEnergyEnabled = false;
            OneHitKillEnabled = false;
            InfinitePotionsEnabled = false;
            NoCardExhaustEnabled = false;
            FreeMapNavigationEnabled = false;
            CurrentEndlessLoopCount = AIOTweaks.Hooks.RunTweaksSaveManager.ActiveSnapshot?.EndlessLoopCount ?? 0;

            ForcedNextEventId = null;
            ForcedGoldDropAmount = null;
            OverrideBonusEnergy = null;
            OverrideCardDrawCount = null;
        }

        if (sandboxChanged)
        {
            ConfigManager.SaveConfig();
        }

        ModLogger.Info("RuntimeStateManager: Clean session reset executed. All cheats and overrides cleared.");
        OnStateReset?.Invoke();
    }
}
