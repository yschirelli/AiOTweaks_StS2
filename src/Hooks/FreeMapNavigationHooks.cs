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
/// Free Map Navigation (Flying Boots mode) patches, travelability refresh, and combat action-queue guards.
/// </summary>
public static class FreeMapNavigationHooks
{
    private static readonly FieldInfo? NMapPointScreenField = AccessTools.Field(typeof(NMapPoint), "_screen");
    private static readonly FieldInfo? NMapScreenMapPointDictField = AccessTools.Field(typeof(NMapScreen), "_mapPointDictionary");
    public static readonly MethodInfo? RecalculateTravelabilityMethod = AccessTools.Method(typeof(NMapScreen), "RecalculateTravelability");

    /// <summary>
    /// Free Map Navigation (Flying Boots style): makes all map points clickable regardless of standard pathing connections.
    /// Never allows travel during active combat or while map travel is disabled/in progress.
    /// </summary>
    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapPoint), "get_IsTravelable")]
    public static class NMapPointIsTravelablePatch
    {
        [HarmonyPostfix]
        public static void Postfix(MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapPoint __instance, ref bool __result)
        {
            if (GameHelper.IsInCombat())
            {
                __result = false;
                return;
            }

            if (RunTweaksSaveManager.IsFreeMapNavigationActive())
            {
                var screen = NMapPointScreenField?.GetValue(__instance) as NMapScreen ?? NMapScreen.Instance;
                if (screen != null && screen.IsTraveling)
                {
                    __result = false;
                    return;
                }
                __result = true;
            }
        }
    }

    /// <summary>
    /// Enables debug travel on NMapScreen when Free Map Navigation is enabled, but never during combat.
    /// </summary>
    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapScreen), "get_IsDebugTravelEnabled")]
    public static class NMapScreenIsDebugTravelEnabledPatch
    {
        [HarmonyPostfix]
        public static void Postfix(MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapScreen __instance, ref bool __result)
        {
            if (GameHelper.IsInCombat() || __instance.IsTraveling)
            {
                __result = false;
                return;
            }

            if (RunTweaksSaveManager.IsFreeMapNavigationActive())
            {
                __result = true;
            }
        }
    }

    /// <summary>
    /// When traveling on map with Free Map Navigation active, marks active run as Custom mode.
    /// </summary>
    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapScreen), nameof(MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapScreen.TravelToMapCoord))]
    public static class NMapScreenTravelToMapCoordPatch
    {
        [HarmonyPrefix]
        public static void Prefix()
        {
            if (RunTweaksSaveManager.IsFreeMapNavigationActive())
            {
                RunTweaksSaveManager.EnsureActiveRunMarkedCustomIfNeeded();
            }
        }
    }

    /// <summary>
    /// Sets all unvisited map points to Travelable state when Free Map Navigation is enabled.
    /// This ensures all map points are visually illuminated, selectable, and interactive outside combat.
    /// </summary>
    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapScreen), "RecalculateTravelability")]
    public static class NMapScreenRecalculateTravelabilityPatch
    {
        [HarmonyPostfix]
        public static void Postfix(MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapScreen __instance)
        {
            try
            {
                if (RunTweaksSaveManager.IsFreeMapNavigationActive() && !GameHelper.IsInCombat())
                {
                    var dict = NMapScreenMapPointDictField?.GetValue(__instance) as System.Collections.IDictionary;
                    if (dict != null)
                    {
                        foreach (var val in dict.Values)
                        {
                            if (val is NMapPoint point && point.State != MapPointState.Traveled)
                            {
                                point.State = MapPointState.Travelable;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in NMapScreenRecalculateTravelabilityPatch", ex);
            }
        }
    }

    /// <summary>
    /// Refreshes all map point visuals when opening the map screen outside combat if Free Map Navigation is active.
    /// </summary>
    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapScreen), nameof(MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapScreen.Open))]
    public static class NMapScreenOpenPatch
    {
        [HarmonyPostfix]
        public static void Postfix(MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapScreen __instance)
        {
            if (RunTweaksSaveManager.IsFreeMapNavigationActive() && !GameHelper.IsInCombat())
            {
                __instance.RefreshAllPointVisuals();
            }
        }
    }

    /// <summary>
    /// Prevents selecting or voting for map points while in combat.
    /// </summary>
    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapScreen), nameof(MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapScreen.OnMapPointSelectedLocally))]
    public static class NMapScreenOnMapPointSelectedLocallyPatch
    {
        [HarmonyPrefix]
        public static bool Prefix()
        {
            if (GameHelper.IsInCombat())
            {
                ModLogger.Warn("Blocked map point selection because player is currently in combat!");
                return false;
            }
            return true;
        }
    }

    /// <summary>
    /// Defensive check: Prevents enqueuing NonCombat actions (like map move actions) while combat is active.
    /// </summary>
    [HarmonyPatch(typeof(ActionQueueSynchronizer), nameof(ActionQueueSynchronizer.RequestEnqueue))]
    public static class ActionQueueSynchronizerRequestEnqueuePatch
    {
        [HarmonyPrefix]
        public static bool Prefix(ActionQueueSynchronizer __instance, GameAction action)
        {
            if (action != null && action.ActionType == GameActionType.NonCombat && __instance.CombatState != ActionSynchronizerCombatState.NotInCombat)
            {
                ModLogger.Warn($"ActionQueueSynchronizer: Blocked NonCombat action {action.GetType().Name} while in combat to prevent action queue deadlock!");
                action.Cancel();
                return false;
            }
            return true;
        }
    }

    /// <summary>
    /// Defensive check: If an illegal NonCombat action somehow sits at the front of a player's queue during active combat,
    /// evict it so it does not permanently deadlock the action queue and prevent card plays!
    /// </summary>
    [HarmonyPatch(typeof(ActionQueueSet), nameof(ActionQueueSet.GetReadyAction))]
    public static class ActionQueueSetGetReadyActionPatch
    {
        private static readonly FieldInfo? IsInCombatField = AccessTools.Field(typeof(ActionQueueSet), "_isInCombat");
        private static readonly FieldInfo? ActionQueuesField = AccessTools.Field(typeof(ActionQueueSet), "_actionQueues");
        private static readonly FieldInfo? ActionsListField = AccessTools.Field(AccessTools.Inner(typeof(ActionQueueSet), "ActionQueue"), "actions");
        private static readonly AccessTools.FieldRef<ActionQueueSet, bool>? IsInCombatRef = TryCreateIsInCombatRef();

        private static AccessTools.FieldRef<ActionQueueSet, bool>? TryCreateIsInCombatRef()
        {
            try { return AccessTools.FieldRefAccess<ActionQueueSet, bool>("_isInCombat"); }
            catch { return null; }
        }

        [HarmonyPrefix]
        public static void Prefix(ActionQueueSet __instance)
        {
            try
            {
                bool isInCombat = IsInCombatRef != null
                    ? IsInCombatRef(__instance)
                    : (bool)(IsInCombatField?.GetValue(__instance) ?? false);
                if (!isInCombat) return;

                var queues = ActionQueuesField?.GetValue(__instance) as System.Collections.IList;
                if (queues == null) return;

                for (int i = 0; i < queues.Count; i++)
                {
                    var queue = queues[i];
                    if (queue == null) continue;
                    var actions = ActionsListField?.GetValue(queue) as List<GameAction>;
                    if (actions == null || actions.Count == 0) continue;

                    while (actions.Count > 0 && actions[0].ActionType == GameActionType.NonCombat)
                    {
                        var blockedAction = actions[0];
                        ModLogger.Warn($"ActionQueueSetPatch: Purging illegal NonCombat action {blockedAction.GetType().Name} ({blockedAction}) from front of queue during active combat!");
                        blockedAction.Cancel();
                        actions.RemoveAt(0);
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in ActionQueueSetGetReadyActionPatch", ex);
            }
        }
    }

    public static void RefreshMapNavigationState(bool isFreeRoam)
    {
        try
        {
            if (GameHelper.IsInCombat()) return;
            var screen = NMapScreen.Instance;
            if (screen != null && GodotObject.IsInstanceValid(screen))
            {
                screen.IsTraveling = false;
                RecalculateTravelabilityMethod?.Invoke(screen, null);
                screen.RefreshAllPointVisuals();
                ModLogger.Debug($"MapGenerationHooks: Refreshed map navigation state (isFreeRoam={isFreeRoam})");
            }
        }
        catch (Exception ex)
        {
            ModLogger.Error("Error refreshing map navigation state", ex);
        }
    }
}
