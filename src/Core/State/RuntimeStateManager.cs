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
    private static bool _freeMapNavigationEnabled = false;
    private static int _currentEndlessLoopCount = 0;

    public static event Action? OnStateChanged;

    private static void NotifyStateChanged()
    {
        OnStateChanged?.Invoke();
    }

    public static bool GodModeEnabled
    {
        get => ConfigManager.Current.CombatSandbox.GodMode;
        set
        {
            if (ConfigManager.Current.CombatSandbox.GodMode == value) return;
            ConfigManager.Current.CombatSandbox.GodMode = value;
            NotifyStateChanged();
        }
    }

    public static bool InfiniteEnergyEnabled
    {
        get => ConfigManager.Current.CombatSandbox.InfiniteEnergy;
        set
        {
            if (ConfigManager.Current.CombatSandbox.InfiniteEnergy == value) return;
            ConfigManager.Current.CombatSandbox.InfiniteEnergy = value;
            NotifyStateChanged();
        }
    }

    public static bool OneHitKillEnabled
    {
        get => ConfigManager.Current.CombatSandbox.OneHitKill;
        set
        {
            if (ConfigManager.Current.CombatSandbox.OneHitKill == value) return;
            ConfigManager.Current.CombatSandbox.OneHitKill = value;
            NotifyStateChanged();
        }
    }

    public static bool InfinitePotionsEnabled
    {
        get => ConfigManager.Current.CombatSandbox.InfinitePotions;
        set
        {
            if (ConfigManager.Current.CombatSandbox.InfinitePotions == value) return;
            ConfigManager.Current.CombatSandbox.InfinitePotions = value;
            NotifyStateChanged();
        }
    }

    public static bool NoCardExhaustEnabled
    {
        get => ConfigManager.Current.CombatSandbox.NoCardExhaust;
        set
        {
            if (ConfigManager.Current.CombatSandbox.NoCardExhaust == value) return;
            ConfigManager.Current.CombatSandbox.NoCardExhaust = value;
            NotifyStateChanged();
        }
    }

    public static bool InfiniteStarsEnabled
    {
        get => ConfigManager.Current.CombatSandbox.InfiniteStars;
        set
        {
            if (ConfigManager.Current.CombatSandbox.InfiniteStars == value) return;
            ConfigManager.Current.CombatSandbox.InfiniteStars = value;
            NotifyStateChanged();
        }
    }

    public static bool KeepBlockEnabled
    {
        get => ConfigManager.Current.CombatSandbox.KeepBlockBetweenTurns;
        set
        {
            if (ConfigManager.Current.CombatSandbox.KeepBlockBetweenTurns == value) return;
            ConfigManager.Current.CombatSandbox.KeepBlockBetweenTurns = value;
            NotifyStateChanged();
        }
    }

    public static bool NoEtherealExhaustEnabled
    {
        get => ConfigManager.Current.CombatSandbox.NoEtherealExhaust;
        set
        {
            if (ConfigManager.Current.CombatSandbox.NoEtherealExhaust == value) return;
            ConfigManager.Current.CombatSandbox.NoEtherealExhaust = value;
            NotifyStateChanged();
        }
    }

    public static bool NoCardAfflictionsEnabled
    {
        get => ConfigManager.Current.CombatSandbox.NoCardAfflictions;
        set
        {
            if (ConfigManager.Current.CombatSandbox.NoCardAfflictions == value) return;
            ConfigManager.Current.CombatSandbox.NoCardAfflictions = value;
            NotifyStateChanged();
        }
    }

    public static bool FreeMapNavigationEnabled
    {
        get => _freeMapNavigationEnabled;
        set
        {
            if (_freeMapNavigationEnabled == value) return;
            _freeMapNavigationEnabled = value;
            NotifyStateChanged();
        }
    }

    public static int CurrentEndlessLoopCount
    {
        get => _currentEndlessLoopCount;
        set
        {
            if (_currentEndlessLoopCount == value) return;
            _currentEndlessLoopCount = value;
            NotifyStateChanged();
        }
    }

    public static string? ForcedNextEventId { get; set; } = null;
    public static int? ForcedGoldDropAmount { get; set; } = null;
    public static int? OverrideCardDrawCount { get; set; } = null;

    public static float SetGameSpeed(float scale)
    {
        float clamped = Math.Clamp(scale, 0.5f, 4.0f);
        bool isDefault = Math.Abs(clamped - 1.0f) <= 0.001f;
        float normalized = isDefault ? 1.0f : clamped;
        float previous = 1.0f;

        if (ConfigManager.Current?.PreRunTweaks != null)
        {
            previous = ConfigManager.Current.PreRunTweaks.GameSpeedMultiplier;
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

        if (Math.Abs(previous - normalized) > 0.001f)
        {
            NotifyStateChanged();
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
        bool anyStateChanged;
        lock (LockObject)
        {
            var sandbox = ConfigManager.Current.CombatSandbox;
            sandboxChanged = sandbox.GodMode || sandbox.InfiniteEnergy || sandbox.OneHitKill || sandbox.InfinitePotions || sandbox.NoCardExhaust
                || sandbox.InfiniteStars || sandbox.KeepBlockBetweenTurns || sandbox.NoEtherealExhaust || sandbox.NoCardAfflictions;

            int targetEndlessLoop = AIOTweaks.Hooks.RunTweaksSaveManager.ActiveSnapshot?.EndlessLoopCount ?? 0;
            anyStateChanged = sandboxChanged || _freeMapNavigationEnabled || _currentEndlessLoopCount != targetEndlessLoop;

            sandbox.GodMode = false;
            sandbox.InfiniteEnergy = false;
            sandbox.OneHitKill = false;
            sandbox.InfinitePotions = false;
            sandbox.NoCardExhaust = false;
            sandbox.InfiniteStars = false;
            sandbox.KeepBlockBetweenTurns = false;
            sandbox.NoEtherealExhaust = false;
            sandbox.NoCardAfflictions = false;
            _freeMapNavigationEnabled = false;
            _currentEndlessLoopCount = targetEndlessLoop;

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

        if (anyStateChanged)
        {
            NotifyStateChanged();
        }

        ModLogger.Debug("RuntimeStateManager: Clean session reset executed. All cheats and overrides cleared.");
    }
}
