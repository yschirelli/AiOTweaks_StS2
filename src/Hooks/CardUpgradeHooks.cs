using System;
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
    public const int UnlimitedMaxUpgradeLevel = 999999999;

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
        if (__result <= 0) return;

        if (CardUpgradeHooks.IsUnlimitedUpgradeActive ||
            RunTweaksSaveManager.GetEffectivePreRunTweaks()?.UnlimitedCardUpgrades == true)
        {
            __result = CardUpgradeHooks.UnlimitedMaxUpgradeLevel;
        }
        else if (__instance != null && __instance.CurrentUpgradeLevel > __result)
        {
            // Lets CardModel.Title display "+2", "+3", etc. while keeping IsUpgradable false at vanilla Rest Sites.
            __result = __instance.CurrentUpgradeLevel;
        }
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
