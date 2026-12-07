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
/// Intercepts map node generation weights (Elites, Shops, Unknowns, Rest Sites, Combats),
/// map floor/room length, Neow/Ancient room assignment, and free map navigation (Flying Boots mode).
/// Enforces fair play by switching runs to Seeded/Custom mode when map generation or cheats are active.
/// </summary>
public static class MapGenerationHooks
{
    private static readonly FieldInfo? ElitesField = typeof(MapPointTypeCounts).GetField("<NumOfElites>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo? ShopsField = typeof(MapPointTypeCounts).GetField("<NumOfShops>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo? UnknownsField = typeof(MapPointTypeCounts).GetField("<NumOfUnknowns>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo? RestsField = typeof(MapPointTypeCounts).GetField("<NumOfRests>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly PropertyInfo? RunManagerStateProp = typeof(RunManager).GetProperty("State", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo? RoomSetAncientField = typeof(RoomSet).GetField("_ancient", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo? RoomSetBossField = typeof(RoomSet).GetField("_boss", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo? ActModelRoomsField = typeof(ActModel).GetField("_rooms", BindingFlags.NonPublic | BindingFlags.Instance);

    public static RunState? GetRunState(RunManager? runManager)
    {
        if (runManager == null) return null;
        return (RunManagerStateProp?.GetValue(runManager) as RunState) ?? runManager.DebugOnlyGetState();
    }

    /// <summary>
    /// Evaluates if any map generation weights, multipliers, or pre-run tweaks have been modified from game default.
    /// </summary>
    public static bool AreMapTweaksModified()
    {
        return RunTweaksSaveManager.AreMapTweaksModified();
    }


    /// <summary>
    /// Adjusts generated map length (room/floor count) during ActModel room count calculation across all acts.
    /// StandardActMap and SpoilsActMap invoke ActModel.GetNumberOfRooms() to determine map length.
    /// </summary>
    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Models.ActModel), nameof(MegaCrit.Sts2.Core.Models.ActModel.GetNumberOfRooms))]
    public static class ActModelGetNumberOfRoomsPatch
    {
        [HarmonyPostfix]
        public static void Postfix(MegaCrit.Sts2.Core.Models.ActModel __instance, bool isMultiplayer, ref int __result)
        {
            try
            {
                var preRun = RunTweaksSaveManager.GetEffectivePreRunTweaks();
                if (preRun != null && preRun.MapRoomCount > 15)
                {
                    __result = isMultiplayer ? Math.Max(1, preRun.MapRoomCount - 1) : preRun.MapRoomCount;
                }
            }
            catch
            {
                // Never throw or crash inside room count calculation
            }
        }
    }

    /// <summary>
    /// Adjusts generated map node counts according to configured multipliers and room count scaling during map construction.
    /// </summary>
    [HarmonyPatch(typeof(MapPointTypeCounts), MethodType.Constructor, new Type[] { typeof(int), typeof(int) })]
    public static class MapPointTypeCountsConstructorPatch
    {
        [HarmonyPostfix]
        public static void Postfix(MapPointTypeCounts __instance, int unknownCount, int restCount)
        {
            try
            {
                if (!AreMapTweaksModified()) return;

                var dist = RunTweaksSaveManager.GetEffectivePreRunTweaks().MapNodeDistribution;
                int desiredRooms = Math.Max(15, RunTweaksSaveManager.GetEffectivePreRunTweaks().MapRoomCount);
                float roomScale = desiredRooms > 15 ? (float)desiredRooms / 15.0f : 1.0f;

                float combatMult = dist.CombatWeightMultiplier;
                float normalize = 1.0f / Math.Max(0.01f, combatMult);

                float eliteMult = dist.EliteWeightMultiplier * roomScale * normalize;
                float shopMult = dist.ShopWeightMultiplier * roomScale * normalize;
                float eventMult = dist.EventWeightMultiplier * roomScale * normalize;
                float restMult = dist.RestSiteWeightMultiplier * roomScale * normalize;

                ModLogger.Verbose("MapGenerationHooks", $"MapPointTypeCounts constructor postfix: raw Elites={__instance.NumOfElites}, Shops={__instance.NumOfShops}, Unknowns={__instance.NumOfUnknowns}, Rests={__instance.NumOfRests}, roomScale={roomScale:F2}");

                if (Math.Abs(eliteMult - 1.0f) > 0.001f && ElitesField != null)
                {
                    int adjustedElites = Math.Max(0, (int)Math.Round(__instance.NumOfElites * eliteMult));
                    ElitesField.SetValue(__instance, adjustedElites);
                }

                if (Math.Abs(shopMult - 1.0f) > 0.001f && ShopsField != null)
                {
                    int adjustedShops = Math.Max(0, (int)Math.Round(__instance.NumOfShops * shopMult));
                    ShopsField.SetValue(__instance, adjustedShops);
                }

                if (Math.Abs(eventMult - 1.0f) > 0.001f && UnknownsField != null)
                {
                    int adjustedUnknowns = Math.Max(0, (int)Math.Round(__instance.NumOfUnknowns * eventMult));
                    UnknownsField.SetValue(__instance, adjustedUnknowns);
                }

                if (Math.Abs(restMult - 1.0f) > 0.001f && RestsField != null)
                {
                    int adjustedRests = Math.Max(0, (int)Math.Round(__instance.NumOfRests * restMult));
                    RestsField.SetValue(__instance, adjustedRests);
                }

                ModLogger.Verbose("MapGenerationHooks", $"MapPointTypeCounts adjusted: Elites={__instance.NumOfElites}, Shops={__instance.NumOfShops}, Unknowns={__instance.NumOfUnknowns}, Rests={__instance.NumOfRests}");
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error adjusting MapPointTypeCounts for modified map generation tweaks", ex);
            }
        }
    }

    /// <summary>
    /// Distributes treasure rooms proportionally across the act based on configured
    /// TreasureRoomMultiplier and total act room/floor count.
    /// </summary>
    [HarmonyPatch(typeof(StandardActMap), "AssignPointTypes")]
    public static class StandardActMapAssignPointTypesPatch
    {
        private static readonly FieldInfo? GridField = typeof(StandardActMap).GetField("<Grid>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo? PointTypeCountsField = typeof(StandardActMap).GetField("_pointTypeCounts", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly MethodInfo? AssignRemainingTypesMethod = typeof(StandardActMap).GetMethod("AssignRemainingTypesToRandomPoints", BindingFlags.NonPublic | BindingFlags.Instance);

        private static void ForEachInRow(MapPoint?[,] grid, int rowIndex, Action<MapPoint> processor)
        {
            if (grid == null || rowIndex < 0 || rowIndex >= grid.GetLength(1)) return;
            for (int i = 0; i < grid.GetLength(0); i++)
            {
                MapPoint? mapPoint = grid[i, rowIndex];
                if (mapPoint != null)
                {
                    processor(mapPoint);
                }
            }
        }

        public static List<int> CalculateTreasureRows(int rowCount, float treasureMultiplier) =>
            ModMath.CalculateTreasureRows(rowCount, treasureMultiplier);

        [HarmonyPrefix]
        public static bool Prefix(StandardActMap __instance)
        {
            try
            {
                if (!AreMapTweaksModified()) return true;

                var grid = GridField?.GetValue(__instance) as MapPoint?[,];
                int rowCount = __instance.GetRowCount();
                if (grid == null || rowCount < 2) return true;

                ForEachInRow(grid, rowCount - 1, p =>
                {
                    p.PointType = MapPointType.RestSite;
                    p.CanBeModified = false;
                });

                float treasureMult = RunTweaksSaveManager.GetEffectivePreRunTweaks().MapNodeDistribution.TreasureRoomMultiplier;
                var treasureRows = CalculateTreasureRows(rowCount, treasureMult);
                var treasureType = __instance.ShouldReplaceTreasureWithElites ? MapPointType.Elite : MapPointType.Treasure;

                foreach (int treasureRow in treasureRows)
                {
                    ForEachInRow(grid, treasureRow, p =>
                    {
                        p.PointType = treasureType;
                        p.CanBeModified = false;
                    });
                }

                ForEachInRow(grid, 1, p =>
                {
                    p.PointType = MapPointType.Monster;
                    p.CanBeModified = false;
                });

                var pointTypeCounts = PointTypeCountsField?.GetValue(__instance) as MapPointTypeCounts;
                if (pointTypeCounts != null && AssignRemainingTypesMethod != null)
                {
                    var list = new List<MapPointType>();
                    for (int i = 0; i < pointTypeCounts.NumOfRests; i++) list.Add(MapPointType.RestSite);
                    for (int j = 0; j < pointTypeCounts.NumOfShops; j++) list.Add(MapPointType.Shop);
                    for (int k = 0; k < pointTypeCounts.NumOfElites; k++) list.Add(MapPointType.Elite);
                    for (int l = 0; l < pointTypeCounts.NumOfUnknowns; l++) list.Add(MapPointType.Unknown);

                    var queue = new Queue<MapPointType>(list);
                    AssignRemainingTypesMethod.Invoke(__instance, new object[] { queue });
                }

                foreach (MapPoint p in __instance.GetAllMapPoints())
                {
                    if (p.PointType == MapPointType.Unassigned)
                    {
                        p.PointType = MapPointType.Monster;
                    }
                }

                __instance.BossMapPoint.PointType = MapPointType.Boss;
                __instance.StartingMapPoint.PointType = MapPointType.Ancient;
                if (__instance.SecondBossMapPoint != null)
                {
                    __instance.SecondBossMapPoint.PointType = MapPointType.Boss;
                }

                ModLogger.Verbose("MapGenerationHooks", $"AssignPointTypes completed: rowCount={rowCount}, treasureMult={treasureMult:F1}, treasureRows=[{string.Join(",", treasureRows)}]");
                return false;
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in StandardActMapAssignPointTypesPatch, falling back to original logic", ex);
                return true;
            }
        }
    }

    /// <summary>
    /// Prevents 'Cannot find next node' exception in StandardActMap.GenerateNextCoord when generating large maps.
    /// If all 3 direction choices produce a crossover conflict, relaxes crossover check to guarantee path completion.
    /// </summary>
    [HarmonyPatch(typeof(StandardActMap), "GenerateNextCoord")]
    public static class StandardActMapGenerateNextCoordPatch
    {
        private static readonly MethodInfo? HasInvalidCrossoverMethod = typeof(StandardActMap).GetMethod("HasInvalidCrossover", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo? RngField = typeof(StandardActMap).GetField("_rng", BindingFlags.NonPublic | BindingFlags.Instance);

        [HarmonyPrefix]
        public static bool Prefix(StandardActMap __instance, MapPoint current, ref MapCoord __result)
        {
            if (__instance.GetRowCount() <= 15)
            {
                // On standard 15-floor maps, let vanilla execute its exact PRNG shuffle and crossover check.
                // We only intervene if row count is expanded beyond standard 15 floors.
                return true;
            }

            try
            {
                int col = current.coord.col;
                int leftCol = Math.Max(0, col - 1);
                int rightCol = Math.Min(col + 1, 6);
                int row = current.coord.row + 1;

                var rng = (RngField?.GetValue(__instance) as MegaCrit.Sts2.Core.Random.Rng) ?? GameHelper.CreateRng(0UL, "generate_next_coord_fallback");
                var directions = new System.Collections.Generic.List<int> { -1, 0, 1 };

                for (int i = directions.Count - 1; i > 0; i--)
                {
                    int j = rng.NextInt(0, i + 1);
                    (directions[i], directions[j]) = (directions[j], directions[i]);
                }

                foreach (int dir in directions)
                {
                    int targetCol = dir switch
                    {
                        -1 => leftCol,
                        0 => col,
                        1 => rightCol,
                        _ => col
                    };

                    bool hasCrossover = false;
                    if (HasInvalidCrossoverMethod != null)
                    {
                        hasCrossover = (bool)(HasInvalidCrossoverMethod.Invoke(__instance, new object[] { current, targetCol }) ?? false);
                    }

                    if (!hasCrossover)
                    {
                        __result = new MapCoord { col = targetCol, row = row };
                        return false;
                    }
                }

                // Safe Fallback for long maps: if boxed in by crossovers, choose straight or nearest valid column without crashing
                int fallbackCol = col;
                if (leftCol != col && rightCol != col)
                {
                    fallbackCol = rng.NextBool() ? leftCol : rightCol;
                }
                else if (leftCol != col)
                {
                    fallbackCol = leftCol;
                }
                else if (rightCol != col)
                {
                    fallbackCol = rightCol;
                }

                ModLogger.Verbose("MapGenerationHooks", $"GenerateNextCoord fallback step used at row {row} (col {col} -> {fallbackCol}) to avoid generation deadlock.");
                __result = new MapCoord { col = fallbackCol, row = row };
                return false;
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in StandardActMapGenerateNextCoordPatch safe generation", ex);
                __result = new MapCoord { col = current.coord.col, row = current.coord.row + 1 };
                return false;
            }
        }

        [HarmonyFinalizer]
        public static Exception? Finalizer(StandardActMap __instance, MapPoint current, Exception? __exception, ref MapCoord __result)
        {
            if (__exception != null)
            {
                int col = current.coord.col;
                int row = current.coord.row + 1;
                __result = new MapCoord { col = col, row = row };
                ModLogger.Warn($"StandardActMap.GenerateNextCoord safely recovered from exception at row {row}, col {col}.");
                return null;
            }
            return null;
        }
    }

    /// <summary>
    /// Replaces the exponential O(2^N) recursive path enumeration in MapPathPruning.FindAllPaths
    /// with a fast bounded DFS search (capped to 150 paths).
    /// </summary>
    [HarmonyPatch(typeof(MapPathPruning), nameof(MapPathPruning.FindAllPaths))]
    public static class MapPathPruningFindAllPathsPatch
    {
        private const int MaxPathsToAnalyze = 150;

        [HarmonyPrefix]
        public static bool Prefix(MapPoint currentMapPoint, ref List<List<MapPoint>> __result)
        {
            if (!AreMapTweaksModified()) return true;

            try
            {
                var result = new List<List<MapPoint>>();
                var currentPath = new List<MapPoint>();

                void Dfs(MapPoint node)
                {
                    if (result.Count >= MaxPathsToAnalyze) return;

                    currentPath.Add(node);

                    if (node.PointType == MapPointType.Boss || node.Children.Count == 0)
                    {
                        result.Add(new List<MapPoint>(currentPath));
                    }
                    else
                    {
                        foreach (MapPoint child in node.Children)
                        {
                            Dfs(child);
                            if (result.Count >= MaxPathsToAnalyze) break;
                        }
                    }

                    currentPath.RemoveAt(currentPath.Count - 1);
                }

                Dfs(currentMapPoint);
                __result = result;
                return false;
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in MapPathPruningFindAllPathsPatch, falling back to empty path list", ex);
                __result = new List<List<MapPoint>>();
                return false;
            }
        }
    }

    /// <summary>
    /// Caps the duplicate segment pruning loop to at most 20 passes to prevent iteration deadlocks
    /// or throwing InvalidOperationException on complex dense maps.
    /// </summary>
    [HarmonyPatch(typeof(MapPathPruning), nameof(MapPathPruning.PruneDuplicateSegments))]
    public static class MapPathPruningPruneDuplicateSegmentsPatch
    {
        private static readonly MethodInfo? PrunePathsMethod = typeof(MapPathPruning).GetMethod("PrunePaths", BindingFlags.NonPublic | BindingFlags.Static);

        [HarmonyPrefix]
        public static bool Prefix(MapPoint?[,] grid, HashSet<MapPoint> startMapPoints, MapPoint startingMapPoint, MegaCrit.Sts2.Core.Random.Rng rng)
        {
            if (!AreMapTweaksModified()) return true;

            try
            {
                int iterations = 0;
                List<List<MapPoint[]>> matchingSegments = MapPathPruning.FindMatchingSegments(startingMapPoint);
                while (matchingSegments.Count > 0 && iterations < 20)
                {
                    bool pruned = false;
                    if (PrunePathsMethod != null)
                    {
                        pruned = (bool)(PrunePathsMethod.Invoke(null, new object[] { grid, startMapPoints, matchingSegments, rng }) ?? false);
                    }
                    if (!pruned) break;

                    iterations++;
                    matchingSegments = MapPathPruning.FindMatchingSegments(startingMapPoint);
                }
                return false;
            }
            catch (Exception ex)
            {
                ModLogger.Verbose("MapGenerationHooks", $"PruneDuplicateSegments safe completion: {ex.Message}");
                return false;
            }
        }
    }

    /// <summary>
    /// Caps the oscillation loop in SpreadAdjacentMapPoints to at most 10 passes per row.
    /// Prevents infinite loops if node placement constraints oscillate.
    /// </summary>
    [HarmonyPatch(typeof(MapPostProcessing), nameof(MapPostProcessing.SpreadAdjacentMapPoints))]
    public static class MapPostProcessingSpreadAdjacentMapPointsPatch
    {
        private static readonly MethodInfo? GetAllowedPositionsMethod = typeof(MapPostProcessing).GetMethod("GetAllowedPositions", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo? ComputeGapMethod = typeof(MapPostProcessing).GetMethod("ComputeGap", BindingFlags.NonPublic | BindingFlags.Static);

        [HarmonyPrefix]
        public static bool Prefix(MapPoint?[,] grid, ref MapPoint?[,] __result)
        {
            if (!AreMapTweaksModified()) return true;

            try
            {
                int length = grid.GetLength(0);
                int length2 = grid.GetLength(1);
                for (int i = 0; i < length2; i++)
                {
                    List<MapPoint> list = new List<MapPoint>(length2);
                    for (int j = 0; j < length; j++)
                    {
                        MapPoint? mapPoint = grid[j, i];
                        if (mapPoint != null)
                        {
                            list.Add(mapPoint);
                        }
                    }

                    int passes = 0;
                    bool flag;
                    do
                    {
                        flag = false;
                        passes++;
                        if (passes > 10) break;

                        foreach (MapPoint item in list)
                        {
                            int col = item.coord.col;
                            HashSet<int>? allowedPositions = GetAllowedPositionsMethod?.Invoke(null, new object[] { item, length }) as HashSet<int>;
                            if (allowedPositions == null) continue;

                            int num = (int)(ComputeGapMethod?.Invoke(null, new object[] { col, list, item }) ?? int.MaxValue);
                            int num2 = col;
                            int num3 = num;
                            foreach (int item2 in allowedPositions)
                            {
                                if (item2 != col && (grid[item2, i] == null || grid[item2, i] == item))
                                {
                                    int num4 = (int)(ComputeGapMethod?.Invoke(null, new object[] { item2, list, item }) ?? int.MaxValue);
                                    if (num4 > num3)
                                    {
                                        num2 = item2;
                                        num3 = num4;
                                    }
                                }
                            }
                            if (num2 != col)
                            {
                                grid[col, i] = null;
                                grid[num2, i] = item;
                                item.coord.col = num2;
                                flag = true;
                            }
                        }
                    }
                    while (flag);
                }

                __result = grid;
                return false;
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in MapPostProcessingSpreadAdjacentMapPointsPatch, returning raw grid", ex);
                __result = grid;
                return false;
            }
        }
    }

    /// Protects StandardActMap.CreateFor against any uncaught exceptions by returning a verified fallback map.
    /// </summary>
    [HarmonyPatch(typeof(StandardActMap), nameof(StandardActMap.CreateFor))]
    public static class StandardActMapCreateForPatch
    {
        [HarmonyPrefix]
        public static bool Prefix(RunState runState, bool replaceTreasureWithElites, ref StandardActMap __result)
        {
            int loop = RuntimeStateManager.CurrentEndlessLoopCount;
            if (loop > 0)
            {
                uint loopSeed = (uint)((GameHelper.GetRunSeed(runState.Rng) ?? 0UL) ^ ((uint)loop * 0x9E3779B9u));
                var rng = GameHelper.CreateRng(loopSeed, $"act_{runState.CurrentActIndex + 1}_loop_{loop}_map");
                __result = new StandardActMap(rng, runState.Act, runState.Players.Count > 1, replaceTreasureWithElites, runState.Act.HasSecondBoss);
                return false;
            }
            return true;
        }

        [HarmonyFinalizer]
        public static Exception? Finalizer(RunState runState, bool replaceTreasureWithElites, Exception? __exception, ref StandardActMap __result)
        {
            if (__exception != null)
            {
                ModLogger.Error("StandardActMap.CreateFor encountered an error during custom generation; recovering with fallback standard map.", __exception);
                try
                {
                    __result = new StandardActMap(
                        GameHelper.CreateRng(GameHelper.GetRunSeed(runState.Rng) ?? 0UL, $"act_{runState.CurrentActIndex + 1}_map_fallback"),
                        runState.Act,
                        runState.Players.Count > 1,
                        replaceTreasureWithElites,
                        runState.Act.HasSecondBoss,
                        null,
                        false // Disable pruning on fallback to guarantee 100% reliability
                    );
                    return null;
                }
                catch (Exception fallbackEx)
                {
                    ModLogger.Error("Critical error creating fallback StandardActMap", fallbackEx);
                }
            }
            return null;
        }
    }

    #region Neow & Run Initialization Patches

    [HarmonyPatch(typeof(RunManager), "SetStartedWithNeowFlag")]
    public static class SetStartedWithNeowFlagPatch
    {
        [HarmonyPostfix]
        public static void Postfix(RunManager __instance)
        {
            try
            {
                var state = GetRunState(__instance);
                if (state?.ExtraFields != null)
                {
                    bool forceNeow = RunTweaksSaveManager.GetEffectivePreRunTweaks().ForceNeowBonus;
                    state.ExtraFields.StartedWithNeow = forceNeow;
                    ModLogger.Debug($"MapGenerationHooks: SetStartedWithNeowFlag override applied -> StartedWithNeow = {forceNeow}");
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in SetStartedWithNeowFlagPatch", ex);
            }
        }
    }

    [HarmonyPatch(typeof(RunManager), "InitializeNewRun")]
    public static class InitializeNewRunPatch
    {
        [HarmonyPostfix]
        public static void Postfix(RunManager __instance)
        {
            try
            {
                var state = GetRunState(__instance);
                if (state?.ExtraFields != null)
                {
                    bool forceNeow = RunTweaksSaveManager.GetEffectivePreRunTweaks().ForceNeowBonus;
                    state.ExtraFields.StartedWithNeow = forceNeow;
                    ModLogger.Verbose("MapGenerationHooks", $"InitializeNewRun -> StartedWithNeow ensured to {forceNeow}");
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in InitializeNewRunPatch", ex);
            }
        }
    }

    /// <summary>
    /// Guarantees that Overgrowth (Act 1) always provides Neow as an unlocked Ancient
    /// whenever ForceNeowBonus is enabled or when the profile has not yet unlocked NeowEpoch.
    /// </summary>
    [HarmonyPatch(typeof(Overgrowth), nameof(Overgrowth.GetUnlockedAncients))]
    public static class OvergrowthGetUnlockedAncientsPatch
    {
        [HarmonyPostfix]
        public static void Postfix(Overgrowth __instance, UnlockState unlockState, ref IEnumerable<AncientEventModel> __result)
        {
            try
            {
                if (RunTweaksSaveManager.GetEffectivePreRunTweaks().ForceNeowBonus || !__result.Any())
                {
                    __result = new AncientEventModel[] { ModelDb.AncientEvent<Neow>() };
                    ModLogger.Verbose("MapGenerationHooks", "Overgrowth.GetUnlockedAncients: Injected Neow into unlocked ancients list.");
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in OvergrowthGetUnlockedAncientsPatch", ex);
            }
        }
    }

    /// <summary>
    /// Guarantees that Underdocks (Act 1 variant) always provides Neow as an unlocked Ancient
    /// whenever ForceNeowBonus is enabled or when the profile has not yet unlocked NeowEpoch.
    /// </summary>
    [HarmonyPatch(typeof(Underdocks), nameof(Underdocks.GetUnlockedAncients))]
    public static class UnderdocksGetUnlockedAncientsPatch
    {
        [HarmonyPostfix]
        public static void Postfix(Underdocks __instance, UnlockState unlockState, ref IEnumerable<AncientEventModel> __result)
        {
            try
            {
                if (RunTweaksSaveManager.GetEffectivePreRunTweaks().ForceNeowBonus || !__result.Any())
                {
                    __result = new AncientEventModel[] { ModelDb.AncientEvent<Neow>() };
                    ModLogger.Verbose("MapGenerationHooks", "Underdocks.GetUnlockedAncients: Injected Neow into unlocked ancients list.");
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in UnderdocksGetUnlockedAncientsPatch", ex);
            }
        }
    }

    /// <summary>
    /// Ensures that after ActModel.GenerateRooms finishes, the act's RoomSet has a valid Ancient assigned
    /// (especially for Act 1 / Overgrowth when NeowEpoch is unrevealed on fresh profiles).
    /// </summary>
    [HarmonyPatch]
    public static class ActModelGenerateRoomsPatch
    {
        [HarmonyTargetMethod]
        public static MethodBase? TargetMethod()
        {
            return typeof(ActModel).GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .FirstOrDefault(m => m.Name == nameof(ActModel.GenerateRooms)
                    && m.GetParameters().Length >= 3
                    && m.GetParameters()[0].ParameterType == typeof(Rng));
        }

        [HarmonyPostfix]
        public static void Postfix(ActModel __instance, Rng rng)
        {
            try
            {
                if (ActModelRoomsField?.GetValue(__instance) is RoomSet rooms)
                {
                    if (!rooms.HasAncient)
                    {
                        AncientEventModel? fallbackAncient = null;
                        if (__instance.AllAncients != null && __instance.AllAncients.Any())
                        {
                            fallbackAncient = rng.NextItem(__instance.AllAncients) ?? __instance.AllAncients.FirstOrDefault();
                        }
                        if (fallbackAncient == null)
                        {
                            fallbackAncient = ModelDb.AncientEvent<Neow>();
                        }

                        rooms.Ancient = fallbackAncient;
                        ModLogger.Debug($"ActModel.GenerateRooms: Assigned fallback Ancient '{fallbackAncient?.Id.Entry}' to act '{__instance.Id.Entry}'.");
                    }
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in ActModelGenerateRoomsPatch", ex);
            }
        }
    }

    /// <summary>
    /// Prevents 'RoomSet.Ancient not set! You must call GenerateRooms' InvalidOperationException
    /// by returning a valid fallback Ancient (Neow) if accessed before generation or on unassigned sets.
    /// </summary>
    [HarmonyPatch(typeof(RoomSet), "get_Ancient")]
    public static class RoomSetGetAncientPatch
    {
        [HarmonyPrefix]
        public static bool Prefix(RoomSet __instance, ref AncientEventModel __result)
        {
            try
            {
                var ancient = RoomSetAncientField?.GetValue(__instance) as AncientEventModel;
                if (ancient != null)
                {
                    __result = ancient;
                    return false; // Skip original getter to avoid null check throw
                }

                var fallback = ModelDb.AncientEvent<Neow>();
                __result = fallback;
                ModLogger.Verbose("MapGenerationHooks", "RoomSet.get_Ancient: _ancient was null on access; safely supplied transient Neow fallback.");
                return false;
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in RoomSetGetAncientPatch", ex);
                return true;
            }
        }
    }

    /// <summary>
    /// Prevents 'RoomSet.Boss not set! You must call GenerateRooms' InvalidOperationException
    /// by providing a safe transient fallback boss if accessed prior to generation, without locking _boss prematurely.
    /// </summary>
    [HarmonyPatch(typeof(RoomSet), "get_Boss")]
    public static class RoomSetGetBossPatch
    {
        [HarmonyPrefix]
        public static bool Prefix(RoomSet __instance, ref EncounterModel __result)
        {
            try
            {
                var boss = RoomSetBossField?.GetValue(__instance) as EncounterModel;
                if (boss != null)
                {
                    __result = boss;
                    return false;
                }

                var fallbackBoss = ModelDb.Encounter<VantomBoss>();
                __result = fallbackBoss;
                ModLogger.Verbose("MapGenerationHooks", "RoomSet.get_Boss: _boss was null on access; safely supplied transient boss fallback.");
                return false;
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in RoomSetGetBossPatch", ex);
                return true;
            }
        }
    }
    #endregion

    #region Procedural Generation & Tutorial Bypass Patches

    /// <summary>
    /// Bypasses hardcoded tutorial card rewards and potion drops (e.g. Ironclad run 0
    /// always getting Setup Strike / Tremble / Blood Wall) when procedural mode is enabled or in custom runs.
    /// </summary>
    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Rewards.RewardsSet), "TryGenerateTutorialRewards")]
    public static class RewardsSetTryGenerateTutorialRewardsPatch
    {
        [HarmonyPrefix]
        public static bool Prefix(ref bool __result)
        {
            try
            {
                if (RunTweaksSaveManager.GetEffectivePreRunTweaks().BypassTutorialAndDiscoveryLocks ||
                    RunTweaksSaveManager.IsCustomRunPending() ||
                    RunTweaksSaveManager.IsRunActiveAndCustom())
                {
                    __result = false;
                    return false;
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in RewardsSetTryGenerateTutorialRewardsPatch", ex);
            }
            return true;
        }
    }

    /// <summary>
    /// Prevents forcing fixed encounter sequences (e.g. Overgrowth forcing NibbitsWeak -> SlimesWeak -> ShrinkerBeetleWeak)
    /// when procedural generation is active.
    /// </summary>
    [HarmonyPatch(typeof(RunManager), nameof(RunManager.ShouldApplyTutorialModifications))]
    public static class RunManagerShouldApplyTutorialModificationsPatch
    {
        [HarmonyPostfix]
        public static void Postfix(ref bool __result)
        {
            try
            {
                if (RunTweaksSaveManager.GetEffectivePreRunTweaks().BypassTutorialAndDiscoveryLocks ||
                    RunTweaksSaveManager.IsCustomRunPending() ||
                    RunTweaksSaveManager.IsRunActiveAndCustom())
                {
                    __result = false;
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in RunManagerShouldApplyTutorialModificationsPatch", ex);
            }
        }
    }

    /// <summary>
    /// Prevents forcing fixed BossDiscoveryOrder (which forces VantomBoss as the Act 1 boss on fresh profiles)
    /// when procedural generation is active, allowing true PRNG item selection from AllBossEncounters.
    /// </summary>
    [HarmonyPatch(typeof(ActModel), nameof(ActModel.ApplyDiscoveryOrderModifications))]
    public static class ActModelApplyDiscoveryOrderModificationsPatch
    {
        [HarmonyPrefix]
        public static bool Prefix()
        {
            try
            {
                if (RunTweaksSaveManager.GetEffectivePreRunTweaks().BypassTutorialAndDiscoveryLocks ||
                    RunTweaksSaveManager.IsCustomRunPending() ||
                    RunTweaksSaveManager.IsRunActiveAndCustom())
                {
                    return false; // Skip discovery order locks, leaving rooms.Boss randomly rolled by rng.NextItem
                }
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in ActModelApplyDiscoveryOrderModificationsPatch", ex);
            }
            return true;
        }
    }

    #endregion
}
