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
/// Adjusts map background scrolling, parchment layout sizing, boss node positioning, and start-of-act animations.
/// </summary>
public static class MapScreenLayoutHooks
{
    private static readonly FieldInfo? NMapScreenSecondBossNodeField = AccessTools.Field(typeof(NMapScreen), "_secondBossPointNode");
    private static readonly FieldInfo? NMapScreenBossNodeField = AccessTools.Field(typeof(NMapScreen), "_bossPointNode");
    private static readonly FieldInfo? NMapScreenMapField = AccessTools.Field(typeof(NMapScreen), "_map");
    private static readonly FieldInfo? NMapScreenDistYField = AccessTools.Field(typeof(NMapScreen), "_distY");
    private static readonly FieldInfo? NMapBgWindowField = AccessTools.Field(typeof(NMapBg), "_window");
    private static readonly FieldInfo? NMapBgOffsetXField = AccessTools.Field(typeof(NMapBg), "_offsetX");
    private static readonly FieldInfo? NMapBgDrawingsField = AccessTools.Field(typeof(NMapBg), "_drawings");
    private static readonly FieldInfo? NMapBgMapTopField = AccessTools.Field(typeof(NMapBg), "_mapTop");
    private static readonly FieldInfo? NMapBgMapMidField = AccessTools.Field(typeof(NMapBg), "_mapMid");
    private static readonly FieldInfo? NMapBgMapBotField = AccessTools.Field(typeof(NMapBg), "_mapBot");
    private static readonly FieldInfo? NMapBgRunStateField = AccessTools.Field(typeof(NMapBg), "_runState");

    private static float _currentExtraOffsetY = 0f;

    /// <summary>
    /// Gets the current extra vertical offset for the parchment background (NMapBg).
    /// </summary>
    public static float GetCurrentExtraOffsetY() => _currentExtraOffsetY;

    /// <summary>
    /// Computes the dynamic maximum top scroll position based on the act's boss node position.
    /// </summary>
    public static float GetMaxScrollTop(NMapScreen screen)
    {
        var secondBoss = NMapScreenSecondBossNodeField?.GetValue(screen) as Control;
        var boss = NMapScreenBossNodeField?.GetValue(screen) as Control;
        Control? topNode = secondBoss ?? boss;
        if (topNode != null)
        {
            return Math.Max(1800f, -topNode.Position.Y - 180f);
        }

        var map = NMapScreenMapField?.GetValue(screen) as ActMap;
        if (map == null) return 1800f;

        int rowCount = map.GetRowCount();
        float num = (map.SecondBossMapPoint != null) ? 0.9f : 1f;
        float distY = (float)(NMapScreenDistYField?.GetValue(screen) ?? (166.0714f * num));
        float totalHeight = (rowCount - 1) * distY;
        float bossSpacing = (map.SecondBossMapPoint != null) ? 430f : 395f;
        float bossY = 740f - totalHeight - bossSpacing;
        if (map.SecondBossMapPoint != null)
        {
            bossY -= 300f * num;
        }

        float maxScroll = -bossY - 180f;
        return Math.Max(1800f, maxScroll);
    }

    private static Vector2 GetMapBgViewportSize(NMapBg mapBg)
    {
        if (NMapBgWindowField?.GetValue(mapBg) is Window window)
        {
            return new Vector2(window.Size.X, window.Size.Y);
        }
        return mapBg.IsInsideTree() ? mapBg.GetViewportRect().Size : Vector2.Zero;
    }

    private static void ApplyMapBgPosition(NMapBg mapBg, float extraOffsetY)
    {
        float bgTop = -1620f - extraOffsetY;
        float adjustY = -1540f - extraOffsetY;
        float offsetX = (float)(NMapBgOffsetXField?.GetValue(mapBg) ?? mapBg.Position.X);
        Vector2 viewportSize = GetMapBgViewportSize(mapBg);

        if (viewportSize.Y > 0f)
        {
            float aspect = Math.Max(1.3333334f, viewportSize.X / viewportSize.Y);
            if (aspect < 1.7777778f)
            {
                float p = (aspect - 1.3333334f) / 0.44444442f;
                mapBg.Position = new Vector2(offsetX, Mathf.Remap(Ease.CubicOut(p), 0f, 1f, adjustY, bgTop));
            }
            else
            {
                mapBg.Position = new Vector2(offsetX, bgTop);
            }
        }
        else
        {
            mapBg.Position = new Vector2(offsetX, bgTop);
        }

        var drawings = NMapBgDrawingsField?.GetValue(mapBg) as NMapDrawings;
        drawings?.RepositionBasedOnBackground(mapBg);
    }

    private static void AdjustMapBackground(NMapBg? mapBg, float totalHeight, float bossY)
    {
        try
        {
            if (mapBg == null) return;

            var existingExtras = mapBg.GetChildren().OfType<TextureRect>().Where(c => c.Name.ToString().StartsWith("MapMid_Extra_")).ToList();
            foreach (var extra in existingExtras)
            {
                mapBg.RemoveChild(extra);
                extra.QueueFree();
            }

            // Vanilla parchment covers boss at -1980 with bg top at -1620 (height = 3240px)
            // If map is longer than 15 floors, add identical 1080px middle parchment tiles
            float extraHeight = Math.Max(0f, (-bossY - 360f) - 1620f);
            int extraSections = (int)Math.Ceiling(extraHeight / 1080f);
            _currentExtraOffsetY = extraSections * 1080f;

            var mapTop = NMapBgMapTopField?.GetValue(mapBg) as TextureRect;
            var mapMid = NMapBgMapMidField?.GetValue(mapBg) as TextureRect;
            var mapBot = NMapBgMapBotField?.GetValue(mapBg) as TextureRect;
            var runState = NMapBgRunStateField?.GetValue(mapBg) as RunState;

            // Ensure vanilla MapTop, MapMid, and MapBot maintain exact standard dimensions
            if (mapTop != null)
            {
                mapTop.CustomMinimumSize = new Vector2(0f, 1080f);
                mapTop.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
                mapTop.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
                mapTop.UseParentMaterial = true;
            }
            if (mapMid != null)
            {
                mapMid.CustomMinimumSize = new Vector2(0f, 1080f);
                mapMid.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
                mapMid.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
                mapMid.UseParentMaterial = true;
            }
            if (mapBot != null)
            {
                mapBot.CustomMinimumSize = new Vector2(0f, 1080f);
                mapBot.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
                mapBot.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
                mapBot.UseParentMaterial = true;
            }

            if (mapMid != null && extraSections > 0)
            {
                for (int i = 0; i < extraSections; i++)
                {
                    var extraMid = new TextureRect
                    {
                        Name = $"MapMid_Extra_{i}",
                        Texture = runState?.Act?.MapMidBg ?? mapMid.Texture,
                        CustomMinimumSize = new Vector2(0f, 1080f),
                        LayoutMode = 2,
                        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                        UseParentMaterial = true,
                        MouseFilter = Control.MouseFilterEnum.Ignore,
                        TextureFilter = mapMid.TextureFilter,
                        TextureRepeat = mapMid.TextureRepeat,
                        SizeFlagsHorizontal = mapMid.SizeFlagsHorizontal,
                        SizeFlagsVertical = mapMid.SizeFlagsVertical
                    };
                    mapBg.AddChild(extraMid);
                    mapBg.MoveChild(extraMid, 1 + i); // Place between MapTop (0) and MapBot
                }
            }

            ApplyMapBgPosition(mapBg, _currentExtraOffsetY);
        }
        catch (Exception ex)
        {
            ModLogger.Error("Error adjusting map background parchment", ex);
        }
    }

    /// <summary>
    /// Ensures map parchment position remains accurate across window/viewport size changes.
    /// </summary>
    [HarmonyPatch]
    public static class NMapBgOnWindowChangePatch
    {
        [HarmonyTargetMethod]
        public static MethodBase? TargetMethod()
        {
            return AccessTools.Method(typeof(NMapBg), "OnViewportChange")
                ?? AccessTools.Method(typeof(NMapBg), "OnWindowChange");
        }

        [HarmonyPrefix]
        public static bool Prefix(NMapBg __instance)
        {
            try
            {
                ApplyMapBgPosition(__instance, GetCurrentExtraOffsetY());
                return false;
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in NMapBg viewport change prefix", ex);
                return true;
            }
        }
    }

    /// <summary>
    /// Sets up map screen with proportional, natural floor distances and dynamic parchment scroll height
    /// for any custom floor count selected in AIOTweaks.
    /// </summary>
    [HarmonyPatch(typeof(NMapScreen), nameof(NMapScreen.SetMap))]
    public static class NMapScreenSetMapPatch
    {
        private static readonly FieldInfo MapField = AccessTools.Field(typeof(NMapScreen), "_map");
        private static readonly FieldInfo PointsField = AccessTools.Field(typeof(NMapScreen), "_points");
        private static readonly FieldInfo BossPointNodeField = AccessTools.Field(typeof(NMapScreen), "_bossPointNode");
        private static readonly FieldInfo SecondBossPointNodeField = AccessTools.Field(typeof(NMapScreen), "_secondBossPointNode");
        private static readonly FieldInfo StartingPointNodeField = AccessTools.Field(typeof(NMapScreen), "_startingPointNode");
        private static readonly FieldInfo MapBgContainerField = AccessTools.Field(typeof(NMapScreen), "_mapBgContainer");
        private static readonly FieldInfo MarkerField = AccessTools.Field(typeof(NMapScreen), "_marker");
        private static readonly FieldInfo MapPointDictField = AccessTools.Field(typeof(NMapScreen), "_mapPointDictionary");
        private static readonly FieldInfo PathsField = AccessTools.Field(typeof(NMapScreen), "_paths");
        private static readonly FieldInfo RunStateField = AccessTools.Field(typeof(NMapScreen), "_runState");
        private static readonly FieldInfo HasPlayedAnimationField = AccessTools.Field(typeof(NMapScreen), "_hasPlayedAnimation");
        private static readonly FieldInfo? DistXField = AccessTools.Field(typeof(NMapScreen), "_distX");
        private static readonly FieldInfo? DistYField = AccessTools.Field(typeof(NMapScreen), "_distY");
        private static readonly FieldInfo TickTraveledScaleField = AccessTools.Field(typeof(NMapScreen), "_tickTraveledScale");

        private static readonly MethodInfo? ToCenterAnchoredPositionMethod = AccessTools.Method(typeof(NMapScreen), "ToCenterAnchoredPosition");
        private static readonly MethodInfo RemoveAllMapPointsAndPathsMethod = AccessTools.Method(typeof(NMapScreen), "RemoveAllMapPointsAndPaths");
        private static readonly MethodInfo DrawPathsMethod = AccessTools.Method(typeof(NMapScreen), "DrawPaths");
        private static readonly MethodInfo InitMapVotesMethod = AccessTools.Method(typeof(NMapScreen), "InitMapVotes");
        private static readonly MethodInfo RefreshAllMapPointVotesMethod = AccessTools.Method(typeof(NMapScreen), "RefreshAllMapPointVotes");
        private static readonly MethodInfo RecalculateTravelabilityMethod = FreeMapNavigationHooks.RecalculateTravelabilityMethod!;
        private static readonly MethodInfo RefreshAllPointVisualsMethod = AccessTools.Method(typeof(NMapScreen), "RefreshAllPointVisuals");

        private static readonly MethodInfo? BossCreate4Arg = typeof(NBossMapPoint).GetMethod(
            nameof(NBossMapPoint.Create),
            new[] { typeof(MapPoint), typeof(NMapScreen), typeof(EncounterModel), typeof(IRunState) });
        private static readonly MethodInfo? BossCreate3Arg = typeof(NBossMapPoint).GetMethod(
            nameof(NBossMapPoint.Create),
            new[] { typeof(MapPoint), typeof(NMapScreen), typeof(IRunState) });
        private static readonly MethodInfo? AncientCreate4Arg = typeof(NAncientMapPoint).GetMethod(
            nameof(NAncientMapPoint.Create),
            new[] { typeof(MapPoint), typeof(NMapScreen), typeof(AncientEventModel), typeof(IRunState) });
        private static readonly MethodInfo? AncientCreate3Arg = typeof(NAncientMapPoint).GetMethod(
            nameof(NAncientMapPoint.Create),
            new[] { typeof(MapPoint), typeof(NMapScreen), typeof(IRunState) });
        private static readonly PropertyInfo? ActBossEncounterProp = typeof(ActModel).GetProperty("BossEncounter", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly PropertyInfo? ActSecondBossEncounterProp = typeof(ActModel).GetProperty("SecondBossEncounter", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly PropertyInfo? ActAncientProp = typeof(ActModel).GetProperty("Ancient", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

        private static NBossMapPoint CreateBossMapPoint(MapPoint point, NMapScreen screen, RunState runState, bool isSecondBoss)
        {
            if (BossCreate4Arg != null)
            {
                var encounter = isSecondBoss
                    ? (ActSecondBossEncounterProp?.GetValue(runState.Act) as EncounterModel)
                    : (ActBossEncounterProp?.GetValue(runState.Act) as EncounterModel);
                return (NBossMapPoint)BossCreate4Arg.Invoke(null, new object?[] { point, screen, encounter, runState })!;
            }
            if (BossCreate3Arg != null)
            {
                return (NBossMapPoint)BossCreate3Arg.Invoke(null, new object?[] { point, screen, runState })!;
            }
            throw new MissingMethodException(nameof(NBossMapPoint), nameof(NBossMapPoint.Create));
        }

        private static NAncientMapPoint CreateAncientMapPoint(MapPoint point, NMapScreen screen, RunState runState)
        {
            if (AncientCreate4Arg != null)
            {
                var ancient = ActAncientProp?.GetValue(runState.Act) as AncientEventModel;
                return (NAncientMapPoint)AncientCreate4Arg.Invoke(null, new object?[] { point, screen, ancient, runState })!;
            }
            if (AncientCreate3Arg != null)
            {
                return (NAncientMapPoint)AncientCreate3Arg.Invoke(null, new object?[] { point, screen, runState })!;
            }
            throw new MissingMethodException(nameof(NAncientMapPoint), nameof(NAncientMapPoint.Create));
        }

        [HarmonyPrefix]
        public static bool Prefix(NMapScreen __instance, ActMap map, bool clearDrawings)
        {
            try
            {
                // For standard 15-room acts (16 rows) and Blitz maps, let vanilla NMapScreen.SetMap handle layout natively.
                if (map.GetType().Name == "BlitzActMap" || map.GetRowCount() <= 16)
                {
                    _currentExtraOffsetY = 0f;
                    if (MapBgContainerField.GetValue(__instance) is NMapBg stdBg)
                    {
                        var existingExtras = stdBg.GetChildren().OfType<TextureRect>().Where(c => c.Name.ToString().StartsWith("MapMid_Extra_")).ToList();
                        foreach (var extra in existingExtras)
                        {
                            stdBg.RemoveChild(extra);
                            extra.QueueFree();
                        }
                    }
                    return true;
                }

                MapField.SetValue(__instance, map);
                var mapPointDict = (Dictionary<MapCoord, NMapPoint>)MapPointDictField.GetValue(__instance)!;
                var paths = (Dictionary<(MapCoord, MapCoord), IReadOnlyList<TextureRect>>)PathsField.GetValue(__instance)!;
                var points = (Control)PointsField.GetValue(__instance)!;
                var marker = (NMapMarker)MarkerField.GetValue(__instance)!;
                var runState = (RunState)RunStateField.GetValue(__instance)!;
                var mapBgContainer = MapBgContainerField.GetValue(__instance) as NMapBg;

                mapPointDict.Clear();
                paths.Clear();
                RemoveAllMapPointsAndPathsMethod.Invoke(__instance, null);
                marker.ResetMapPoint();

                if (clearDrawings)
                {
                    __instance.Drawings.ClearAllLines();
                }
                HasPlayedAnimationField.SetValue(__instance, false);

                int rowCount = map.GetRowCount();
                int columnCount = map.GetColumnCount();
                float num = (map.SecondBossMapPoint != null) ? 0.9f : 1f;

                ulong seed = GameHelper.GetRunSeed(runState.Rng) ?? 0UL;
                Rng rng = GameHelper.CreateRng(seed, $"map_jitter_{runState.CurrentActIndex}");

                float distX = 1050f / (float)columnCount;
                float distY;
                float totalHeight;
                float bossY;

                if (ToCenterAnchoredPositionMethod != null)
                {
                    // v0.113.0+ layout: account for row node heights and center-anchored container coordinates
                    var createdNodes = new List<NMapPoint>();
                    float[] rowHeights = new float[rowCount];
                    foreach (MapPoint allMapPoint in map.GetAllMapPoints())
                    {
                        NMapPoint nMapPoint = NNormalMapPoint.Create(allMapPoint, __instance, runState);
                        rowHeights[allMapPoint.coord.row] = Math.Max(rowHeights[allMapPoint.coord.row], nMapPoint.Size.Y * nMapPoint.Scale.Y);
                        createdNodes.Add(nMapPoint);
                    }

                    float nonZeroAvgH = rowHeights.Where(h => h > 0f).DefaultIfEmpty(64f).Average();
                    float stdSumH = 16f * nonZeroAvgH;
                    float stdGapY = (2325f * num - stdSumH) / 15f;
                    distY = stdGapY + nonZeroAvgH;
                    totalHeight = (rowCount - 1) * stdGapY + rowHeights.Sum();
                    float extraHeight = Math.Max(0f, totalHeight - 2325f * num);
                    bossY = -1980f * num - extraHeight;

                    Vector2 baseOffset = new Vector2(460f, 1280f);
                    foreach (NMapPoint item in createdNodes)
                    {
                        mapPointDict.Add(item.Point.coord, item);
                        points.AddChildSafely(item);
                        float yPos = stdGapY * item.Point.coord.row + rowHeights.Take(item.Point.coord.row).Sum() + item.PivotOffset.Y;
                        Vector2 layoutPos = baseOffset + item.Point.coord.col * distX * Vector2.Right + yPos * Vector2.Up - item.PivotOffset;
                        item.Position = (Vector2)ToCenterAnchoredPositionMethod.Invoke(null, new object[] { layoutPos, points.Size })!;
                        if (item is NNormalMapPoint nNormal)
                        {
                            item.Position += new Vector2(rng.NextFloat(-21f, 21f), rng.NextFloat(-25f, 25f));
                            nNormal.SetAngle(Rng.Chaotic.NextGaussianFloat(0f, 8f));
                        }
                    }
                }
                else
                {
                    // v0.111.x and earlier layout
                    const float StandardFloorSpacing = 166.0714f;
                    distY = StandardFloorSpacing * num;
                    totalHeight = (rowCount - 1) * distY;

                    DistXField?.SetValue(__instance, distX);
                    DistYField?.SetValue(__instance, distY);

                    Vector2 vector = new Vector2(-500f, 740f);
                    Vector2 vector2 = new Vector2(distX, 0f - distY);

                    foreach (MapPoint allMapPoint in map.GetAllMapPoints())
                    {
                        NNormalMapPoint nNormalMapPoint = NNormalMapPoint.Create(allMapPoint, __instance, runState);
                        nNormalMapPoint.Position = new Vector2(allMapPoint.coord.col, allMapPoint.coord.row) * vector2 + vector;
                        float x = rng.NextFloat(-21f, 21f);
                        float y = rng.NextFloat(-25f, 25f);
                        nNormalMapPoint.Position += new Vector2(x, y);
                        mapPointDict.Add(allMapPoint.coord, nNormalMapPoint);
                        points.AddChildSafely(nNormalMapPoint);
                        nNormalMapPoint.SetAngle(Rng.Chaotic.NextGaussianFloat(0f, 8f));
                    }

                    float bossSpacing = (map.SecondBossMapPoint != null) ? 430f : 395f;
                    bossY = 740f - totalHeight - bossSpacing;
                }

                var bossPointNode = CreateBossMapPoint(map.BossMapPoint, __instance, runState, isSecondBoss: false);
                bossPointNode.Position = new Vector2(-200f, bossY);
                points.AddChildSafely(bossPointNode);
                mapPointDict[map.BossMapPoint.coord] = bossPointNode;
                BossPointNodeField.SetValue(__instance, bossPointNode);

                NBossMapPoint? secondBossPointNode = null;
                if (map.SecondBossMapPoint != null)
                {
                    bossPointNode.Scale = new Vector2(0.75f, 0.75f);
                    secondBossPointNode = CreateBossMapPoint(map.SecondBossMapPoint, __instance, runState, isSecondBoss: true);
                    secondBossPointNode.Position = new Vector2(-200f, bossY - 300f * num);
                    secondBossPointNode.Scale = new Vector2(0.75f, 0.75f);
                    points.AddChildSafely(secondBossPointNode);
                    mapPointDict[map.SecondBossMapPoint.coord] = secondBossPointNode;
                    SecondBossPointNodeField.SetValue(__instance, secondBossPointNode);
                }
                else
                {
                    SecondBossPointNodeField.SetValue(__instance, null);
                }

                NMapPoint startingPointNode;
                if (map.StartingMapPoint.PointType == MapPointType.Ancient)
                {
                    startingPointNode = CreateAncientMapPoint(map.StartingMapPoint, __instance, runState);
                    startingPointNode.Position = new Vector2(-80f, (float)map.StartingMapPoint.coord.row * (0f - distY) + 720f);
                }
                else
                {
                    startingPointNode = NNormalMapPoint.Create(map.StartingMapPoint, __instance, runState);
                    startingPointNode.Position = new Vector2(-80f, (float)map.StartingMapPoint.coord.row * (0f - distY) + 800f);
                }
                points.AddChildSafely(startingPointNode);
                mapPointDict[map.StartingMapPoint.coord] = startingPointNode;
                StartingPointNodeField.SetValue(__instance, startingPointNode);

                // Adjust parchment background to match the boss position and proportional map height
                AdjustMapBackground(mapBgContainer, totalHeight, bossY);

                foreach (MapPoint allMapPoint2 in map.GetAllMapPoints())
                {
                    DrawPathsMethod.Invoke(__instance, new object[] { mapPointDict[allMapPoint2.coord], allMapPoint2 });
                }
                DrawPathsMethod.Invoke(__instance, new object[] { startingPointNode, map.StartingMapPoint });
                DrawPathsMethod.Invoke(__instance, new object[] { bossPointNode, map.BossMapPoint });

                IReadOnlyList<MapCoord> visitedMapCoords = runState.VisitedMapCoords;
                Vector2 tickTraveledScale = (Vector2)(TickTraveledScaleField.GetValue(null) ?? new Vector2(1.2f, 1.2f));
                for (int i = 0; i < visitedMapCoords.Count - 1; i++)
                {
                    if (!paths.TryGetValue((visitedMapCoords[i], visitedMapCoords[i + 1]), out IReadOnlyList<TextureRect>? value) || value == null)
                    {
                        continue;
                    }
                    foreach (TextureRect item in value)
                    {
                        item.Modulate = runState.Act.MapTraveledColor;
                        item.Scale = tickTraveledScale;
                    }
                }

                InitMapVotesMethod.Invoke(__instance, null);
                RefreshAllMapPointVotesMethod.Invoke(__instance, null);

                for (int j = 0; j < map.GetRowCount(); j++)
                {
                    IEnumerable<MapPoint> pointsInRow = map.GetPointsInRow(j);
                    List<NMapPoint> list = pointsInRow.Select(p => mapPointDict[p.coord]).ToList();
                    for (int k = 0; k < list.Count; k++)
                    {
                        list[k].FocusNeighborLeft = ((k > 0) ? list[k - 1].GetPath() : list[k].GetPath());
                        list[k].FocusNeighborRight = ((k < list.Count - 1) ? list[k + 1].GetPath() : list[k].GetPath());
                        list[k].FocusNeighborTop = list[k].GetPath();
                        list[k].FocusNeighborBottom = list[k].GetPath();
                    }
                }

                startingPointNode.FocusNeighborLeft = startingPointNode.GetPath();
                startingPointNode.FocusNeighborRight = startingPointNode.GetPath();
                startingPointNode.FocusNeighborTop = startingPointNode.GetPath();
                startingPointNode.FocusNeighborBottom = startingPointNode.GetPath();
                bossPointNode.FocusNeighborLeft = bossPointNode.GetPath();
                bossPointNode.FocusNeighborRight = bossPointNode.GetPath();
                bossPointNode.FocusNeighborBottom = bossPointNode.GetPath();

                if (secondBossPointNode != null)
                {
                    bossPointNode.FocusNeighborTop = secondBossPointNode.GetPath();
                    secondBossPointNode.FocusNeighborBottom = bossPointNode.GetPath();
                    secondBossPointNode.FocusNeighborLeft = secondBossPointNode.GetPath();
                    secondBossPointNode.FocusNeighborRight = secondBossPointNode.GetPath();
                    secondBossPointNode.FocusNeighborTop = secondBossPointNode.GetPath();
                }
                else
                {
                    bossPointNode.FocusNeighborTop = bossPointNode.GetPath();
                }

                if (__instance.IsVisible())
                {
                    RecalculateTravelabilityMethod.Invoke(__instance, null);
                    RefreshAllPointVisualsMethod.Invoke(__instance, null);
                }

                if (RunTweaksSaveManager.IsFreeMapNavigationActive())
                {
                    __instance.IsTraveling = false;
                    __instance.RefreshAllPointVisuals();
                }

                ModLogger.Verbose("MapGenerationHooks", $"SetMap completed: rowCount={rowCount}, distY={distY:F1}, totalHeight={totalHeight:F1}, maxScrollTop={GetMaxScrollTop(__instance):F1}");
                return false;
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in proportional NMapScreen.SetMap patch, falling back to original", ex);
                return true;
            }
        }

        [HarmonyPostfix]
        public static void Postfix(NMapScreen __instance)
        {
            if (RunTweaksSaveManager.IsFreeMapNavigationActive())
            {
                __instance.IsTraveling = false;
                __instance.RefreshAllPointVisuals();
            }
        }
    }

    /// <summary>
    /// Dynamically scales scroll bounce bounds to support scrolling across extended map lengths.
    /// </summary>
    [HarmonyPatch(typeof(NMapScreen), "UpdateScrollPosition")]
    public static class NMapScreenUpdateScrollPositionPatch
    {
        private static readonly FieldInfo MapContainerField = AccessTools.Field(typeof(NMapScreen), "_mapContainer");
        private static readonly FieldInfo TargetDragPosField = AccessTools.Field(typeof(NMapScreen), "_targetDragPos");
        private static readonly FieldInfo IsDraggingField = AccessTools.Field(typeof(NMapScreen), "_isDragging");
        private static readonly AccessTools.FieldRef<NMapScreen, Control>? MapContainerRef = TryCreateRef<Control>("_mapContainer");
        private static readonly AccessTools.FieldRef<NMapScreen, Vector2>? TargetDragPosRef = TryCreateRef<Vector2>("_targetDragPos");
        private static readonly AccessTools.FieldRef<NMapScreen, bool>? IsDraggingRef = TryCreateRef<bool>("_isDragging");

        private static AccessTools.FieldRef<NMapScreen, T>? TryCreateRef<T>(string name)
        {
            try { return AccessTools.FieldRefAccess<NMapScreen, T>(name); }
            catch { return null; }
        }

        [HarmonyPrefix]
        public static bool Prefix(NMapScreen __instance, double delta)
        {
            // Fast path: standard 15-floor maps don't need extended scroll bounds
            if (_currentExtraOffsetY <= 0f) return true;

            try
            {
                var mapContainer = MapContainerRef != null ? MapContainerRef(__instance) : (Control)MapContainerField.GetValue(__instance)!;
                ref Vector2 targetDragPosRef = ref (TargetDragPosRef != null ? ref TargetDragPosRef(__instance) : ref System.Runtime.CompilerServices.Unsafe.NullRef<Vector2>());
                var targetDragPos = TargetDragPosRef != null ? targetDragPosRef : (Vector2)TargetDragPosField.GetValue(__instance)!;
                bool isDragging = IsDraggingRef != null ? IsDraggingRef(__instance) : (bool)IsDraggingField.GetValue(__instance)!;

                float maxScrollTop = GetMaxScrollTop(__instance);

                if (mapContainer.Position != targetDragPos)
                {
                    float a = Mathf.Sign(mapContainer.Position.Y - targetDragPos.Y);
                    mapContainer.Position = mapContainer.Position.Lerp(targetDragPos, (float)delta * 15f);
                    float b = Mathf.Sign(mapContainer.Position.Y - targetDragPos.Y);
                    if (Math.Abs(mapContainer.Position.Y - targetDragPos.Y) < 0.5f || !Mathf.IsEqualApprox(a, b))
                    {
                        mapContainer.Position = targetDragPos;
                    }
                }

                if (!isDragging)
                {
                    if (targetDragPos.Y < -600f)
                    {
                        targetDragPos = targetDragPos.Lerp(new Vector2(0f, -600f), (float)delta * 12f);
                        if (TargetDragPosRef != null) targetDragPosRef = targetDragPos;
                        else TargetDragPosField.SetValue(__instance, targetDragPos);
                    }
                    else if (targetDragPos.Y > maxScrollTop)
                    {
                        targetDragPos = targetDragPos.Lerp(new Vector2(0f, maxScrollTop), (float)delta * 12f);
                        if (TargetDragPosRef != null) targetDragPosRef = targetDragPos;
                        else TargetDragPosField.SetValue(__instance, targetDragPos);
                    }
                }

                NGame.Instance?.RemoteCursorContainer?.ForceUpdateAllCursors();
                return false;
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in NMapScreen.UpdateScrollPosition patch", ex);
                return true;
            }
        }
    }

    /// <summary>
    /// Starts the opening Act animation from the dynamic boss height and smoothly sweeps down to floor 0.
    /// </summary>
    [HarmonyPatch(typeof(NMapScreen), "PlayStartOfActAnimation")]
    public static class NMapScreenPlayStartOfActAnimationPatch
    {
        private static readonly FieldInfo HasPlayedAnimationField = AccessTools.Field(typeof(NMapScreen), "_hasPlayedAnimation");
        private static readonly FieldInfo RunStateField = AccessTools.Field(typeof(NMapScreen), "_runState");
        private static readonly FieldInfo MapContainerField = AccessTools.Field(typeof(NMapScreen), "_mapContainer");
        private static readonly FieldInfo TargetDragPosField = AccessTools.Field(typeof(NMapScreen), "_targetDragPos");
        private static readonly FieldInfo ActAnimTweenField = AccessTools.Field(typeof(NMapScreen), "_actAnimTween");
        private static readonly FieldInfo MapAnimStartDelayField = AccessTools.Field(typeof(NMapScreen), "_mapAnimStartDelay");
        private static readonly FieldInfo MapAnimDurationField = AccessTools.Field(typeof(NMapScreen), "_mapAnimDuration");

        private static readonly MethodInfo SetInterruptableMethod = AccessTools.Method(typeof(NMapScreen), "SetInterruptable");
        private static readonly MethodInfo InitMapPromptMethod = AccessTools.Method(typeof(NMapScreen), "InitMapPrompt");

        [HarmonyPrefix]
        public static bool Prefix(NMapScreen __instance)
        {
            try
            {
                bool hasPlayed = (bool)(HasPlayedAnimationField.GetValue(__instance) ?? false);
                if (hasPlayed)
                {
                    ModLogger.Debug("Tried to play start of act animation twice! Ignoring second try");
                    return false;
                }

                HasPlayedAnimationField.SetValue(__instance, true);
                var runState = RunStateField.GetValue(__instance) as RunState;
                if (runState != null)
                {
                    NActBanner? child = NActBanner.Create(runState.Act, runState.CurrentActIndex);
                    if (child != null)
                    {
                        NRun.Instance?.GlobalUi.MapScreen.AddChildSafely(child);
                    }
                }

                TaskHelper.RunSafely(CustomStartOfActAnim(__instance));
                return false;
            }
            catch (Exception ex)
            {
                ModLogger.Error("Error in PlayStartOfActAnimation prefix", ex);
                return true;
            }
        }

        private static async Task<bool> AwaitTweenFinishedAsync(Tween tween, Node owner)
        {
            var method = typeof(TweenHelper).GetMethod(nameof(TweenHelper.AwaitFinished), BindingFlags.Public | BindingFlags.Static);
            if (method == null) return true;

            var parameters = method.GetParameters();
            object?[] args = parameters.Length switch
            {
                2 => new object?[] { tween, owner },
                3 => new object?[] { tween, owner, default(System.Threading.CancellationToken) },
                _ => Array.Empty<object?>()
            };

            if (args.Length == 0 || method.Invoke(null, args) is not Task task)
                return true;

            await task;
            var resultProp = task.GetType().GetProperty("Result", BindingFlags.Public | BindingFlags.Instance);
            object? res = resultProp?.GetValue(task);
            if (res is bool b) return b;
            return res != null && string.Equals(res.ToString(), "Finished", StringComparison.Ordinal);
        }

        private static async Task CustomStartOfActAnim(NMapScreen instance)
        {
            var mapContainer = (Control)MapContainerField.GetValue(instance)!;
            float maxScrollTop = GetMaxScrollTop(instance);
            mapContainer.Position = new Vector2(0f, maxScrollTop);

            var existingTween = ActAnimTweenField.GetValue(instance) as Tween;
            existingTween?.Kill();

            var tween = instance.CreateTween().SetParallel();
            ActAnimTweenField.SetValue(instance, tween);

            double startDelay = (double)MapAnimStartDelayField.GetValue(instance)!;
            double duration = (double)MapAnimDurationField.GetValue(instance)!;

            // Scale duration proportionally for long maps so the camera pan remains smooth
            if (maxScrollTop > 1800f)
            {
                duration *= Math.Min(2.2, 1.0 + (maxScrollTop - 1800f) / 3200f);
            }

            tween.TweenInterval(startDelay);
            tween.Chain();
            Vector2 targetDragPos = new Vector2(0f, -600f);
            tween.TweenProperty(mapContainer, "position:y", -600f, duration).SetEase(Tween.EaseType.InOut).SetTrans(Tween.TransitionType.Expo);
            tween.TweenCallback(Callable.From(() => SetInterruptableMethod.Invoke(instance, null))).SetDelay(duration * 0.25);
            TargetDragPosField.SetValue(instance, targetDragPos);

            if (await AwaitTweenFinishedAsync(tween, instance))
            {
                ActAnimTweenField.SetValue(instance, null);
                InitMapPromptMethod.Invoke(instance, null);
            }
        }
    }

}
