using System;
using System.Linq;
using AIOTweaks.Core;
using AIOTweaks.Core.Config;
using AIOTweaks.Core.Logging;
using AIOTweaks.Core.State;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace AIOTweaks.Cheats;

/// <summary>
/// Atomic director for combat sandbox controls, cheats, and turn manipulation.
/// </summary>
public static class CombatDirector
{
    public static void ToggleGodMode()
    {
        bool currentState = RuntimeStateManager.GodModeEnabled;
        bool newState = !currentState;
        RuntimeStateManager.GodModeEnabled = newState;
        ConfigManager.SaveConfig();

        ModLogger.Verbose("CombatDirector", $"ToggleGodMode: {currentState} -> {newState}");
        ModLogger.Info($"God Mode: {(newState ? "ENABLED" : "DISABLED")}");
    }

    public static void ToggleInfiniteEnergy()
    {
        bool currentState = RuntimeStateManager.InfiniteEnergyEnabled;
        bool newState = !currentState;
        RuntimeStateManager.InfiniteEnergyEnabled = newState;
        ConfigManager.SaveConfig();

        ModLogger.Verbose("CombatDirector", $"ToggleInfiniteEnergy: {currentState} -> {newState}");
        ModLogger.Info($"Infinite Energy: {(newState ? "ENABLED" : "DISABLED")}");
    }

    public static void ToggleOneHitKill()
    {
        bool currentState = RuntimeStateManager.OneHitKillEnabled;
        bool newState = !currentState;
        RuntimeStateManager.OneHitKillEnabled = newState;
        ConfigManager.SaveConfig();

        ModLogger.Verbose("CombatDirector", $"ToggleOneHitKill: {currentState} -> {newState}");
        ModLogger.Info($"One Hit Kill: {(newState ? "ENABLED" : "DISABLED")}");
    }

    private static void ToggleSandboxFlag(string label, Func<bool> getter, Action<bool> setter)
    {
        bool currentState = getter();
        bool newState = !currentState;
        setter(newState);
        ConfigManager.SaveConfig();

        ModLogger.Verbose("CombatDirector", $"{label}: {currentState} -> {newState}");
        ModLogger.Info($"{label}: {(newState ? "ENABLED" : "DISABLED")}");
    }

    public static void ToggleInfinitePotions() =>
        ToggleSandboxFlag("Infinite Potions", () => RuntimeStateManager.InfinitePotionsEnabled, v => RuntimeStateManager.InfinitePotionsEnabled = v);

    public static void ToggleNoCardExhaust() =>
        ToggleSandboxFlag("No Card Exhaust", () => RuntimeStateManager.NoCardExhaustEnabled, v => RuntimeStateManager.NoCardExhaustEnabled = v);

    public static void ToggleInfiniteStars() =>
        ToggleSandboxFlag("Infinite Stars", () => RuntimeStateManager.InfiniteStarsEnabled, v => RuntimeStateManager.InfiniteStarsEnabled = v);

    public static void ToggleKeepBlock() =>
        ToggleSandboxFlag("Keep Block Between Turns", () => RuntimeStateManager.KeepBlockEnabled, v => RuntimeStateManager.KeepBlockEnabled = v);

    public static void ToggleNoEtherealExhaust() =>
        ToggleSandboxFlag("No Ethereal Exhaust", () => RuntimeStateManager.NoEtherealExhaustEnabled, v => RuntimeStateManager.NoEtherealExhaustEnabled = v);

    public static void ToggleNoCardAfflictions() =>
        ToggleSandboxFlag("No Card Afflictions", () => RuntimeStateManager.NoCardAfflictionsEnabled, v => RuntimeStateManager.NoCardAfflictionsEnabled = v);

    public static void KillAllEnemies()
    {
        ModLogger.Verbose("CombatDirector", "KillAllEnemies: Invoked. Attempting to eliminate all active combat enemies with animations and instant win resolution...");
        try
        {
            var enemies = GameHelper.GetActiveCombatEnemies()?.Where(e => e != null && !e.IsDead && e.CurrentHp > 0).ToList();
            if (enemies != null && enemies.Count > 0)
            {
                MegaCrit.Sts2.Core.Helpers.TaskHelper.RunSafely(KillEnemiesAsync(enemies));
                ModLogger.Info($"Executed lethal kill on {enemies.Count} active enemies with death animation and win condition check.");
                return;
            }

            GameHelper.ExecuteConsoleCommand("kill all");
            ModLogger.Info("Executed 'kill all' command via DevConsole (fallback).");
        }
        catch (Exception ex)
        {
            ModLogger.Error("Failed to execute direct Kill All Enemies, attempting dev console fallback.", ex);
            GameHelper.ExecuteConsoleCommand("kill all");
        }
    }

    private static async System.Threading.Tasks.Task KillEnemiesAsync(System.Collections.Generic.List<MegaCrit.Sts2.Core.Entities.Creatures.Creature> enemies)
    {
        foreach (var enemy in enemies)
        {
            if (enemy != null && !enemy.IsDead)
            {
                await MegaCrit.Sts2.Core.Commands.CreatureCmd.Kill(enemy);
            }
        }
        if (MegaCrit.Sts2.Core.Combat.CombatManager.Instance != null)
        {
            await MegaCrit.Sts2.Core.Combat.CombatManager.Instance.CheckWinCondition();
        }
    }

    public static void KillEnemy(MegaCrit.Sts2.Core.Entities.Creatures.Creature enemy)
    {
        if (enemy == null || enemy.IsDead) return;
        ModLogger.Verbose("CombatDirector", $"KillEnemy: Invoked for {enemy.Monster?.Id.Entry ?? enemy.GetType().Name}...");
        try
        {
            MegaCrit.Sts2.Core.Helpers.TaskHelper.RunSafely(KillSingleEnemyAsync(enemy));
            ModLogger.Info($"Executed lethal kill on enemy {enemy.Monster?.Id.Entry ?? enemy.GetType().Name} with death animation and win condition check.");
        }
        catch (Exception ex)
        {
            ModLogger.Error("Failed to execute direct Kill Enemy.", ex);
        }
    }

    private static async System.Threading.Tasks.Task KillSingleEnemyAsync(MegaCrit.Sts2.Core.Entities.Creatures.Creature enemy)
    {
        if (enemy != null && !enemy.IsDead)
        {
            await MegaCrit.Sts2.Core.Commands.CreatureCmd.Kill(enemy);
        }
        if (MegaCrit.Sts2.Core.Combat.CombatManager.Instance != null)
        {
            await MegaCrit.Sts2.Core.Combat.CombatManager.Instance.CheckWinCondition();
        }
    }

    public static void AddEnergy(int amount)
    {
        if (amount == 0) return;
        ModLogger.Verbose("CombatDirector", $"AddEnergy: amount={amount}.");
        try
        {
            var player = GameHelper.GetActivePlayer();
            if (player?.PlayerCombatState != null)
            {
                if (amount > 0)
                {
                    TaskHelper.RunSafely(PlayerCmd.GainEnergy(amount, player));
                }
                else
                {
                    TaskHelper.RunSafely(PlayerCmd.LoseEnergy(-amount, player));
                }
                ModLogger.Info($"Adjusted player Energy by {amount}.");
                return;
            }

            GameHelper.ExecuteConsoleCommand($"energy {amount}");
            ModLogger.Info($"Added {amount} Energy via DevConsole.");
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to adjust energy by {amount}.", ex);
        }
    }

    public static void DrawCards(int count)
    {
        ModLogger.Verbose("CombatDirector", $"DrawCards: count={count}. InCombat={GameHelper.IsInCombat()}. Dispatching 'draw {count}' to DevConsole...");
        try
        {
            GameHelper.ExecuteConsoleCommand($"draw {count}");
            ModLogger.Info($"Requested draw of {count} cards via DevConsole.");
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to draw {count} cards.", ex);
        }
    }

    public static void EndTurn()
    {
        ModLogger.Verbose("CombatDirector", "EndTurn: Invoked. Dispatching 'endturn' to DevConsole...");
        try
        {
            GameHelper.ExecuteConsoleCommand("endturn");
            ModLogger.Info("Executed End Turn command via DevConsole.");
        }
        catch (Exception ex)
        {
            ModLogger.Error("Failed to end turn.", ex);
        }
    }

    public static void RefreshCombatIntents()
    {
        GameHelper.RefreshCombatIntents();
    }

    public static bool AddStars(int amount)
    {
        if (amount == 0) return false;
        try
        {
            var player = GameHelper.GetActivePlayer();
            if (player?.PlayerCombatState != null)
            {
                if (amount > 0)
                {
                    TaskHelper.RunSafely(PlayerCmd.GainStars(amount, player));
                }
                else
                {
                    TaskHelper.RunSafely(PlayerCmd.LoseStars(-amount, player));
                }
                ModLogger.Info($"Adjusted player Stars by {amount}.");
                return true;
            }

            GameHelper.ExecuteConsoleCommand($"stars {amount}");
            ModLogger.Info($"Dispatched 'stars {amount}' via DevConsole fallback.");
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to adjust stars by {amount}", ex);
            return false;
        }
    }

    public static bool AddBlock(Creature target, int amount)
    {
        if (target == null || target.IsDead || amount <= 0) return false;
        try
        {
            TaskHelper.RunSafely(CreatureCmd.GainBlock(target, amount, ValueProp.Unpowered, null, false));
            GameHelper.RefreshHealthUi(target);
            ModLogger.Info($"Added {amount} Block to {(target.IsPlayer ? "Player" : target.Monster?.Id.Entry ?? target.GetType().Name)}.");
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to add {amount} block", ex);
            return false;
        }
    }

    public static bool SetEnemyHp(Creature enemy, int hp)
    {
        if (enemy == null || enemy.IsDead) return false;
        try
        {
            if (hp <= 0)
            {
                KillEnemy(enemy);
                return true;
            }

            int newMax = Math.Max(enemy.MaxHp, hp);
            GameHelper.SetCreatureHealthExact(enemy, hp, newMax);
            GameHelper.RefreshCombatIntents();
            ModLogger.Info($"Set enemy '{enemy.Monster?.Id.Entry ?? enemy.GetType().Name}' HP to {hp}/{newMax}.");
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to set enemy HP to {hp}", ex);
            return false;
        }
    }

    public static bool DamageEnemy(Creature enemy, int amount)
    {
        if (enemy == null || enemy.IsDead || amount <= 0) return false;
        try
        {
            TaskHelper.RunSafely(DamageEnemyAsync(enemy, amount));
            ModLogger.Info($"Dealt {amount} damage to enemy '{enemy.Monster?.Id.Entry ?? enemy.GetType().Name}'.");
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to damage enemy by {amount}", ex);
            return false;
        }
    }

    private static async System.Threading.Tasks.Task DamageEnemyAsync(Creature enemy, int amount)
    {
        try
        {
            var dealer = GameHelper.GetActivePlayer()?.Creature;
            await CreatureCmd.Damage(new BlockingPlayerChoiceContext(), enemy, amount, ValueProp.Unpowered, dealer, null, null);
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"CreatureCmd.Damage fallback in DamageEnemyAsync: {ex.Message}");
            GameHelper.LoseHpInternal(enemy, amount);
        }

        GameHelper.RefreshHealthUi(enemy);
        if (CombatManager.Instance != null && CombatManager.Instance.IsInProgress && !CombatManager.Instance.IsOverOrEnding)
        {
            await CombatManager.Instance.CheckWinCondition();
        }
    }

    public static bool HealEnemy(Creature enemy, int amount)
    {
        if (enemy == null || enemy.IsDead || amount <= 0) return false;
        try
        {
            GameHelper.ModifyCreatureHealth(enemy, amount);
            ModLogger.Info($"Healed enemy '{enemy.Monster?.Id.Entry ?? enemy.GetType().Name}' for {amount} HP.");
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to heal enemy by {amount}", ex);
            return false;
        }
    }

    public static bool AddOrbSlots(int amount)
    {
        if (amount == 0) return false;
        try
        {
            var player = GameHelper.GetActivePlayer();
            if (player?.PlayerCombatState?.OrbQueue == null)
            {
                ModLogger.Warn("AddOrbSlots: Player not in combat or OrbQueue unavailable.");
                return false;
            }

            if (amount > 0)
            {
                TaskHelper.RunSafely(OrbCmd.AddSlots(player, amount));
            }
            else
            {
                OrbCmd.RemoveSlots(player, -amount);
            }

            ModLogger.Info($"Adjusted player Orb slots by {amount}.");
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to adjust orb slots by {amount}", ex);
            return false;
        }
    }

    public static bool ChannelOrb(string orbId, int count = 1)
    {
        if (string.IsNullOrWhiteSpace(orbId) || count <= 0) return false;
        int clamped = Math.Clamp(count, 1, 20);
        try
        {
            var player = GameHelper.GetActivePlayer();
            if (player?.PlayerCombatState?.OrbQueue == null)
            {
                ModLogger.Warn("ChannelOrb: Player not in combat or OrbQueue unavailable.");
                return false;
            }

            var canonical = GameHelper.FindCanonicalOrbModel(orbId);
            if (canonical == null)
            {
                ModLogger.Warn($"ChannelOrb: Orb '{orbId}' not found.");
                return false;
            }

            TaskHelper.RunSafely(ChannelOrbAsync(canonical, player, clamped));
            ModLogger.Info($"Channeled orb '{canonical.GetType().Name}' x{clamped}.");
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to channel orb '{orbId}'", ex);
            return false;
        }
    }

    private static async System.Threading.Tasks.Task ChannelOrbAsync(OrbModel canonical, Player player, int count)
    {
        var choiceContext = new BlockingPlayerChoiceContext();
        for (int i = 0; i < count; i++)
        {
            if (CombatManager.Instance == null || !CombatManager.Instance.IsInProgress || CombatManager.Instance.IsOverOrEnding)
            {
                break;
            }
            if (player.PlayerCombatState?.OrbQueue == null)
            {
                break;
            }
            var mutable = canonical.ToMutable();
            if (mutable == null)
            {
                break;
            }
            await OrbCmd.Channel(choiceContext, mutable, player);
        }
    }

    public static bool EvokeNextOrb(int count = 1, bool keepOrb = false)
    {
        int clamped = Math.Clamp(count, 1, 99);
        try
        {
            var player = GameHelper.GetActivePlayer();
            if (player?.PlayerCombatState?.OrbQueue == null || player.PlayerCombatState.OrbQueue.Orbs.Count == 0)
            {
                ModLogger.Warn("EvokeNextOrb: No channeled orbs to evoke.");
                return false;
            }

            TaskHelper.RunSafely(EvokeNextOrbAsync(player, clamped, keepOrb));
            ModLogger.Info($"Evoked next orb x{clamped}{(keepOrb ? " (kept orb)" : "")}.");
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error("Failed to evoke next orb", ex);
            return false;
        }
    }

    private static async System.Threading.Tasks.Task EvokeNextOrbAsync(Player player, int count, bool keepOrb)
    {
        var choiceContext = new BlockingPlayerChoiceContext();
        for (int i = 0; i < count; i++)
        {
            if (CombatManager.Instance == null || !CombatManager.Instance.IsInProgress || CombatManager.Instance.IsOverOrEnding)
            {
                break;
            }
            var orbQueue = player.PlayerCombatState?.OrbQueue;
            if (orbQueue == null || orbQueue.Orbs.Count == 0)
            {
                break;
            }
            bool dequeue = !keepOrb && i == count - 1;
            await OrbCmd.EvokeNext(choiceContext, player, dequeue);
        }
    }

    public static bool EvokeAllOrbs(int evokeCountPerOrb = 1)
    {
        int clamped = Math.Clamp(evokeCountPerOrb, 1, 99);
        try
        {
            var player = GameHelper.GetActivePlayer();
            var orbQueue = player?.PlayerCombatState?.OrbQueue;
            if (orbQueue == null || orbQueue.Orbs.Count == 0)
            {
                ModLogger.Warn("EvokeAllOrbs: No channeled orbs to evoke.");
                return false;
            }

            int orbCount = orbQueue.Orbs.Count;
            TaskHelper.RunSafely(EvokeAllOrbsAsync(player!, orbCount, clamped));
            ModLogger.Info($"Evoked all {orbCount} orb(s) x{clamped} each.");
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error("Failed to evoke all orbs", ex);
            return false;
        }
    }

    private static async System.Threading.Tasks.Task EvokeAllOrbsAsync(Player player, int orbCount, int evokeCountPerOrb)
    {
        var choiceContext = new BlockingPlayerChoiceContext();
        for (int o = 0; o < orbCount; o++)
        {
            for (int i = 0; i < evokeCountPerOrb; i++)
            {
                if (CombatManager.Instance == null || !CombatManager.Instance.IsInProgress || CombatManager.Instance.IsOverOrEnding)
                {
                    return;
                }
                var orbQueue = player.PlayerCombatState?.OrbQueue;
                if (orbQueue == null || orbQueue.Orbs.Count == 0)
                {
                    return;
                }
                bool dequeue = i == evokeCountPerOrb - 1;
                await OrbCmd.EvokeNext(choiceContext, player, dequeue);
            }
        }
    }

    public static bool SummonOsty(int amount)
    {
        if (amount <= 0) return false;
        try
        {
            var player = GameHelper.GetActivePlayer();
            if (player?.PlayerCombatState == null)
            {
                ModLogger.Warn("SummonOsty: Player not in combat.");
                return false;
            }

            TaskHelper.RunSafely(OstyCmd.Summon(new BlockingPlayerChoiceContext(), player, amount, null!));
            ModLogger.Info($"Summoned Osty with {amount} HP.");
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to summon Osty ({amount})", ex);
            return false;
        }
    }
}
