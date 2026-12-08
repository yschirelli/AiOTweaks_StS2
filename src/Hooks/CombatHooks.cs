using System;
using System.Linq;
using System.Reflection;
using AIOTweaks.Core;
using AIOTweaks.Core.Config;
using AIOTweaks.Core.Logging;
using AIOTweaks.Core.State;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.ValueProps;

namespace AIOTweaks.Hooks;

/// <summary>
/// Intercepts combat lifecycle methods (damage calculation, energy consumption, draw phases, enemy health/damage/defend scaling).
/// </summary>
public static class CombatHooks
{
    [HarmonyPatch(typeof(NCreatureStateDisplay), "SubscribeToCreatureEvents")]
    public static class CreatureStateDisplaySubscribeEventsPatch
    {
        private static readonly FieldInfo? CreatureField = typeof(NCreatureStateDisplay).GetField("_creature", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly MethodInfo? RefreshValuesMethod = typeof(NCreatureStateDisplay).GetMethod("RefreshValues", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<NCreatureStateDisplay, Action> UnsubscribeTable = new();

        [HarmonyPostfix]
        public static void Postfix(NCreatureStateDisplay __instance)
        {
            try
            {
                if (UnsubscribeTable.TryGetValue(__instance, out var existingUnsubscribe))
                {
                    existingUnsubscribe();
                    UnsubscribeTable.Remove(__instance);
                }

                if (CreatureField?.GetValue(__instance) is Creature creature)
                {
                    ModLogger.Verbose("CombatHooks", $"Subscribing state display update handlers for creature '{creature.GetType().Name}'.");
                    Action<int, int> onHpChanged = (oldHp, newHp) =>
                    {
                        try
                        {
                            if (GodotObject.IsInstanceValid(__instance) && __instance.IsInsideTree())
                            {
                                Callable.From(() =>
                                {
                                    if (GodotObject.IsInstanceValid(__instance) && __instance.IsInsideTree())
                                    {
                                        RefreshValuesMethod?.Invoke(__instance, null);
                                    }
                                }).CallDeferred();
                            }
                        }
                        catch { }
                    };

                    creature.CurrentHpChanged += onHpChanged;
                    creature.MaxHpChanged += onHpChanged;

                    Action? cleanup = null;
                    cleanup = () =>
                    {
                        creature.CurrentHpChanged -= onHpChanged;
                        creature.MaxHpChanged -= onHpChanged;
                        if (GodotObject.IsInstanceValid(__instance))
                        {
                            __instance.TreeExiting -= cleanup;
                        }
                        UnsubscribeTable.Remove(__instance);
                    };

                    UnsubscribeTable.Add(__instance, cleanup);
                    __instance.TreeExiting += cleanup;
                }
            }
            catch (Exception ex)
            {
                ModLogger.Debug($"CreatureStateDisplaySubscribeEventsPatch notice: {ex.Message}");
            }
        }
    }

    public static readonly System.Runtime.CompilerServices.ConditionalWeakTable<MegaCrit.Sts2.Core.Entities.Creatures.Creature, System.Runtime.CompilerServices.StrongBox<int>> MonsterBaseHpTable = new();

    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Entities.Creatures.Creature), nameof(MegaCrit.Sts2.Core.Entities.Creatures.Creature.SetUniqueMonsterHpValue))]
    public static class CreatureSetUniqueMonsterHpValuePatch
    {
        [HarmonyPostfix]
        public static void Postfix(MegaCrit.Sts2.Core.Entities.Creatures.Creature __instance)
        {
            try
            {
                if (!__instance.IsPlayer && __instance.MaxHp > 0)
                {
                    if (!MonsterBaseHpTable.TryGetValue(__instance, out var box))
                    {
                        box = new System.Runtime.CompilerServices.StrongBox<int>(__instance.MaxHp);
                        MonsterBaseHpTable.Add(__instance, box);
                    }

                    float hpMult = RuntimeStateManager.GetEffectiveEnemyHealthMultiplier();
                    if (Math.Abs(hpMult - 1.0f) > 0.001f)
                    {
                        int baseHp = box.Value;
                        int scaled = Math.Max(1, (int)Math.Round(baseHp * hpMult));
                        __instance.SetMaxHpInternal(scaled);
                        __instance.SetCurrentHpInternal(scaled);
                        ModLogger.Debug($"CombatHook: Scaled monster '{__instance.GetType().Name}' initial HP: {baseHp} -> {scaled} (x{hpMult:F2})");
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error scaling monster initial HP", ex);
            }
        }
    }

    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Entities.Creatures.Creature), "LoseHpInternal")]
    public static class CreatureLoseHpInternalPatch
    {
#if DEBUG
        [HarmonyPrefix]
        public static void Prefix(MegaCrit.Sts2.Core.Entities.Creatures.Creature __instance, ref decimal amount, object[] __args)
        {
            bool isDryRun = __args is { Length: > 1 } && __args[1] is bool dry && dry;
            decimal originalAmount = amount;
            if (__instance.IsPlayer)
            {
                if (!isDryRun)
                {
                    AIOTweaks.Core.Diagnostics.TurnMetricsTracker.RecordDirectDamage(amount);
                }
                if (RuntimeStateManager.GodModeEnabled)
                {
                    amount = ProcessPlayerIncomingDamage((int)amount, log: !isDryRun);
                }
                if (!isDryRun && amount != originalAmount)
                {
                    ModLogger.Verbose("CombatHooks", $"Player LoseHpInternal intercept: {originalAmount} -> {amount}");
                }
            }
            else
            {
                if (RuntimeStateManager.OneHitKillEnabled && GameHelper.GetActiveCombatEnemies()?.Contains(__instance) == true)
                {
                    amount = ProcessMonsterIncomingDamage((int)amount, __instance.CurrentHp, log: !isDryRun);
                }
                if (!isDryRun && amount != originalAmount)
                {
                    ModLogger.Verbose("CombatHooks", $"Monster LoseHpInternal intercept ({__instance.GetType().Name}): {originalAmount} -> {amount}");
                }
            }
        }
#else
        [HarmonyPrefix]
        public static void Prefix(MegaCrit.Sts2.Core.Entities.Creatures.Creature __instance, ref decimal amount)
        {
            if (__instance.IsPlayer)
            {
                if (RuntimeStateManager.GodModeEnabled)
                {
                    amount = ProcessPlayerIncomingDamage((int)amount, log: false);
                }
            }
            else
            {
                if (RuntimeStateManager.OneHitKillEnabled && GameHelper.GetActiveCombatEnemies()?.Contains(__instance) == true)
                {
                    amount = ProcessMonsterIncomingDamage((int)amount, __instance.CurrentHp, log: false);
                }
            }
        }
#endif
    }

    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Hooks.Hook), nameof(MegaCrit.Sts2.Core.Hooks.Hook.ModifyDamage))]
    public static class HookModifyDamagePatch
    {
        [HarmonyPostfix]
        public static void Postfix(Creature? target, Creature? dealer, ValueProp props, CardModel? cardSource, ref decimal __result)
        {
            try
            {
                if (__result <= 0) return;

                Creature? effectiveDealer = dealer ?? cardSource?.Owner?.Creature;

                // Guard against self-damage (Breakthrough, Offering, Bloodletting, Hemokinesis, Pain curse, etc.)
                // Offensive damage multipliers only apply to attacks dealt to opposing combatants, never self-harm.
                if (target != null && effectiveDealer != null)
                {
                    if (target == effectiveDealer || (target.IsPlayer && effectiveDealer.IsPlayer))
                    {
                        return;
                    }
                }

                // Guard against pure unblockable HP loss (Poison, card self-harm costs, curses, event ticks)
                if (props.HasFlag(ValueProp.Unblockable))
                {
                    return;
                }

                // Multipliers apply strictly to powered attacks (attack cards and monster attack moves).
                // MegaCrit's IsPoweredAttack() checks: props.HasFlag(ValueProp.Move) && !props.HasFlag(ValueProp.Unpowered)
                // If cardSource is present, it is an active card attack and allowed through unless flagged unpowered.
                if (props.HasFlag(ValueProp.Unpowered))
                {
                    return;
                }

                if (!props.IsPoweredAttack() && cardSource == null)
                {
                    return;
                }

                if (effectiveDealer != null && effectiveDealer.IsPlayer)
                {
#if DEBUG
                    if (cardSource != null)
                    {
                        string cardName = !string.IsNullOrWhiteSpace(cardSource.Title) ? cardSource.Title : cardSource.GetType().Name;
                        AIOTweaks.Core.Diagnostics.TurnMetricsTracker.RecordCardPlayed(cardName);
                    }
#endif
                    if (target == null || !target.IsPlayer)
                    {
                        float mult = RuntimeStateManager.GetEffectivePlayerDamageMultiplier();
                        if (Math.Abs(mult - 1.0f) > 0.001f)
                        {
                            decimal original = __result;
                            __result = Math.Max(0, (decimal)Math.Round((double)__result * mult));
                            ModLogger.Verbose("CombatHooks", $"Player attack damage modified ({target?.GetType().Name ?? "All"}): {original} -> {__result} (x{mult:F2})");
#if DEBUG
                            AIOTweaks.Core.Diagnostics.FormulaAuditor.AuditDamageCalculation(effectiveDealer, target, original, mult, __result, "PlayerAttackHookModifyDamage");
#endif
                        }
                    }
                }
                else if (effectiveDealer != null && !effectiveDealer.IsPlayer)
                {
                    if (target == null || target.IsPlayer)
                    {
                        float mult = RuntimeStateManager.GetEffectiveEnemyDamageMultiplier();
                        if (Math.Abs(mult - 1.0f) > 0.001f)
                        {
                            decimal original = __result;
                            __result = Math.Max(0, (decimal)Math.Round((double)__result * mult));
                            ModLogger.Verbose("CombatHooks", $"Enemy attack damage modified ({effectiveDealer.GetType().Name}): {original} -> {__result} (x{mult:F2})");
#if DEBUG
                            AIOTweaks.Core.Diagnostics.FormulaAuditor.AuditDamageCalculation(effectiveDealer, target, original, mult, __result, "EnemyAttackHookModifyDamage");
#endif
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Debug($"HookModifyDamagePatch error: {ex.Message}");
            }
        }
    }

    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Hooks.Hook), nameof(MegaCrit.Sts2.Core.Hooks.Hook.ModifyBlock))]
    public static class HookModifyBlockPatch
    {
        [HarmonyPostfix]
        public static void Postfix(Creature? target, MegaCrit.Sts2.Core.Models.CardModel? cardSource, ValueProp props, ref decimal __result)
        {
            try
            {
                if (__result <= 0) return;

                // Guard against unpowered block (Status powers like Plating, Relics like Anchor / Orichalcum, Potions)
                // Defend multipliers are meant for active block actions (Cards and Monster moves), not fixed status/relic values.
                if (props.HasFlag(ValueProp.Unpowered))
                {
                    return;
                }

                // Only scale powered block from cards or monster defend moves
                if (!props.IsPoweredCardOrMonsterMoveBlock() && cardSource == null)
                {
                    return;
                }

                Creature? effectiveTarget = target ?? cardSource?.Owner?.Creature;
#if DEBUG
                if (cardSource != null && (effectiveTarget?.IsPlayer == true || cardSource.Owner?.Creature?.IsPlayer == true))
                {
                    string cardName = !string.IsNullOrWhiteSpace(cardSource.Title) ? cardSource.Title : cardSource.GetType().Name;
                    AIOTweaks.Core.Diagnostics.TurnMetricsTracker.RecordCardPlayed(cardName);
                }
#endif
                if (effectiveTarget != null)
                {
                    float defMult = effectiveTarget.IsPlayer
                        ? RuntimeStateManager.GetEffectivePlayerDefendMultiplier()
                        : RuntimeStateManager.GetEffectiveEnemyDefendMultiplier();

                    if (Math.Abs(defMult - 1.0f) > 0.001f)
                    {
                        decimal original = __result;
                        __result = Math.Max(0, (decimal)Math.Round((double)__result * defMult));
                        string creatureType = effectiveTarget.IsPlayer ? "Player" : "Enemy";
                        ModLogger.Verbose("CombatHooks", $"{creatureType} HookModifyBlock ({effectiveTarget.GetType().Name}): {original} -> {__result} (x{defMult:F2})");
#if DEBUG
                        AIOTweaks.Core.Diagnostics.FormulaAuditor.AuditBlockCalculation(effectiveTarget, original, defMult, __result, "HookModifyBlockPatch");
#endif
                    }

#if DEBUG
                    if (effectiveTarget.IsPlayer)
                    {
                        AIOTweaks.Core.Diagnostics.TurnMetricsTracker.RecordBlockGained(__result);
                    }
#endif
                }
                else if (cardSource != null)
                {
                    float defMult = RuntimeStateManager.GetEffectivePlayerDefendMultiplier();
                    if (Math.Abs(defMult - 1.0f) > 0.001f)
                    {
                        decimal original = __result;
                        __result = Math.Max(0, (decimal)Math.Round((double)__result * defMult));
                        ModLogger.Verbose("CombatHooks", $"Player Card HookModifyBlock ({cardSource.GetType().Name}): {original} -> {__result} (x{defMult:F2})");
#if DEBUG
                        AIOTweaks.Core.Diagnostics.FormulaAuditor.AuditBlockCalculation(null, original, defMult, __result, "PlayerCardHookModifyBlockPatch");
#endif
                    }

#if DEBUG
                    AIOTweaks.Core.Diagnostics.TurnMetricsTracker.RecordBlockGained(__result);
#endif
                }
            }
            catch (Exception ex)
            {
                ModLogger.Debug($"HookModifyBlockPatch error: {ex.Message}");
            }
        }
    }

    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Entities.Creatures.Creature), "DamageBlockInternal")]
    public static class CreatureDamageBlockInternalPatch
    {
        [HarmonyPrefix]
        public static void Prefix(MegaCrit.Sts2.Core.Entities.Creatures.Creature __instance, ref decimal amount)
        {
#if DEBUG
            if (__instance.IsPlayer)
            {
                AIOTweaks.Core.Diagnostics.TurnMetricsTracker.RecordBlockDamage(amount);
            }
#endif
            if (__instance.IsPlayer && RuntimeStateManager.GodModeEnabled)
            {
                ModLogger.Verbose("CombatHooks", $"GodMode prevented {amount} block damage on player.");
                amount = 0; // Don't lose block in god mode
            }
        }
    }

    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Commands.CardPileCmd), nameof(MegaCrit.Sts2.Core.Commands.CardPileCmd.Draw), new Type[] {
        typeof(MegaCrit.Sts2.Core.GameActions.Multiplayer.PlayerChoiceContext),
        typeof(decimal),
        typeof(MegaCrit.Sts2.Core.Entities.Players.Player),
        typeof(bool)
    })]
    public static class CardPileCmdDrawPatch
    {
        [HarmonyPrefix]
        public static void Prefix(ref decimal count, bool fromHandDraw)
        {
            try
            {
                if (fromHandDraw)
                {
                    int bonus = ConfigManager.Current.CombatSandbox.BonusDrawPerTurn;
                    if (RuntimeStateManager.OverrideCardDrawCount.HasValue)
                    {
                        count = RuntimeStateManager.OverrideCardDrawCount.Value;
                        ModLogger.Verbose("CombatHooks", $"CardPileCmd.Draw turn start draw overridden: -> {count}");
                    }
                    else if (bonus > 0)
                    {
                        decimal original = count;
                        count += bonus;
                        ModLogger.Verbose("CombatHooks", $"CardPileCmd.Draw turn start draw boosted: {original} + {bonus} -> {count}");
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Debug($"CardPileCmdDrawPatch notice: {ex.Message}");
            }
        }
    }

#if DEBUG
    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Entities.Players.PlayerCombatState), "ResetEnergy")]
    public static class PlayerCombatStateResetEnergyPatch
    {
        [HarmonyPrefix]
        public static void Prefix()
        {
            try
            {
                AIOTweaks.Core.Diagnostics.TurnMetricsTracker.OnTurnStart();
                AIOTweaks.Core.Diagnostics.GameplayInvariantMonitor.CheckInvariants("TurnStart");
            }
            catch (Exception ex)
            {
                ModLogger.Debug($"PlayerCombatStateResetEnergyPatch notice: {ex.Message}");
            }
        }
    }
#endif

    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Entities.Cards.CardEnergyCost), "GetAmountToSpend")]
    public static class CardEnergyCostGetAmountToSpendPatch
    {
        [HarmonyPostfix]
        public static void Postfix(ref int __result)
        {
#if DEBUG
            if (__result > 0 && !ShouldBypassEnergyCost())
            {
                AIOTweaks.Core.Diagnostics.TurnMetricsTracker.RecordEnergySpent(__result);
            }
#endif
            if (ShouldBypassEnergyCost())
            {
                if (__result > 0)
                {
                    ModLogger.Verbose("CombatHooks", $"Infinite Energy bypassed energy spend: {__result} -> 0");
                }
                __result = 0;
            }
        }
    }

    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Commands.CardCmd), "Exhaust")]
    public static class CardCmdExhaustPatch
    {
        [HarmonyPrefix]
        public static bool Prefix(MegaCrit.Sts2.Core.GameActions.Multiplayer.PlayerChoiceContext choiceContext, MegaCrit.Sts2.Core.Models.CardModel card, bool causedByEthereal, bool skipVisuals, ref System.Threading.Tasks.Task<MegaCrit.Sts2.Core.Entities.Cards.CardPileAddResult?> __result)
        {
            if (RuntimeStateManager.NoCardExhaustEnabled && (!causedByEthereal || RuntimeStateManager.NoEtherealExhaustEnabled))
            {
                ModLogger.Debug($"NoCardExhaust active: retaining card '{card?.GetType().Name}' to Discard pile instead of exhausting.");
                __result = RedirectToDiscardAsync(card, skipVisuals);
                return false;
            }
            return true;
        }

        private static async System.Threading.Tasks.Task<MegaCrit.Sts2.Core.Entities.Cards.CardPileAddResult?> RedirectToDiscardAsync(MegaCrit.Sts2.Core.Models.CardModel? card, bool skipVisuals)
        {
            if (card == null) return null;
            try
            {
                var results = await MegaCrit.Sts2.Core.Commands.CardPileCmd.Add(new[] { card }, MegaCrit.Sts2.Core.Entities.Cards.PileType.Discard, MegaCrit.Sts2.Core.Entities.Cards.CardPilePosition.Bottom, null, skipVisuals);
                return results.Count > 0 ? results[0] : null;
            }
            catch (Exception ex)
            {
                ModLogger.Error($"Failed redirecting exhausted card to discard: {ex.Message}", ex);
                return null;
            }
        }
    }

    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Models.PotionModel), "RemoveBeforeUse")]
    public static class PotionModelRemoveBeforeUsePatch
    {
        [HarmonyPrefix]
        public static bool Prefix(MegaCrit.Sts2.Core.Models.PotionModel __instance)
        {
            if (RuntimeStateManager.InfinitePotionsEnabled)
            {
                try
                {
                    __instance.AfterUsageCanceled();
                    var owner = __instance.Owner;
                    if (owner != null && MegaCrit.Sts2.Core.Context.LocalContext.IsMe(owner))
                    {
                        var container = MegaCrit.Sts2.Core.Nodes.NRun.Instance?.GlobalUi?.TopBar?.PotionContainer;
                        container?.OnPotionUseOrDiscardCanceled(__instance);
                    }
                    ModLogger.Debug($"InfinitePotions active: retained potion '{__instance.GetType().Name}' on use.");
                    return false;
                }
                catch (Exception ex)
                {
                    ModLogger.Error("Error in PotionModelRemoveBeforeUsePatch Prefix", ex);
                }
            }
            return true;
        }
    }

    /// <summary>
    /// Processes incoming damage to the player. If GodMode is active, prevents damage.
    /// </summary>
    public static int ProcessPlayerIncomingDamage(int incomingDamage, bool log = true)
    {
        if (RuntimeStateManager.GodModeEnabled)
        {
            if (log)
            {
                ModLogger.Debug($"CombatHook: GodMode absorbed {incomingDamage} incoming damage.");
            }
            return 0;
        }

        return incomingDamage;
    }

    /// <summary>
    /// Processes damage dealt to enemies. If OneHitKill is active, guarantees lethal damage even at high Endless HP.
    /// </summary>
    public static int ProcessMonsterIncomingDamage(int incomingDamage, int targetCurrentHp = 0, bool log = true)
    {
        if (RuntimeStateManager.OneHitKillEnabled)
        {
            if (incomingDamage > 0)
            {
                int lethal = ModMath.ComputeOneHitKillDamage(incomingDamage, targetCurrentHp);
                if (log)
                {
                    ModLogger.Debug($"CombatHook: OneHitKill modified damage {incomingDamage} -> {lethal}");
                }
                return lethal;
            }
        }

        return incomingDamage;
    }

    /// <summary>
    /// Checks if card energy expenditure should be bypassed.
    /// </summary>
    public static bool ShouldBypassEnergyCost()
    {
        return RuntimeStateManager.InfiniteEnergyEnabled;
    }

    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Hooks.Hook), nameof(MegaCrit.Sts2.Core.Hooks.Hook.ModifyStarCost))]
    public static class HookModifyStarCostPatch
    {
        [HarmonyPostfix]
        public static void Postfix(CardModel? card, ref decimal __result)
        {
            try
            {
                if (RuntimeStateManager.InfiniteStarsEnabled && __result > 0m && (card?.Owner?.Creature?.IsPlayer ?? true))
                {
                    __result = 0m;
                }
            }
            catch (Exception ex)
            {
                ModLogger.Debug($"HookModifyStarCostPatch notice: {ex.Message}");
            }
        }
    }

    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Hooks.Hook), nameof(MegaCrit.Sts2.Core.Hooks.Hook.ShouldClearBlock))]
    public static class HookShouldClearBlockPatch
    {
        [HarmonyPostfix]
        public static void Postfix(Creature? creature, ref AbstractModel? preventer, ref bool __result)
        {
            try
            {
                if (RuntimeStateManager.KeepBlockEnabled && creature != null && creature.IsPlayer)
                {
                    preventer = null;
                    __result = false;
                }
            }
            catch (Exception ex)
            {
                ModLogger.Debug($"HookShouldClearBlockPatch notice: {ex.Message}");
            }
        }
    }

    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Hooks.Hook), nameof(MegaCrit.Sts2.Core.Hooks.Hook.ShouldEtherealTrigger))]
    public static class HookShouldEtherealTriggerPatch
    {
        [HarmonyPostfix]
        public static void Postfix(CardModel? card, ref bool __result)
        {
            try
            {
                if (RuntimeStateManager.NoEtherealExhaustEnabled && (card?.Owner?.Creature?.IsPlayer ?? true))
                {
                    __result = false;
                }
            }
            catch (Exception ex)
            {
                ModLogger.Debug($"HookShouldEtherealTriggerPatch notice: {ex.Message}");
            }
        }
    }

    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Hooks.Hook), nameof(MegaCrit.Sts2.Core.Hooks.Hook.ShouldAfflict))]
    public static class HookShouldAfflictPatch
    {
        [HarmonyPostfix]
        public static void Postfix(CardModel? card, ref bool __result)
        {
            try
            {
                if (RuntimeStateManager.NoCardAfflictionsEnabled && (card?.Owner?.Creature?.IsPlayer ?? true))
                {
                    __result = false;
                }
            }
            catch (Exception ex)
            {
                ModLogger.Debug($"HookShouldAfflictPatch notice: {ex.Message}");
            }
        }
    }

    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Hooks.Hook), nameof(MegaCrit.Sts2.Core.Hooks.Hook.ModifyOrbValue))]
    public static class HookModifyOrbValuePatch
    {
        [HarmonyPostfix]
        public static void Postfix(OrbModel? orb, ref decimal __result)
        {
            try
            {
                if (orb?.Owner?.Creature?.IsPlayer ?? true)
                {
                    float mult = RunTweaksSaveManager.GetEffectivePreRunTweaks().OrbValueMultiplier;
                    __result = ModMath.ScaleDecimal(__result, mult);
                }
            }
            catch (Exception ex)
            {
                ModLogger.Debug($"HookModifyOrbValuePatch notice: {ex.Message}");
            }
        }
    }

    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Hooks.Hook), nameof(MegaCrit.Sts2.Core.Hooks.Hook.ModifyOrbPassiveTriggerCount))]
    public static class HookModifyOrbPassiveTriggerCountPatch
    {
        [HarmonyPostfix]
        public static void Postfix(OrbModel? orb, ref int __result)
        {
            try
            {
                if (orb?.Owner?.Creature?.IsPlayer ?? true)
                {
                    int bonus = RunTweaksSaveManager.GetEffectivePreRunTweaks().BonusOrbPassiveTriggers;
                    if (bonus > 0 && __result > 0)
                    {
                        __result += bonus;
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Debug($"HookModifyOrbPassiveTriggerCountPatch notice: {ex.Message}");
            }
        }
    }

    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Hooks.Hook), nameof(MegaCrit.Sts2.Core.Hooks.Hook.ModifySummonAmount))]
    public static class HookModifySummonAmountPatch
    {
        [HarmonyPostfix]
        public static void Postfix(Player? summoner, ref decimal __result)
        {
            try
            {
                if (summoner?.Creature?.IsPlayer ?? true)
                {
                    float mult = RunTweaksSaveManager.GetEffectivePreRunTweaks().SummonAmountMultiplier;
                    __result = ModMath.ScaleDecimal(__result, mult);
                }
            }
            catch (Exception ex)
            {
                ModLogger.Debug($"HookModifySummonAmountPatch notice: {ex.Message}");
            }
        }
    }

    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Hooks.Hook), nameof(MegaCrit.Sts2.Core.Hooks.Hook.ModifyCardPlayCount))]
    public static class HookModifyCardPlayCountPatch
    {
        [HarmonyPostfix]
        public static void Postfix(CardModel? card, ref int __result)
        {
            try
            {
                if (card?.Owner?.Creature?.IsPlayer == true)
                {
                    int bonus = RunTweaksSaveManager.GetEffectivePreRunTweaks().BonusCardPlayCount;
                    if (bonus > 0 && __result > 0)
                    {
                        __result += bonus;
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Debug($"HookModifyCardPlayCountPatch notice: {ex.Message}");
            }
        }
    }

    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Hooks.Hook), nameof(MegaCrit.Sts2.Core.Hooks.Hook.ModifyXValue))]
    public static class HookModifyXValuePatch
    {
        [HarmonyPostfix]
        public static void Postfix(CardModel? card, ref int __result)
        {
            try
            {
                if (card?.Owner?.Creature?.IsPlayer == true)
                {
                    int bonus = RunTweaksSaveManager.GetEffectivePreRunTweaks().BonusXValue;
                    if (bonus > 0)
                    {
                        __result += bonus;
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Debug($"HookModifyXValuePatch notice: {ex.Message}");
            }
        }
    }

#if DEBUG
    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Combat.CombatManager), nameof(MegaCrit.Sts2.Core.Combat.CombatManager.Reset))]
    public static class CombatManagerResetPatch
    {
        [HarmonyPostfix]
        public static void Postfix()
        {
            AIOTweaks.Core.Diagnostics.TurnMetricsTracker.OnCombatEnd();
        }
    }
#endif
}
