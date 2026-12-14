using System;
using AIOTweaks.Core;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;

namespace AIOTweaks.Hooks;

/// <summary>
/// Allows AiOTweaks card upgrade actions (plus/minus/save-reload) to bypass CardModel's default
/// MaxUpgradeLevel=1 limit using DingyDagger's 999,999,999 ceiling, while keeping vanilla upgrades
/// and un-upgradable cards (MaxUpgradeLevel &lt;= 0) intact.
/// </summary>
public static class CardUpgradeHooks
{
    public const int UnlimitedMaxUpgradeLevel = ModMath.UnlimitedMaxUpgradeLevel;

    [ThreadStatic]
    private static int _bypassDepth;

    public static bool IsUnlimitedUpgradeActive => _bypassDepth > 0;

    public readonly struct Scope : IDisposable
    {
        public void Dispose()
        {
            if (_bypassDepth > 0)
            {
                _bypassDepth--;
            }
        }
    }

    public static Scope EnterUnlimitedUpgradeScope()
    {
        _bypassDepth++;
        return new Scope();
    }

    internal static void BeginBypass() => _bypassDepth++;

    internal static void EndBypass()
    {
        if (_bypassDepth > 0)
        {
            _bypassDepth--;
        }
    }
}

[HarmonyPatch(typeof(CardModel), nameof(CardModel.MaxUpgradeLevel), MethodType.Getter)]
public static class CardModelMaxUpgradeLevelPatch
{
    [HarmonyPostfix]
    public static void Postfix(CardModel __instance, ref int __result)
    {
        int currentLevel = __instance?.CurrentUpgradeLevel ?? 0;
        bool unlimitedTweak = RunTweaksSaveManager.GetEffectivePreRunTweaks()?.UnlimitedCardUpgrades == true;
        __result = ModMath.ComputeEffectiveMaxUpgradeLevel(__result, currentLevel, CardUpgradeHooks.IsUnlimitedUpgradeActive, unlimitedTweak);
    }
}

[HarmonyPatch(typeof(CardModel), nameof(CardModel.DowngradeInternal))]
public static class CardModelDowngradeUnlimitedPatch
{
    [HarmonyPrefix]
    public static void Prefix() => CardUpgradeHooks.BeginBypass();

    [HarmonyFinalizer]
    public static void Finalizer() => CardUpgradeHooks.EndBypass();
}

[HarmonyPatch(typeof(CardModel), nameof(CardModel.FromSerializable))]
public static class CardModelFromSerializableUnlimitedPatch
{
    [HarmonyPrefix]
    public static void Prefix() => CardUpgradeHooks.BeginBypass();

    [HarmonyFinalizer]
    public static void Finalizer() => CardUpgradeHooks.EndBypass();
}
