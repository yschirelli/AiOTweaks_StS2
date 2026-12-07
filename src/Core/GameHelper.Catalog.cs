using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using Godot;
using AIOTweaks.Core.Logging;
using MegaCrit.Sts2.Core.DevConsole;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Debug;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;

using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.HoverTips;
using AIOTweaks.Core.Config;

namespace AIOTweaks.Core;

public static partial class GameHelper
{
    private static List<string>? _cachedRelicIds;
    private static List<string>? _cachedCardIds;
    private static List<string>? _cachedPotionIds;
    private static List<string>? _cachedEventIds;


    public static List<string> GetAllRelicIds(bool forceRefresh = false)
    {
        if (!forceRefresh && _cachedRelicIds != null && _cachedRelicIds.Count > 0)
        {
            ModLogger.Verbose("GameHelper", $"GetAllRelicIds: returning {_cachedRelicIds.Count} cached relic IDs.");
            return _cachedRelicIds;
        }

        ModLogger.Verbose("GameHelper", "GetAllRelicIds: scanning ModelDb and assemblies for relics...");
        var results = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            if (ModelDb.AllRelics != null)
            {
                foreach (var relic in ModelDb.AllRelics)
                {
                    if (relic != null && relic.GetType().Namespace?.Contains("Mocks") != true)
                    {
                        results.Add(relic.GetType().Name);
                    }
                }
                ModLogger.Verbose("GameHelper", $"Discovered {results.Count} relics from ModelDb.AllRelics.");
            }
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"ModelDb relic scan notice: {ex.Message}");
        }

        try
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            foreach (var asm in assemblies)
            {
                Type[] types;
                try
                {
                    types = asm.GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    types = ex.Types.Where(t => t != null).ToArray()!;
                }

                foreach (var t in types)
                {
                    if (t != null && !t.IsAbstract && typeof(RelicModel).IsAssignableFrom(t))
                    {
                        if (t.Namespace?.Contains("Mocks") != true)
                        {
                            results.Add(t.Name);
                        }
                    }
                }
            }
            ModLogger.Verbose("GameHelper", $"Assembly scan total unique relics: {results.Count}");
        }
        catch (Exception ex)
        {
            ModLogger.Error("Failed to scan assemblies for RelicModel types.", ex);
        }

        _cachedRelicIds = results.OrderBy(x => x).ToList();
        return _cachedRelicIds;
    }

    public static List<string> GetAllCardIds(bool forceRefresh = false)
    {
        if (!forceRefresh && _cachedCardIds != null && _cachedCardIds.Count > 0)
        {
            ModLogger.Verbose("GameHelper", $"GetAllCardIds: returning {_cachedCardIds.Count} cached card IDs.");
            return _cachedCardIds;
        }

        ModLogger.Verbose("GameHelper", "GetAllCardIds: scanning ModelDb and assemblies for cards...");
        var results = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            if (ModelDb.AllCards != null)
            {
                foreach (var card in ModelDb.AllCards)
                {
                    if (card != null && card.GetType().Namespace?.Contains("Mocks") != true)
                    {
                        results.Add(card.GetType().Name);
                    }
                }
                ModLogger.Verbose("GameHelper", $"Discovered {results.Count} cards from ModelDb.AllCards.");
            }
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"ModelDb card scan notice: {ex.Message}");
        }

        try
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            foreach (var asm in assemblies)
            {
                Type[] types;
                try
                {
                    types = asm.GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    types = ex.Types.Where(t => t != null).ToArray()!;
                }

                foreach (var t in types)
                {
                    if (t != null && !t.IsAbstract && typeof(CardModel).IsAssignableFrom(t))
                    {
                        if (t.Namespace?.Contains("Mocks") != true)
                        {
                            results.Add(t.Name);
                        }
                    }
                }
            }
            ModLogger.Verbose("GameHelper", $"Assembly scan total unique cards: {results.Count}");
        }
        catch (Exception ex)
        {
            ModLogger.Error("Failed to scan assemblies for CardModel types.", ex);
        }

        _cachedCardIds = results.OrderBy(x => x).ToList();
        return _cachedCardIds;
    }

    public static Dictionary<string, string> GetCardPoolMapping()
    {
        ModLogger.Verbose("GameHelper", "Building card pool mapping from ModelDb.AllCards...");
        var mapping = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (ModelDb.AllCards != null)
            {
                foreach (var card in ModelDb.AllCards)
                {
                    if (card == null) continue;
                    string cardId = card.GetType().Name;
                    string poolId = card.Pool?.Id.ToString() ?? "";
                    if (!string.IsNullOrEmpty(poolId))
                    {
                        mapping[cardId] = poolId;
                    }
                }
            }
            ModLogger.Verbose("GameHelper", $"Mapped {mapping.Count} cards to character card pools.");
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetCardPoolMapping error: {ex.Message}");
        }
        return mapping;
    }

    public static List<(string Id, string DisplayName)> GetAvailableCharacterCardPools()
    {
        ModLogger.Verbose("GameHelper", "Retrieving available character card pools...");
        var result = new List<(string Id, string DisplayName)>();
        try
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (ModelDb.AllCharacters != null)
            {
                foreach (var ch in ModelDb.AllCharacters)
                {
                    if (ch?.CardPool != null)
                    {
                        string poolId = ch.CardPool.Id.ToString();
                        if (seen.Add(poolId))
                        {
                            string charName = ch.Title.GetFormattedText();
                            string displayName = !string.IsNullOrWhiteSpace(charName) ? charName : (!string.IsNullOrWhiteSpace(ch.CardPool.Title) ? ch.CardPool.Title : poolId);
                            result.Add((poolId, displayName));
                        }
                    }
                }
            }

            if (ModelDb.AllCardPools != null)
            {
                foreach (var pool in ModelDb.AllCardPools)
                {
                    if (pool == null) continue;
                    string poolId = pool.Id.ToString();
                    if (seen.Add(poolId))
                    {
                        string name = !string.IsNullOrWhiteSpace(pool.Title) ? pool.Title : pool.GetType().Name.Replace("CardPool", "");
                        result.Add((poolId, name));
                    }
                }
            }

            ModLogger.Verbose("GameHelper", $"Found {result.Count} unique character card pools.");
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetAvailableCharacterCardPools error: {ex.Message}");
        }

        return result;
    }

    public static string? GetCurrentPlayerCharacterPoolId()
    {
        try
        {
            var player = GetActivePlayer();
            if (player?.Character?.CardPool != null)
            {
                string poolId = player.Character.CardPool.Id.ToString();
                ModLogger.Verbose("GameHelper", $"GetCurrentPlayerCharacterPoolId: resolved '{poolId}'");
                return poolId;
            }
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetCurrentPlayerCharacterPoolId error: {ex.Message}");
        }
        return null;
    }

    private static List<PotionInfo>? _cachedPotionInfos;
    private static List<PowerInfo>? _cachedPowerInfos;

    public sealed class PotionInfo
    {
        public string Id { get; }
        public string Title { get; }
        public string Description { get; }
        public PotionRarity Rarity { get; }
        public PotionUsage Usage { get; }
        public TargetType TargetType { get; }
        public string TypeName { get; }
        public PotionModel? CanonicalInstance { get; }

        public PotionInfo(string id, string title, string description, PotionRarity rarity, PotionUsage usage, TargetType targetType, string typeName, PotionModel? canonicalInstance)
        {
            Id = id;
            Title = title;
            Description = description;
            Rarity = rarity;
            Usage = usage;
            TargetType = targetType;
            TypeName = typeName;
            CanonicalInstance = canonicalInstance;
        }
    }

    public static List<PotionInfo> GetAllPotionInfos(bool forceRefresh = false)
    {
        if (!forceRefresh && _cachedPotionInfos != null && _cachedPotionInfos.Count > 0)
        {
            return _cachedPotionInfos;
        }

        ModLogger.Verbose("GameHelper", "GetAllPotionInfos: scanning ModelDb and assemblies for potions...");
        var dict = new Dictionary<string, PotionInfo>(StringComparer.OrdinalIgnoreCase);

        try
        {
            if (ModelDb.AllPotions != null)
            {
                foreach (var potion in ModelDb.AllPotions)
                {
                    if (potion == null) continue;
                    string typeName = potion.GetType().Name;
                    string entryId = potion.Id.Entry ?? ConvertPascalToScreamingSnake(typeName);
                    string rawTitle = potion.Title?.GetFormattedText() ?? "";
                    string title = !string.IsNullOrWhiteSpace(rawTitle) ? CleanBbCode(rawTitle) : FormatPascalOrSnakeToWords(typeName);
                    string desc = GetPotionDescription(potion);

                    dict[typeName] = new PotionInfo(entryId, title, desc, potion.Rarity, potion.Usage, potion.TargetType, typeName, potion);
                }
                ModLogger.Verbose("GameHelper", $"Discovered {dict.Count} potions from ModelDb.AllPotions.");
            }
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"ModelDb potion scan notice: {ex.Message}");
        }

        try
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            foreach (var asm in assemblies)
            {
                Type[] types;
                try
                {
                    types = asm.GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    types = ex.Types.Where(t => t != null).ToArray()!;
                }

                foreach (var t in types)
                {
                    if (t != null && !t.IsAbstract && typeof(PotionModel).IsAssignableFrom(t))
                    {
                        if (!dict.ContainsKey(t.Name))
                        {
                            PotionModel? instance = null;
                            try { instance = ModelDb.AllPotions?.FirstOrDefault(p => p != null && p.GetType() == t); } catch { }
                            if (instance == null)
                            {
                                try { instance = Activator.CreateInstance(t) as PotionModel; } catch { }
                            }
                            string entryId = instance?.Id.Entry ?? ConvertPascalToScreamingSnake(t.Name);
                            string rawTitle = instance?.Title?.GetFormattedText() ?? "";
                            string title = !string.IsNullOrWhiteSpace(rawTitle) ? CleanBbCode(rawTitle) : FormatPascalOrSnakeToWords(t.Name);
                            string desc = instance != null ? GetPotionDescription(instance) : "";
                            PotionRarity rarity = instance?.Rarity ?? PotionRarity.Common;
                            PotionUsage usage = instance?.Usage ?? PotionUsage.CombatOnly;
                            TargetType targetType = instance?.TargetType ?? TargetType.None;

                            dict[t.Name] = new PotionInfo(entryId, title, desc, rarity, usage, targetType, t.Name, instance);
                        }
                    }
                }
            }
            ModLogger.Verbose("GameHelper", $"Total unique potion infos found: {dict.Count}");
        }
        catch (Exception ex)
        {
            ModLogger.Error("Failed to scan assemblies for PotionModel types.", ex);
        }

        _cachedPotionInfos = dict.Values.OrderBy(x => x.Title).ToList();
        _cachedPotionIds = _cachedPotionInfos.Select(p => p.TypeName).ToList();
        return _cachedPotionInfos;
    }

    public static List<string> GetAllPotionIds(bool forceRefresh = false)
    {
        if (!forceRefresh && _cachedPotionIds != null && _cachedPotionIds.Count > 0)
        {
            return _cachedPotionIds;
        }
        GetAllPotionInfos(forceRefresh);
        return _cachedPotionIds ?? new List<string>();
    }

    public static PotionModel? FindCanonicalPotionModel(string idOrName)
    {
        if (string.IsNullOrWhiteSpace(idOrName)) return null;

        var infos = GetAllPotionInfos();
        var match = infos.FirstOrDefault(p => 
            p.TypeName.Equals(idOrName, StringComparison.OrdinalIgnoreCase) ||
            p.Id.Equals(idOrName, StringComparison.OrdinalIgnoreCase) ||
            p.Title.Equals(idOrName, StringComparison.OrdinalIgnoreCase));

        if (match?.CanonicalInstance != null) return match.CanonicalInstance;

        try
        {
            if (ModelDb.AllPotions != null)
            {
                var fromDb = ModelDb.AllPotions.FirstOrDefault(p => 
                    p != null && (
                        p.GetType().Name.Equals(idOrName, StringComparison.OrdinalIgnoreCase) ||
                        p.Id.Entry.Equals(idOrName, StringComparison.OrdinalIgnoreCase) ||
                        p.Title.GetFormattedText().Equals(idOrName, StringComparison.OrdinalIgnoreCase)));
                if (fromDb != null) return fromDb;
            }
        }
        catch { }

        try
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var type = asm.GetType(idOrName, false, true) ?? 
                           asm.GetType($"MegaCrit.Sts2.Core.Models.Potions.{idOrName}", false, true);
                if (type != null && typeof(PotionModel).IsAssignableFrom(type) && !type.IsAbstract)
                {
                    return Activator.CreateInstance(type) as PotionModel;
                }
            }
        }
        catch { }

        return null;
    }

    public static string GetPotionDescription(PotionModel? potion)
    {
        if (potion == null) return "";
        try
        {
            string desc = "";
            try { desc = potion.DynamicDescription?.GetFormattedText() ?? ""; } catch { }
            if (string.IsNullOrWhiteSpace(desc) && potion.CanonicalInstance != null && potion.CanonicalInstance != potion)
            {
                try { desc = potion.CanonicalInstance.DynamicDescription?.GetFormattedText() ?? ""; } catch { }
            }

            // Fallback: if DynamicDescription threw or left raw placeholders, construct from LocString
            if (string.IsNullOrWhiteSpace(desc) || desc.Contains('{') || desc.Contains("starIcons"))
            {
                try
                {
                    string entryId = potion.Id.Entry ?? ConvertPascalToScreamingSnake(potion.GetType().Name);
                    var loc = new MegaCrit.Sts2.Core.Localization.LocString("potions", entryId + ".description");
                    try { potion.DynamicVars?.AddTo(loc); } catch { }
                    try { loc.Add("energyPrefix", "colorless"); } catch { }
                    try { loc.Add("singleStarIcon", "[img=18x18]res://images/packed/sprite_fonts/star_icon.png[/img]"); } catch { }
                    string fmt = loc.GetFormattedText();
                    if (!string.IsNullOrWhiteSpace(fmt)) desc = fmt;
                }
                catch { }
            }

            // Resolve any remaining dynamic variables from potion's DynamicVars/CanonicalVars
            desc = ResolveDynamicVariables(desc, potion);

            return desc.Trim();
        }
        catch
        {
            return "";
        }
    }

    public static string GetPotionFullTooltip(PotionModel? potion)
    {
        if (potion == null) return "";
        try
        {
            string rawTitle = potion.Title?.GetFormattedText() ?? "";
            string title = !string.IsNullOrWhiteSpace(rawTitle) 
                ? rawTitle 
                : FormatPascalOrSnakeToWords(potion.GetType().Name);
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"[b]{title}[/b]");
            sb.AppendLine($"[color=#99AAB5]{potion.Rarity} • {FormatPascalOrSnakeToWords(potion.Usage.ToString())}[/color]");

            string desc = GetPotionDescription(potion);
            if (!string.IsNullOrWhiteSpace(desc))
            {
                sb.AppendLine();
                sb.AppendLine(desc);
            }

            try
            {
                var hoverTips = potion.HoverTips;
                if (hoverTips != null)
                {
                    foreach (var tip in hoverTips)
                    {
                        if (tip is HoverTip ht)
                        {
                            string tipTitle = (ht.Title ?? "").Trim();
                            string tipDesc = (ht.Description ?? "").Trim();
                            if (!string.IsNullOrWhiteSpace(tipTitle) && !string.IsNullOrWhiteSpace(tipDesc) &&
                                !tipTitle.Equals(title, StringComparison.OrdinalIgnoreCase))
                            {
                                sb.AppendLine();
                                sb.AppendLine($"[color=#EFC851][b][{tipTitle}][/b][/color]");
                                sb.AppendLine(tipDesc);
                            }
                        }
                    }
                }
            }
            catch { }

            return sb.ToString().TrimEnd();
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetPotionFullTooltip error: {ex.Message}");
            return potion.GetType().Name;
        }
    }

    public static Texture2D? GetPotionIcon(PotionModel? potion)
    {
        if (potion == null) return null;
        try
        {
            if (potion.Image != null) return potion.Image;
            if (potion.Outline != null) return potion.Outline;

            if (!string.IsNullOrEmpty(potion.ImagePath))
            {
                try { var t = GD.Load<Texture2D>(potion.ImagePath); if (t != null) return t; } catch { }
            }
        }
        catch { }
        return null;
    }

    public static Color GetPotionRarityColor(PotionRarity rarity)
    {
        return rarity switch
        {
            PotionRarity.Common => new Color(0.85f, 0.85f, 0.9f),
            PotionRarity.Uncommon => new Color(0.35f, 0.75f, 1f),
            PotionRarity.Rare => new Color(1f, 0.85f, 0.25f),
            _ => new Color(0.85f, 0.55f, 1f)
        };
    }

    public static int GetPlayerMaxPotionSlots()
    {
        try
        {
            var player = GetActivePlayer();
            if (player != null)
            {
                return player.MaxPotionCount;
            }
        }
        catch { }

        return ConfigManager.Current.PreRunTweaks.PotionSlots;
    }

    public static void SetPlayerMaxPotionSlots(int slots)
    {
        slots = Math.Clamp(slots, 1, 10);
        ConfigManager.Current.PreRunTweaks.PotionSlots = slots;
        if (AIOTweaks.Hooks.RunTweaksSaveManager.ActiveSnapshot?.PreRunTweaks != null)
        {
            AIOTweaks.Hooks.RunTweaksSaveManager.ActiveSnapshot.PreRunTweaks.PotionSlots = slots;
            AIOTweaks.Hooks.RunTweaksSaveManager.SaveActiveSnapshot();
        }

        try
        {
            var player = GetActivePlayer();
            if (player != null)
            {
                int oldSlots = player.MaxPotionCount;
                var method = typeof(Player).GetMethod("SetMaxPotionCountInternal", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (method != null)
                {
                    method.Invoke(player, new object[] { slots });
                }
                else
                {
                    int diff = slots - oldSlots;
                    if (diff > 0) player.AddToMaxPotionCount(diff);
                    else if (diff < 0) player.SubtractFromMaxPotionCount(-diff);
                }
                ModLogger.Info($"GameHelper: Set player MaxPotionCount to {slots} (was {oldSlots}).");
            }

            var topBar = MegaCrit.Sts2.Core.Nodes.NRun.Instance?.GlobalUi?.TopBar;
            if (topBar != null && GodotObject.IsInstanceValid(topBar))
            {
                AIOTweaks.Hooks.RelicHooks.AdjustTopBarLayout(topBar, slots);
                if (topBar.PotionContainer != null && GodotObject.IsInstanceValid(topBar.PotionContainer))
                {
                    var growMethod = typeof(MegaCrit.Sts2.Core.Nodes.Potions.NPotionContainer).GetMethod("GrowPotionHolders", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    growMethod?.Invoke(topBar.PotionContainer, new object[] { slots });
                }
            }
        }
        catch (Exception ex)
        {
            ModLogger.Error($"SetPlayerMaxPotionSlots failed for {slots}", ex);
        }
    }

    public static IReadOnlyList<PotionModel?>? GetActivePlayerPotionSlots()
    {
        try
        {
            var player = GetActivePlayer();
            if (player != null)
            {
                return player.PotionSlots;
            }
        }
        catch { }
        return null;
    }

    public sealed class PowerInfo
    {
        public string Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public string TypeName { get; }
        public PowerType Type { get; }
        public PowerStackType StackType { get; }
        public PowerModel? CanonicalInstance { get; }

        public PowerInfo(string id, string displayName, string description, string typeName, PowerType type, PowerStackType stackType, PowerModel? canonicalInstance)
        {
            Id = id;
            DisplayName = displayName;
            Description = description;
            TypeName = typeName;
            Type = type;
            StackType = stackType;
            CanonicalInstance = canonicalInstance;
        }
    }

    public static List<PowerInfo> GetAllPowerInfos(bool forceRefresh = false)
    {
        if (!forceRefresh && _cachedPowerInfos != null && _cachedPowerInfos.Count > 0)
        {
            return _cachedPowerInfos;
        }

        ModLogger.Verbose("GameHelper", "GetAllPowerInfos: scanning ModelDb and assemblies for powers/statuses...");
        var dict = new Dictionary<string, PowerInfo>(StringComparer.OrdinalIgnoreCase);

        try
        {
            if (ModelDb.AllPowers != null)
            {
                foreach (var power in ModelDb.AllPowers)
                {
                    if (power == null) continue;
                    string typeName = power.GetType().Name;
                    string entryId = power.Id.Entry ?? ConvertPascalToScreamingSnake(typeName);
                    string rawTitle = power.Title?.GetFormattedText() ?? "";
                    string title = !string.IsNullOrWhiteSpace(rawTitle) ? CleanBbCode(rawTitle) : FormatPascalOrSnakeToWords(typeName);
                    string desc = GetPowerDescription(power);

                    dict[typeName] = new PowerInfo(entryId, title, desc, typeName, power.Type, power.StackType, power);
                }
                ModLogger.Verbose("GameHelper", $"Discovered {dict.Count} powers from ModelDb.AllPowers.");
            }
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"ModelDb power scan notice: {ex.Message}");
        }

        try
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            foreach (var asm in assemblies)
            {
                Type[] types;
                try
                {
                    types = asm.GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    types = ex.Types.Where(t => t != null).ToArray()!;
                }

                foreach (var t in types)
                {
                    if (t != null && !t.IsAbstract && typeof(PowerModel).IsAssignableFrom(t))
                    {
                        if (!dict.ContainsKey(t.Name))
                        {
                            PowerModel? instance = null;
                            try { instance = Activator.CreateInstance(t) as PowerModel; } catch { }
                            string entryId = instance?.Id.Entry ?? ConvertPascalToScreamingSnake(t.Name);
                            string rawTitle = instance?.Title?.GetFormattedText() ?? "";
                            string title = !string.IsNullOrWhiteSpace(rawTitle) ? CleanBbCode(rawTitle) : FormatPascalOrSnakeToWords(t.Name);
                            string desc = instance != null ? GetPowerDescription(instance) : "";
                            PowerType powerType = instance?.Type ?? PowerType.Buff;
                            PowerStackType stackType = instance?.StackType ?? PowerStackType.Counter;

                            dict[t.Name] = new PowerInfo(entryId, title, desc, t.Name, powerType, stackType, instance);
                        }
                    }
                }
            }
            ModLogger.Verbose("GameHelper", $"Total unique power infos found: {dict.Count}");
        }
        catch (Exception ex)
        {
            ModLogger.Error("Failed to scan assemblies for PowerModel types.", ex);
        }

        _cachedPowerInfos = dict.Values.OrderBy(x => x.DisplayName).ToList();
        return _cachedPowerInfos;
    }

    public static PowerModel? FindCanonicalPowerModel(string idOrName)
    {
        if (string.IsNullOrWhiteSpace(idOrName)) return null;

        var infos = GetAllPowerInfos();
        var match = infos.FirstOrDefault(p => 
            p.TypeName.Equals(idOrName, StringComparison.OrdinalIgnoreCase) ||
            p.Id.Equals(idOrName, StringComparison.OrdinalIgnoreCase) ||
            p.DisplayName.Equals(idOrName, StringComparison.OrdinalIgnoreCase));

        if (match?.CanonicalInstance != null) return match.CanonicalInstance;

        try
        {
            if (ModelDb.AllPowers != null)
            {
                var fromDb = ModelDb.AllPowers.FirstOrDefault(p => 
                    p != null && (
                        p.GetType().Name.Equals(idOrName, StringComparison.OrdinalIgnoreCase) ||
                        p.Id.Entry.Equals(idOrName, StringComparison.OrdinalIgnoreCase) ||
                        p.Title.GetFormattedText().Equals(idOrName, StringComparison.OrdinalIgnoreCase)));
                if (fromDb != null) return fromDb;
            }
        }
        catch { }

        try
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var type = asm.GetType(idOrName, false, true) ?? 
                           asm.GetType($"MegaCrit.Sts2.Core.Models.Powers.{idOrName}", false, true);
                if (type != null && typeof(PowerModel).IsAssignableFrom(type) && !type.IsAbstract)
                {
                    return Activator.CreateInstance(type) as PowerModel;
                }
            }
        }
        catch { }

        return null;
    }

    public static string GetPowerDescription(PowerModel? power)
    {
        if (power == null) return "";
        try
        {
            string desc = "";
            try { desc = power.SmartDescription?.GetFormattedText() ?? ""; } catch { }
            if (string.IsNullOrWhiteSpace(desc))
            {
                try { desc = power.Description?.GetFormattedText() ?? ""; } catch { }
            }
            desc = ResolveDynamicVariables(desc, power);
            return desc.Trim();
        }
        catch
        {
            return "";
        }
    }

    public static string GetPowerFullTooltip(PowerModel? power)
    {
        if (power == null) return "";
        try
        {
            string rawTitle = power.Title?.GetFormattedText() ?? "";
            string title = !string.IsNullOrWhiteSpace(rawTitle) 
                ? rawTitle 
                : FormatPascalOrSnakeToWords(power.GetType().Name);
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"[b]{title}[/b]");
            sb.AppendLine($"[color=#99AAB5]{power.Type}[/color]");

            string desc = GetPowerDescription(power);
            if (!string.IsNullOrWhiteSpace(desc))
            {
                sb.AppendLine();
                sb.AppendLine(desc);
            }

            try
            {
                var hoverTips = power.HoverTips;
                if (hoverTips != null)
                {
                    foreach (var tip in hoverTips)
                    {
                        if (tip is HoverTip ht)
                        {
                            string tipTitle = (ht.Title ?? "").Trim();
                            string tipDesc = (ht.Description ?? "").Trim();
                            if (!string.IsNullOrWhiteSpace(tipTitle) && !string.IsNullOrWhiteSpace(tipDesc) &&
                                !tipTitle.Equals(title, StringComparison.OrdinalIgnoreCase))
                            {
                                sb.AppendLine();
                                sb.AppendLine($"[color=#EFC851][b][{tipTitle}][/b][/color]");
                                sb.AppendLine(tipDesc);
                            }
                        }
                    }
                }
            }
            catch { }

            return sb.ToString().TrimEnd();
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetPowerFullTooltip error: {ex.Message}");
            return power.GetType().Name;
        }
    }

    public static Texture2D? GetPowerIcon(PowerModel? power)
    {
        if (power == null) return null;
        try
        {
            if (power.Icon != null) return power.Icon;
            if (power.BigIcon != null) return power.BigIcon;

            if (!string.IsNullOrEmpty(power.IconPath))
            {
                try { var t = GD.Load<Texture2D>(power.IconPath); if (t != null) return t; } catch { }
            }
            if (!string.IsNullOrEmpty(power.PackedIconPath))
            {
                try { var t = GD.Load<Texture2D>(power.PackedIconPath); if (t != null) return t; } catch { }
            }
            if (!string.IsNullOrEmpty(power.ResolvedBigIconPath))
            {
                try { var t = GD.Load<Texture2D>(power.ResolvedBigIconPath); if (t != null) return t; } catch { }
            }
        }
        catch { }
        return null;
    }

    public static Color GetPowerTypeColor(PowerType type)
    {
        return type switch
        {
            PowerType.Buff => new Color(0.4f, 0.95f, 0.55f),
            PowerType.Debuff => new Color(1f, 0.45f, 0.45f),
            _ => new Color(0.85f, 0.85f, 0.85f)
        };
    }

    public static IReadOnlyList<PowerModel> GetCreatureActivePowers(Creature? creature)
    {
        if (creature == null) return Array.Empty<PowerModel>();
        try
        {
            return creature.Powers ?? (IReadOnlyList<PowerModel>)Array.Empty<PowerModel>();
        }
        catch
        {
            return Array.Empty<PowerModel>();
        }
    }

    public sealed class EventInfo
    {
        public string Id { get; }
        public string DisplayName { get; }
        public string TypeName { get; }
        public bool IsAncient { get; }

        public EventInfo(string id, string displayName, string typeName, bool isAncient)
        {
            Id = id;
            DisplayName = displayName;
            TypeName = typeName;
            IsAncient = isAncient;
        }
    }

    private static List<EventInfo>? _cachedEventInfos;

    public static List<EventInfo> GetAllEventInfos(bool forceRefresh = false)
    {
        if (!forceRefresh && _cachedEventInfos != null && _cachedEventInfos.Count > 0)
        {
            return _cachedEventInfos;
        }

        ModLogger.Verbose("GameHelper", "GetAllEventInfos: scanning ModelDb and assemblies for events & ancients...");
        var dict = new Dictionary<string, EventInfo>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var allEvents = (ModelDb.AllEvents ?? Enumerable.Empty<EventModel>())
                .Concat(ModelDb.AllAncients ?? Enumerable.Empty<AncientEventModel>());

            foreach (var ev in allEvents)
            {
                if (ev == null) continue;
                string typeName = ev.GetType().Name;
                string entryId = ev.Id.Entry ?? ConvertPascalToScreamingSnake(typeName);
                bool isAncient = typeof(AncientEventModel).IsAssignableFrom(ev.GetType());
                string title = ev.Title?.GetFormattedText() ?? "";
                string displayName = !string.IsNullOrWhiteSpace(title) ? title : FormatPascalOrSnakeToWords(typeName);

                dict[entryId] = new EventInfo(entryId, displayName, typeName, isAncient);
            }
            ModLogger.Verbose("GameHelper", $"Discovered {dict.Count} events from ModelDb.");
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"ModelDb event discovery error: {ex.Message}");
        }

        try
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            foreach (var asm in assemblies)
            {
                Type[] types;
                try
                {
                    types = asm.GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    types = ex.Types.Where(t => t != null).ToArray()!;
                }

                foreach (var t in types)
                {
                    if (t != null && !t.IsAbstract && typeof(EventModel).IsAssignableFrom(t))
                    {
                        string typeName = t.Name;
                        bool isAncient = typeof(AncientEventModel).IsAssignableFrom(t);
                        string entryId = ModelDb.GetEntry(t) ?? ConvertPascalToScreamingSnake(typeName);
                        if (!dict.ContainsKey(entryId))
                        {
                            string displayName = FormatPascalOrSnakeToWords(typeName);
                            dict[entryId] = new EventInfo(entryId, displayName, typeName, isAncient);
                        }
                    }
                }
            }
            ModLogger.Verbose("GameHelper", $"Total unique events after assembly scan: {dict.Count}");
        }
        catch (Exception ex)
        {
            ModLogger.Error("Failed to scan assemblies for EventModel types.", ex);
        }

        _cachedEventInfos = dict.Values.OrderBy(e => e.DisplayName).ToList();
        _cachedEventIds = _cachedEventInfos.Select(e => e.Id).ToList();
        return _cachedEventInfos;
    }

    public static List<string> GetAllEventIds(bool forceRefresh = false)
    {
        var infos = GetAllEventInfos(forceRefresh);
        return infos.Select(e => e.Id).ToList();
    }

    public static EventModel? GetEventModel(string idOrName)
    {
        if (string.IsNullOrWhiteSpace(idOrName)) return null;

        string clean = idOrName.Trim();
        string upper = clean.ToUpperInvariant();
        ModLogger.Verbose("GameHelper", $"GetEventModel: searching for event '{idOrName}' (clean: '{clean}', upper: '{upper}')");

        try
        {
            var eventId = new ModelId("EVENT", upper);
            var found = ModelDb.GetByIdOrNull<EventModel>(eventId) ?? (EventModel?)ModelDb.GetByIdOrNull<AncientEventModel>(eventId);
            if (found != null)
            {
                ModLogger.Verbose("GameHelper", $"Found event model via ModelDb.GetByIdOrNull: {found.GetType().Name}");
                return found;
            }
        }
        catch { }

        try
        {
            var allEvents = (ModelDb.AllEvents ?? Enumerable.Empty<EventModel>())
                .Concat(ModelDb.AllAncients ?? Enumerable.Empty<AncientEventModel>());

            foreach (var ev in allEvents)
            {
                if (ev == null) continue;
                if (ev.Id.Entry.Equals(upper, StringComparison.OrdinalIgnoreCase) ||
                    ev.GetType().Name.Equals(clean, StringComparison.OrdinalIgnoreCase) ||
                    ev.GetType().Name.Replace("Event", "").Equals(clean, StringComparison.OrdinalIgnoreCase))
                {
                    ModLogger.Verbose("GameHelper", $"Found event model via ModelDb iteration: {ev.GetType().Name}");
                    return ev;
                }
            }
        }
        catch { }

        try
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            foreach (var asm in assemblies)
            {
                var type = asm.GetType($"MegaCrit.Sts2.Core.Models.Events.{clean}") ??
                           asm.GetType($"MegaCrit.Sts2.Core.Models.Events.Mocks.{clean}") ??
                           asm.GetTypes().FirstOrDefault(t => typeof(EventModel).IsAssignableFrom(t) && !t.IsAbstract &&
                               (t.Name.Equals(clean, StringComparison.OrdinalIgnoreCase) || (ModelDb.GetEntry(t) ?? "").Equals(upper, StringComparison.OrdinalIgnoreCase)));

                if (type != null)
                {
                    var instance = Activator.CreateInstance(type) as EventModel;
                    ModLogger.Verbose("GameHelper", $"Found and instantiated event model via assembly scan: {type.Name}");
                    return instance;
                }
            }
        }
        catch { }

        ModLogger.Verbose("GameHelper", $"GetEventModel: event '{idOrName}' could not be resolved.");
        return null;
    }

    public static string NormalizeEventId(string idOrName)
    {
        if (string.IsNullOrWhiteSpace(idOrName)) return "";
        var info = GetAllEventInfos().FirstOrDefault(e => e.Id.Equals(idOrName, StringComparison.OrdinalIgnoreCase) || 
                                                          e.TypeName.Equals(idOrName, StringComparison.OrdinalIgnoreCase) || 
                                                          e.DisplayName.Equals(idOrName, StringComparison.OrdinalIgnoreCase));
        string norm = info?.Id ?? ConvertPascalToScreamingSnake(idOrName);
        ModLogger.Verbose("GameHelper", $"NormalizeEventId: '{idOrName}' -> '{norm}'");
        return norm;
    }

    public static CharacterModel? GetSelectedCharacterModel()
    {
        try
        {
            var player = GetActivePlayer();
            if (player?.Character != null)
            {
                return player.Character;
            }
        }
        catch { }

        try
        {
            var tree = Engine.GetMainLoop() as SceneTree;
            var root = tree?.Root;
            if (root != null)
            {
                var selectScreen = FindNodeOfType<MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect.NCharacterSelectScreen>(root);
                if (selectScreen != null)
                {
                    var field = typeof(MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect.NCharacterSelectScreen).GetField("_selectedButton", BindingFlags.NonPublic | BindingFlags.Instance);
                    if (field?.GetValue(selectScreen) is MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect.NCharacterSelectButton btn && btn.Character != null)
                    {
                        return btn.Character;
                    }
                }
            }
        }
        catch { }

        try
        {
            if (ModelDb.AllCharacters != null)
            {
                return ModelDb.AllCharacters.FirstOrDefault(c => c != null && c.Id.Entry.Equals("IRONCLAD", StringComparison.OrdinalIgnoreCase))
                    ?? ModelDb.AllCharacters.FirstOrDefault(c => c != null);
            }
        }
        catch { }

        return null;
    }

    public static string FormatBbCodeForGodot(string? text) => TextFormatting.FormatBbCodeForGodot(text);

    public static string CleanBbCode(string? text) => TextFormatting.CleanBbCode(text);

    public static Dictionary<string, decimal> ExtractModelVariables(AbstractModel? model)
    {
        var dict = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        if (model == null) return dict;

        try
        {
            var dvarsProp = model.GetType().GetProperty("DynamicVars", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (dvarsProp?.GetValue(model) is MegaCrit.Sts2.Core.Localization.DynamicVars.DynamicVarSet dvars)
            {
                foreach (var kvp in dvars)
                {
                    if (kvp.Value != null)
                    {
                        decimal val = kvp.Value.IntValue != 0 ? kvp.Value.IntValue : kvp.Value.BaseValue;
                        dict[kvp.Key] = val;
                    }
                }
            }
        }
        catch { }

        try
        {
            var canVarsProp = model.GetType().GetProperty("CanonicalVars", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (canVarsProp?.GetValue(model) is System.Collections.IEnumerable canVars)
            {
                foreach (var item in canVars)
                {
                    if (item is MegaCrit.Sts2.Core.Localization.DynamicVars.DynamicVar dv)
                    {
                        decimal val = dv.IntValue != 0 ? dv.IntValue : dv.BaseValue;
                        dict.TryAdd(dv.Name, val);
                    }
                }
            }
        }
        catch { }

        try
        {
            // Also check CanonicalInstance if different
            var canInstProp = model.GetType().GetProperty("CanonicalInstance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (canInstProp?.GetValue(model) is AbstractModel canInst && canInst != model)
            {
                var canDict = ExtractModelVariables(canInst);
                foreach (var kvp in canDict)
                {
                    dict.TryAdd(kvp.Key, kvp.Value);
                }
            }
        }
        catch { }

        return dict;
    }

    public static string ResolveDynamicVariables(string text, AbstractModel? model)
    {
        if (string.IsNullOrWhiteSpace(text)) return text ?? "";
        var vars = ExtractModelVariables(model);
        return ResolveDynamicVariables(text, vars);
    }

    public static string ResolveDynamicVariables(string text, Dictionary<string, decimal>? vars) =>
        TextFormatting.ResolveDynamicVariables(text, vars);

    public static string ResolveDynamicVariables(string text, EventModel? ev)
    {
        return ResolveDynamicVariables(text, (AbstractModel?)ev);
    }

    public static string FormatEventLocString(MegaCrit.Sts2.Core.Localization.LocString? loc, EventModel? ev)
    {
        if (loc == null) return "";
        try
        {
            if (ev?.DynamicVars != null)
            {
                try
                {
                    ev.DynamicVars.AddTo(loc);
                }
                catch { }
            }

            string formatted = loc.GetFormattedText();
            if (string.IsNullOrWhiteSpace(formatted) || formatted.StartsWith("LocString table", StringComparison.OrdinalIgnoreCase))
            {
                formatted = loc.GetRawText();
            }

            formatted = ResolveDynamicVariables(formatted, ev);
            return formatted.Trim();
        }
        catch
        {
            string raw = loc.ToString() ?? "";
            return ResolveDynamicVariables(raw, ev).Trim();
        }
    }

    public static string GetEventDescription(EventModel? ev)
    {
        if (ev == null) return "";
        try
        {
            string initDesc = FormatEventLocString(ev.InitialDescription, ev);
            if (!string.IsNullOrWhiteSpace(initDesc)) return initDesc;

            string desc = FormatEventLocString(ev.Description, ev);
            if (!string.IsNullOrWhiteSpace(desc)) return desc;

            foreach (var prop in ev.GetType().GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                if (prop.Name.Contains("Desc", StringComparison.OrdinalIgnoreCase) ||
                    prop.Name.Contains("Text", StringComparison.OrdinalIgnoreCase) ||
                    prop.Name.Contains("Story", StringComparison.OrdinalIgnoreCase))
                {
                    var val = prop.GetValue(ev);
                    if (val is MegaCrit.Sts2.Core.Localization.LocString loc)
                    {
                        string t = FormatEventLocString(loc, ev);
                        if (!string.IsNullOrWhiteSpace(t)) return t;
                    }
                    else if (val != null)
                    {
                        var method = val.GetType().GetMethod("GetFormattedText");
                        if (method != null)
                        {
                            string? text = method.Invoke(val, null) as string;
                            if (!string.IsNullOrWhiteSpace(text)) return CleanBbCode(ResolveDynamicVariables(text, ev));
                        }
                    }
                }
            }
        }
        catch { }
        return "";
    }

    public static string GetEventFullTooltip(EventInfo info)
    {
        if (info == null) return "";
        try
        {
            var ev = GetEventModel(info.Id);
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(info.DisplayName);
            sb.AppendLine($"{(info.IsAncient ? "Ancient" : "Event")} • ID: {info.Id}");

            if (ev != null)
            {
                string desc = GetEventDescription(ev);
                if (!string.IsNullOrWhiteSpace(desc))
                {
                    sb.AppendLine();
                    sb.AppendLine(desc);
                }

                var optionLines = new List<string>();

                var gameInfoProp = ev.GetType().GetProperty("GameInfoOptions", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (gameInfoProp != null)
                {
                    try
                    {
                        if (gameInfoProp.GetValue(ev) is System.Collections.IEnumerable infoOpts)
                        {
                            string? pendingTitle = null;
                            foreach (var item in infoOpts)
                            {
                                if (item is MegaCrit.Sts2.Core.Localization.LocString locItem)
                                {
                                    string text = FormatEventLocString(locItem, ev);
                                    if (string.IsNullOrWhiteSpace(text)) continue;

                                    if (locItem.LocEntryKey.EndsWith(".title", StringComparison.OrdinalIgnoreCase))
                                    {
                                        pendingTitle = text;
                                    }
                                    else if (locItem.LocEntryKey.EndsWith(".description", StringComparison.OrdinalIgnoreCase))
                                    {
                                        if (!string.IsNullOrEmpty(pendingTitle))
                                        {
                                            optionLines.Add($"• {pendingTitle}: {text}");
                                            pendingTitle = null;
                                        }
                                        else
                                        {
                                            optionLines.Add($"• {text}");
                                        }
                                    }
                                    else
                                    {
                                        optionLines.Add($"• {text}");
                                    }
                                }
                            }
                            if (!string.IsNullOrEmpty(pendingTitle))
                            {
                                optionLines.Add($"• {pendingTitle}");
                            }
                        }
                    }
                    catch { }
                }

                if (optionLines.Count == 0)
                {
                    try
                    {
                        var optionsProp = ev.GetType().GetProperty("CurrentOptions", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        var options = optionsProp?.GetValue(ev) as System.Collections.IEnumerable;
                        if (options == null)
                        {
                            var genMethod = ev.GetType().GetMethod("GenerateInitialOptions", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                            options = genMethod?.Invoke(ev, null) as System.Collections.IEnumerable;
                        }

                        if (options != null)
                        {
                            foreach (var opt in options)
                            {
                                if (opt == null) continue;
                                if (opt is MegaCrit.Sts2.Core.Events.EventOption evOpt)
                                {
                                    string t = FormatEventLocString(evOpt.Title, ev);
                                    string d = FormatEventLocString(evOpt.Description, ev);
                                    if (!string.IsNullOrWhiteSpace(t))
                                    {
                                        optionLines.Add(!string.IsNullOrWhiteSpace(d) ? $"• {t}: {d}" : $"• {t}");
                                    }
                                }
                                else if (opt is MegaCrit.Sts2.Core.Localization.LocString loc)
                                {
                                    string t = FormatEventLocString(loc, ev);
                                    if (!string.IsNullOrWhiteSpace(t)) optionLines.Add($"• {t}");
                                }
                            }
                        }
                    }
                    catch { }
                }

                if (optionLines.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("Choices:");
                    foreach (var line in optionLines)
                    {
                        sb.AppendLine(line);
                    }
                }
            }

            return sb.ToString().TrimEnd();
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetEventFullTooltip error: {ex.Message}");
            return info.DisplayName;
        }
    }

    public static string ConvertPascalToScreamingSnake(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];
            if (char.IsUpper(c) && i > 0 && input[i - 1] != '_' && !char.IsUpper(input[i - 1]))
            {
                sb.Append('_');
            }
            sb.Append(char.ToUpperInvariant(c));
        }
        return sb.ToString();
    }

    public static string FormatPascalOrSnakeToWords(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";
        string noPrefix = input.Replace('_', ' ');
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < noPrefix.Length; i++)
        {
            char c = noPrefix[i];
            if (char.IsUpper(c) && i > 0 && noPrefix[i - 1] != ' ' && !char.IsUpper(noPrefix[i - 1]))
            {
                sb.Append(' ');
            }
            sb.Append(c);
        }
        return System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(sb.ToString().ToLowerInvariant());
    }

    public static IReadOnlyList<CardModel>? GetPlayerDeckCards()
    {
        try
        {
            var player = GetActivePlayer();
            var cards = player?.Deck?.Cards;
            ModLogger.Verbose("GameHelper", $"GetPlayerDeckCards: count={cards?.Count ?? 0}");
            return cards;
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetPlayerDeckCards error: {ex.Message}");
            return null;
        }
    }

    public static IReadOnlyList<CardModel>? GetPlayerDrawPileCards()
    {
        try
        {
            var player = GetActivePlayer();
            var cards = player?.PlayerCombatState?.DrawPile?.Cards;
            ModLogger.Verbose("GameHelper", $"GetPlayerDrawPileCards: count={cards?.Count ?? 0}");
            return cards;
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetPlayerDrawPileCards error: {ex.Message}");
            return null;
        }
    }

    public static IReadOnlyList<CardModel>? GetPlayerDiscardPileCards()
    {
        try
        {
            var player = GetActivePlayer();
            var cards = player?.PlayerCombatState?.DiscardPile?.Cards;
            ModLogger.Verbose("GameHelper", $"GetPlayerDiscardPileCards: count={cards?.Count ?? 0}");
            return cards;
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetPlayerDiscardPileCards error: {ex.Message}");
            return null;
        }
    }

    public static IReadOnlyList<CardModel>? GetPlayerHandCards()
    {
        try
        {
            var player = GetActivePlayer();
            var cards = player?.PlayerCombatState?.Hand?.Cards;
            ModLogger.Verbose("GameHelper", $"GetPlayerHandCards: count={cards?.Count ?? 0}");
            return cards;
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetPlayerHandCards error: {ex.Message}");
            return null;
        }
    }

    public static IReadOnlyList<CardModel>? GetPlayerExhaustPileCards()
    {
        try
        {
            var player = GetActivePlayer();
            var cards = player?.PlayerCombatState?.ExhaustPile?.Cards;
            ModLogger.Verbose("GameHelper", $"GetPlayerExhaustPileCards: count={cards?.Count ?? 0}");
            return cards;
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetPlayerExhaustPileCards error: {ex.Message}");
            return null;
        }
    }

    public static string GetCardDescription(CardModel? card)
    {
        if (card == null) return "";
        try
        {
            string desc = card.Description?.GetFormattedText() ?? "";
            if (string.IsNullOrWhiteSpace(desc))
            {
                desc = card.Description?.GetRawText() ?? "";
            }
            if (string.IsNullOrWhiteSpace(desc))
            {
                desc = card.Description?.ToString() ?? "";
            }
            desc = ResolveDynamicVariables(desc, card);
            return desc.Trim();
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetCardDescription error: {ex.Message}");
            return "";
        }
    }

    public static string GetCardFullTooltip(CardModel? card)
    {
        if (card == null) return "";
        try
        {
            string title = !string.IsNullOrWhiteSpace(card.Title) ? card.Title : card.GetType().Name;
            if (card.IsUpgraded && !title.Contains('+'))
            {
                title += " (+)";
            }

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"[b]{title}[/b]");
            sb.AppendLine($"[color=#99AAB5]{card.Rarity} {card.Type}[/color]");

            if (card.EnergyCost != null)
            {
                string energyCostText = card.EnergyCost.CostsX 
                    ? "X" 
                    : (card.EnergyCost.HasLocalModifiers 
                        ? card.EnergyCost.GetResolved().ToString() 
                        : (card.EnergyCost.Canonical >= 0 ? card.EnergyCost.Canonical.ToString() : "Unplayable"));
                sb.AppendLine($"[color=#87CEEB]Cost: {energyCostText}[/color]");
            }
            if (card.HasStarCostX)
            {
                sb.AppendLine("[color=#EFC851]Stars: X[/color]");
            }
            else if (card.CurrentStarCost > 0 || card.CanonicalStarCost > 0)
            {
                sb.AppendLine($"[color=#EFC851]Stars: {(card.CurrentStarCost > 0 ? card.CurrentStarCost : card.CanonicalStarCost)}[/color]");
            }

            string desc = GetCardDescription(card);
            if (!string.IsNullOrWhiteSpace(desc))
            {
                sb.AppendLine();
                sb.AppendLine(desc);
            }

            if (card.Keywords != null && card.Keywords.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine($"[color=#A0AEC0]Keywords: {string.Join(", ", card.Keywords.Select(k => k.ToString()))}[/color]");
            }

            if (card.Enchantment != null)
            {
                sb.AppendLine();
                string enchTitle = card.Enchantment.Title?.GetFormattedText() ?? card.Enchantment.GetType().Name;
                sb.AppendLine($"[color=#D6BCFA]Enchantment: {enchTitle} (x{card.Enchantment.Amount})[/color]");
                string enchDesc = card.Enchantment.DynamicDescription?.GetFormattedText() ?? card.Enchantment.DynamicExtraCardText?.GetFormattedText() ?? "";
                if (!string.IsNullOrWhiteSpace(enchDesc))
                {
                    sb.AppendLine($"  {enchDesc}");
                }
            }

            return sb.ToString().TrimEnd();
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetCardFullTooltip error: {ex.Message}");
            return card.GetType().Name;
        }
    }

    public static string GetRelicDescription(RelicModel? relic)
    {
        if (relic == null) return "";
        try
        {
            string desc = "";
            try
            {
                string dyn = relic.DynamicDescription?.GetFormattedText() ?? "";
                if (!string.IsNullOrWhiteSpace(dyn))
                {
                    desc = dyn;
                }
            }
            catch { }

            if (string.IsNullOrWhiteSpace(desc) && relic.CanonicalInstance != null && relic.CanonicalInstance != relic)
            {
                try
                {
                    string dyn = relic.CanonicalInstance.DynamicDescription?.GetFormattedText() ?? "";
                    if (!string.IsNullOrWhiteSpace(dyn))
                    {
                        desc = dyn;
                    }
                }
                catch { }
            }

            if (string.IsNullOrWhiteSpace(desc))
            {
                try
                {
                    var ht = relic.HoverTip;
                    if (!string.IsNullOrWhiteSpace(ht.Description))
                    {
                        desc = ht.Description;
                    }
                }
                catch { }
            }

            if (string.IsNullOrWhiteSpace(desc) || desc.Contains('{'))
            {
                try
                {
                    var descProp = relic.GetType().GetProperty("Description", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (descProp?.GetValue(relic) is MegaCrit.Sts2.Core.Localization.LocString loc)
                    {
                        try { relic.DynamicVars?.AddTo(loc); } catch { }
                        try { loc.Add("energyPrefix", "colorless"); } catch { }
                        try { loc.Add("singleStarIcon", "[img=18x18]res://images/packed/sprite_fonts/star_icon.png[/img]"); } catch { }
                        string text = loc.GetFormattedText();
                        if (!string.IsNullOrWhiteSpace(text))
                        {
                            desc = text;
                        }
                    }
                }
                catch { }
            }

            if (string.IsNullOrWhiteSpace(desc))
            {
                try
                {
                    var eventDescProp = relic.GetType().GetProperty("DynamicEventDescription", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance) ??
                                        relic.GetType().GetProperty("EventDescription", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (eventDescProp?.GetValue(relic) is MegaCrit.Sts2.Core.Localization.LocString loc)
                    {
                        string text = loc.GetFormattedText();
                        if (!string.IsNullOrWhiteSpace(text))
                        {
                            desc = text;
                        }
                    }
                }
                catch { }
            }

            // Resolve any dynamic variables from relic's DynamicVars/CanonicalVars
            desc = ResolveDynamicVariables(desc, relic);

            return desc.Trim();
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetRelicDescription error: {ex.Message}");
            return "";
        }
    }

    public static string GetRelicFullTooltip(RelicModel? relic)
    {
        if (relic == null) return "";
        try
        {
            string rawTitle = relic.Title?.GetFormattedText() ?? "";
            string title = !string.IsNullOrWhiteSpace(rawTitle) ? rawTitle : relic.GetType().Name;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"[b]{title}[/b]");
            sb.AppendLine($"[color=#99AAB5]Rarity: {relic.Rarity}[/color]");

            string desc = GetRelicDescription(relic);
            if (!string.IsNullOrWhiteSpace(desc))
            {
                sb.AppendLine();
                sb.AppendLine(desc);
            }

            try
            {
                var hoverTips = relic.HoverTips;
                if (hoverTips != null)
                {
                    foreach (var tip in hoverTips)
                    {
                        if (tip is MegaCrit.Sts2.Core.HoverTips.HoverTip ht)
                        {
                            string tipTitle = (ht.Title ?? "").Trim();
                            string tipDesc = (ht.Description ?? "").Trim();

                            if (tipTitle.Equals(title, StringComparison.OrdinalIgnoreCase) || 
                                tipDesc.Equals(desc, StringComparison.OrdinalIgnoreCase))
                            {
                                continue;
                            }

                            if (!string.IsNullOrWhiteSpace(tipTitle) && !string.IsNullOrWhiteSpace(tipDesc))
                            {
                                sb.AppendLine();
                                sb.AppendLine($"[color=#EFC851][b][{tipTitle}][/b][/color]");
                                sb.AppendLine(tipDesc);
                            }
                        }
                        else if (tip is MegaCrit.Sts2.Core.HoverTips.CardHoverTip cardTip && cardTip.Card != null)
                        {
                            string cardTitle = (cardTip.Card.Title ?? cardTip.Card.GetType().Name).Trim();
                            string cardDesc = GetCardDescription(cardTip.Card);
                            if (!string.IsNullOrWhiteSpace(cardTitle) && !string.IsNullOrWhiteSpace(cardDesc))
                            {
                                sb.AppendLine();
                                sb.AppendLine($"[color=#EFC851][b][{cardTitle}][/b][/color]");
                                sb.AppendLine(cardDesc);
                            }
                        }
                    }
                }
            }
            catch { }

            try
            {
                string flavor = (relic.Flavor?.GetFormattedText() ?? "").Trim();
                if (!string.IsNullOrWhiteSpace(flavor) && 
                    !flavor.Contains("revealed in the future", StringComparison.OrdinalIgnoreCase) &&
                    !flavor.Equals(desc, StringComparison.OrdinalIgnoreCase))
                {
                    sb.AppendLine();
                    sb.AppendLine($"[color=#8A94A8][i]\"{flavor}\"[/i][/color]");
                }
            }
            catch { }

            return sb.ToString().TrimEnd();
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetRelicFullTooltip error: {ex.Message}");
            return relic.GetType().Name;
        }
    }

    public static Texture2D? GetRelicIcon(RelicModel? relic)
    {
        if (relic == null) return null;
        try
        {
            if (relic.Icon != null) return relic.Icon;
            if (relic.BigIcon != null) return relic.BigIcon;
            if (!string.IsNullOrEmpty(relic.IconPath))
            {
                try { var t = GD.Load<Texture2D>(relic.IconPath); if (t != null) return t; } catch {}
            }
            if (!string.IsNullOrEmpty(relic.PackedIconPath))
            {
                try { var t = GD.Load<Texture2D>(relic.PackedIconPath); if (t != null) return t; } catch {}
            }
        }
        catch { }
        return null;
    }

    public static Texture2D? GetRelicIcon(string relicId)
    {
        if (string.IsNullOrWhiteSpace(relicId)) return null;
        var canonical = FindCanonicalRelicModel(relicId);
        return canonical != null ? GetRelicIcon(canonical) : null;
    }

    public static Color GetRelicRarityColor(RelicModel? relic)
    {
        if (relic == null) return new Color(1f, 1f, 1f);
        return relic.Rarity switch
        {
            MegaCrit.Sts2.Core.Entities.Relics.RelicRarity.Starter => new Color(0.65f, 0.9f, 0.65f),
            MegaCrit.Sts2.Core.Entities.Relics.RelicRarity.Common => new Color(0.85f, 0.85f, 0.9f),
            MegaCrit.Sts2.Core.Entities.Relics.RelicRarity.Uncommon => new Color(0.4f, 0.85f, 1f),
            MegaCrit.Sts2.Core.Entities.Relics.RelicRarity.Rare => new Color(1f, 0.85f, 0.3f),
            MegaCrit.Sts2.Core.Entities.Relics.RelicRarity.Shop => new Color(0.9f, 0.6f, 1f),
            MegaCrit.Sts2.Core.Entities.Relics.RelicRarity.Event => new Color(0.45f, 1f, 0.65f),
            MegaCrit.Sts2.Core.Entities.Relics.RelicRarity.Ancient => new Color(1f, 0.7f, 0.2f),
            _ => new Color(1f, 1f, 1f)
        };
    }

    private static List<string>? _cachedEnchantmentIds;

    public static List<string> GetAllEnchantmentIds(bool forceRefresh = false)
    {
        if (!forceRefresh && _cachedEnchantmentIds != null && _cachedEnchantmentIds.Count > 0)
        {
            return _cachedEnchantmentIds;
        }

        var results = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            foreach (var asm in assemblies)
            {
                Type[] types;
                try { types = asm.GetTypes(); } catch { continue; }
                foreach (var t in types)
                {
                    if (typeof(EnchantmentModel).IsAssignableFrom(t) && !t.IsAbstract && 
                        !t.Name.Contains("Deprecated") && !t.Name.Contains("Mock") && 
                        t.Namespace?.Contains("Mocks") != true)
                    {
                        results.Add(t.Name);
                    }
                }
            }
        }
        catch { }

        _cachedEnchantmentIds = results.OrderBy(x => x).ToList();
        return _cachedEnchantmentIds;
    }

    public static EnchantmentModel? FindCanonicalEnchantmentModel(string enchantmentId)
    {
        if (string.IsNullOrWhiteSpace(enchantmentId)) return null;

        try
        {
            var id = new ModelId("ENCHANTMENT", enchantmentId.ToUpperInvariant());
            var found = ModelDb.GetByIdOrNull<EnchantmentModel>(id);
            if (found != null) return found;
        }
        catch { }

        try
        {
            if (ModelDb.DebugEnchantments != null)
            {
                foreach (var e in ModelDb.DebugEnchantments)
                {
                    if (e != null && (e.GetType().Name.Equals(enchantmentId, StringComparison.OrdinalIgnoreCase) ||
                                     e.GetType().Name.Replace("Enchantment", "").Equals(enchantmentId, StringComparison.OrdinalIgnoreCase)))
                    {
                        return e;
                    }
                }
            }
        }
        catch { }

        try
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            foreach (var asm in assemblies)
            {
                Type[] types;
                try { types = asm.GetTypes(); } catch { continue; }
                foreach (var t in types)
                {
                    if (typeof(EnchantmentModel).IsAssignableFrom(t) && !t.IsAbstract && 
                        (t.Name.Equals(enchantmentId, StringComparison.OrdinalIgnoreCase) ||
                         t.Name.Replace("Enchantment", "").Equals(enchantmentId, StringComparison.OrdinalIgnoreCase)))
                    {
                        if (t.Namespace?.Contains("Mocks") != true)
                        {
                            try
                            {
                                var instance = Activator.CreateInstance(t) as EnchantmentModel;
                                if (instance != null) return instance;
                            }
                            catch { }
                        }
                    }
                }
            }
        }
        catch { }

        return null;
    }

    public static Texture2D? GetEnchantmentIcon(EnchantmentModel? enchantment)
    {
        if (enchantment == null) return null;
        try
        {
            if (enchantment.Icon != null) return enchantment.Icon;

            foreach (string? path in new[] { enchantment.IconPath, enchantment.IntendedIconPath })
            {
                if (!string.IsNullOrEmpty(path))
                {
                    try
                    {
                        var tex = GD.Load<Texture2D>(path);
                        if (tex != null) return tex;
                    }
                    catch { }
                }
            }
        }
        catch { }
        return null;
    }

    public static string GetEnchantmentTitle(EnchantmentModel? enchantment, string fallbackId = "")
    {
        if (enchantment != null)
        {
            try
            {
                string? raw = enchantment.Title?.GetFormattedText();
                if (!string.IsNullOrWhiteSpace(raw)) return CleanBbCode(raw);
            }
            catch { }
            return FormatPascalOrSnakeToWords(enchantment.GetType().Name);
        }
        return !string.IsNullOrWhiteSpace(fallbackId) ? FormatPascalOrSnakeToWords(fallbackId) : "Enchantment";
    }

    public static string GetEnchantmentDescription(EnchantmentModel? enchantment)
    {
        if (enchantment == null) return "";
        try
        {
            string desc = "";
            try { desc = enchantment.DynamicDescription?.GetFormattedText() ?? ""; } catch { }
            if (string.IsNullOrWhiteSpace(desc))
            {
                try { desc = enchantment.DynamicExtraCardText?.GetFormattedText() ?? ""; } catch { }
            }
            if (string.IsNullOrWhiteSpace(desc))
            {
                try { desc = enchantment.HoverTip.Description ?? ""; } catch { }
            }
            if (!string.IsNullOrWhiteSpace(desc))
            {
                desc = ResolveDynamicVariables(desc, enchantment);
            }
            return desc.Trim();
        }
        catch
        {
            return "";
        }
    }

    public static string GetEnchantmentFullTooltip(EnchantmentModel? enchantment, CardModel? targetCard = null)
    {
        if (enchantment == null) return "";
        try
        {
            string title = GetEnchantmentTitle(enchantment);
            string typeName = enchantment.GetType().Name;
            bool isStackable = false;
            try { isStackable = enchantment.IsStackable; } catch { }

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"[b]{title}[/b]");
            sb.AppendLine($"[color=#99AAB5]ID: {typeName} | {(isStackable ? "Stackable" : "Single")}[/color]");

            if (targetCard != null)
            {
                try
                {
                    if (!enchantment.CanEnchant(targetCard))
                    {
                        sb.AppendLine("[color=#F6AD55]Sandbox Override: Normally restricted for this card type.[/color]");
                    }
                }
                catch { }
            }

            string desc = GetEnchantmentDescription(enchantment);
            sb.AppendLine();
            sb.AppendLine(!string.IsNullOrWhiteSpace(desc) ? desc : "[color=#99AAB5]No description available.[/color]");

            try
            {
                var hoverTips = enchantment.HoverTips;
                if (hoverTips != null)
                {
                    foreach (var tip in hoverTips)
                    {
                        if (tip is HoverTip ht)
                        {
                            string tipTitle = (ht.Title ?? "").Trim();
                            string tipDesc = (ht.Description ?? "").Trim();
                            if (!string.IsNullOrWhiteSpace(tipTitle) && !string.IsNullOrWhiteSpace(tipDesc) &&
                                !tipTitle.Equals(title, StringComparison.OrdinalIgnoreCase))
                            {
                                sb.AppendLine();
                                sb.AppendLine($"[color=#EFC851][b][{tipTitle}][/b][/color]");
                                sb.AppendLine(tipDesc);
                            }
                        }
                    }
                }
            }
            catch { }

            return sb.ToString().TrimEnd();
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetEnchantmentFullTooltip error: {ex.Message}");
            return enchantment.GetType().Name;
        }
    }

    public static EnchantmentModel? CreateEnchantment(EnchantmentModel canonical, decimal amount = 1)
    {
        if (canonical == null) return null;
        EnchantmentModel? result = null;

        try
        {
            result = canonical.ToMutable();
        }
        catch { }

        if (result == null)
        {
            try
            {
                var clone = (EnchantmentModel)canonical.ClonePreservingMutability();
                if (clone != null && !clone.IsCanonical)
                {
                    result = clone;
                }
            }
            catch { }
        }

        if (result == null)
        {
            try
            {
                var inst = Activator.CreateInstance(canonical.GetType()) as EnchantmentModel;
                if (inst != null)
                {
                    result = inst.IsCanonical ? inst.ToMutable() : inst;
                }
            }
            catch { }
        }

        if (result != null)
        {
            int intAmount = Math.Max(1, (int)amount);
            try
            {
                result.Amount = intAmount;
            }
            catch { }

            try
            {
                if (result.DynamicVars != null)
                {
                    var valuesProp = result.DynamicVars.GetType().GetProperty("Values", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    var values = valuesProp?.GetValue(result.DynamicVars) as System.Collections.IEnumerable;
                    if (values != null)
                    {
                        foreach (var v in values)
                        {
                            if (v is MegaCrit.Sts2.Core.Localization.DynamicVars.DynamicVar dynVar)
                            {
                                if (dynVar.Name.Equals("Times", StringComparison.OrdinalIgnoreCase))
                                {
                                    dynVar.BaseValue = amount;
                                }
                                else if (dynVar.Name.Equals("Weak", StringComparison.OrdinalIgnoreCase) || dynVar.Name.Equals("WeakPower", StringComparison.OrdinalIgnoreCase))
                                {
                                    dynVar.BaseValue = amount;
                                }
                                else if (dynVar.Name.Equals("Block", StringComparison.OrdinalIgnoreCase))
                                {
                                    dynVar.BaseValue = amount;
                                }
                                else if (dynVar.Name.Equals("Damage", StringComparison.OrdinalIgnoreCase))
                                {
                                    decimal orig = 3m;
                                    try
                                    {
                                        if (canonical.DynamicVars?.Damage != null && canonical.DynamicVars.Damage.BaseValue > 0)
                                        {
                                            orig = canonical.DynamicVars.Damage.BaseValue;
                                        }
                                    }
                                    catch { }
                                    dynVar.BaseValue = orig * amount;
                                }
                                else
                                {
                                    decimal orig = 1m;
                                    try
                                    {
                                        if (canonical.DynamicVars != null && canonical.DynamicVars[dynVar.Name] != null)
                                        {
                                            orig = canonical.DynamicVars[dynVar.Name].BaseValue;
                                        }
                                    }
                                    catch { }
                                    dynVar.BaseValue = orig > 0 ? orig * amount : amount;
                                }
                            }
                        }
                    }
                }
            }
            catch { }

            try
            {
                result.RecalculateValues();
            }
            catch { }
        }

        return result;
    }

    public static List<string> GetPlayerDeckCardIds()
    {
        var result = new List<string>();
        try
        {
            var cards = GetPlayerDeckCards();
            if (cards != null)
            {
                foreach (var card in cards)
                {
                    if (card != null)
                    {
                        result.Add(card.GetType().Name);
                    }
                }
            }
            ModLogger.Verbose("GameHelper", $"GetPlayerDeckCardIds: retrieved {result.Count} IDs.");
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetPlayerDeckCardIds error: {ex.Message}");
        }
        return result;
    }

    public static List<string> GetPlayerDrawPileCardIds()
    {
        var result = new List<string>();
        try
        {
            var cards = GetPlayerDrawPileCards();
            if (cards != null)
            {
                foreach (var card in cards)
                {
                    if (card != null)
                    {
                        result.Add(card.GetType().Name);
                    }
                }
            }
            ModLogger.Verbose("GameHelper", $"GetPlayerDrawPileCardIds: retrieved {result.Count} IDs.");
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetPlayerDrawPileCardIds error: {ex.Message}");
        }
        return result;
    }

    public static List<string> GetPlayerDiscardPileCardIds()
    {
        var result = new List<string>();
        try
        {
            var cards = GetPlayerDiscardPileCards();
            if (cards != null)
            {
                foreach (var card in cards)
                {
                    if (card != null)
                    {
                        result.Add(card.GetType().Name);
                    }
                }
            }
            ModLogger.Verbose("GameHelper", $"GetPlayerDiscardPileCardIds: retrieved {result.Count} IDs.");
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetPlayerDiscardPileCardIds error: {ex.Message}");
        }
        return result;
    }

    public static string? GetCardPortraitPath(string cardId)
    {
        try
        {
            if (ModelDb.AllCards != null)
            {
                var model = ModelDb.AllCards.FirstOrDefault(c => c != null && c.GetType().Name == cardId);
                if (model != null)
                {
                    var prop = model.GetType().GetProperty("PortraitPath", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (prop != null) return prop.GetValue(model) as string;
                    var method = model.GetType().GetMethod("GetPortraitPath", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (method != null) return method.Invoke(model, null) as string;
                }
            }
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetCardPortraitPath error: {ex.Message}");
        }
        return null;
    }

    public static CardModel? FindCanonicalCardModel(string cardId)
    {
        if (string.IsNullOrWhiteSpace(cardId)) return null;
        ModLogger.Verbose("GameHelper", $"FindCanonicalCardModel: searching for card '{cardId}'");

        try
        {
            if (ModelDb.AllCards != null)
            {
                var match = ModelDb.AllCards.FirstOrDefault(c => 
                    c != null && (
                        c.GetType().Name.Equals(cardId, StringComparison.OrdinalIgnoreCase) ||
                        c.Id.Entry.Equals(cardId, StringComparison.OrdinalIgnoreCase) ||
                        (!string.IsNullOrEmpty(c.Title) && c.Title.Equals(cardId, StringComparison.OrdinalIgnoreCase))
                    ));
                if (match != null)
                {
                    ModLogger.Verbose("GameHelper", $"Found canonical card model in ModelDb.AllCards: {match.GetType().Name}");
                    return match;
                }
            }
        }
        catch { }

        try
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            foreach (var asm in assemblies)
            {
                Type[] types;
                try { types = asm.GetTypes(); } catch { continue; }
                foreach (var t in types)
                {
                    if (typeof(CardModel).IsAssignableFrom(t) && !t.IsAbstract && t.Name.Equals(cardId, StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            var instance = Activator.CreateInstance(t) as CardModel;
                            ModLogger.Verbose("GameHelper", $"Created canonical card model from assembly type: {t.Name}");
                            return instance;
                        }
                        catch { }
                    }
                }
            }
        }
        catch { }

        ModLogger.Verbose("GameHelper", $"FindCanonicalCardModel: card '{cardId}' not found.");
        return null;
    }

    public static CardModel? CreateCardForPlayer(CardModel canonical, Player? player = null)
    {
        if (canonical == null) return null;
        player ??= GetActivePlayer();
        ModLogger.Verbose("GameHelper", $"CreateCardForPlayer: canonical={canonical.GetType().Name}, player={player?.GetType().Name ?? "null"}");

        if (player != null)
        {
            if (player.RunState is ICardScope cardScope)
            {
                try
                {
                    var scopedCard = cardScope.CreateCard(canonical, player);
                    if (scopedCard != null)
                    {
                        if (player.RunState != null && !player.RunState.ContainsCard(scopedCard))
                        {
                            player.RunState.AddCard(scopedCard, player);
                        }
                        ModLogger.Verbose("GameHelper", "Created card via player.RunState ICardScope.");
                        return scopedCard;
                    }
                }
                catch { }
            }

            try
            {
                var clone = canonical.CreateClone();
                if (clone != null)
                {
                    if (player.RunState != null && !player.RunState.ContainsCard(clone))
                    {
                        player.RunState.AddCard(clone, player);
                    }
                    ModLogger.Verbose("GameHelper", "Created card via canonical.CreateClone.");
                    return clone;
                }
            }
            catch { }
        }

        try
        {
            var mutable = canonical.ToMutable();
            if (mutable != null)
            {
                if (player?.RunState != null && !player.RunState.ContainsCard(mutable))
                {
                    player.RunState.AddCard(mutable, player);
                }
                ModLogger.Verbose("GameHelper", "Created card via canonical.ToMutable.");
                return mutable;
            }
        }
        catch { }

        try
        {
            var inst = Activator.CreateInstance(canonical.GetType()) as CardModel;
            if (inst != null && player?.RunState != null && !player.RunState.ContainsCard(inst))
            {
                player.RunState.AddCard(inst, player);
            }
            ModLogger.Verbose("GameHelper", "Created card via Activator.CreateInstance fallback.");
            return inst;
        }
        catch { }

        return null;
    }

    /// <summary>
    /// Creates a card model instance specifically scoped and registered in the player's active CombatState.
    /// This prevents turn-loop softlocks when adding cards mid-combat.
    /// </summary>
    public static CardModel? CreateCombatCardForPlayer(CardModel canonical, Player? player = null)
    {
        if (canonical == null) return null;
        player ??= GetActivePlayer();
        ModLogger.Verbose("GameHelper", $"CreateCombatCardForPlayer: canonical={canonical.GetType().Name}, player={player?.GetType().Name ?? "null"}");

        var combatState = GetCombatState();

        if (player != null && combatState != null)
        {
            if (combatState is ICardScope combatScope)
            {
                try
                {
                    var scopedCombatCard = combatScope.CreateCard(canonical, player);
                    if (scopedCombatCard != null)
                    {
                        if (!combatState.ContainsCard(scopedCombatCard))
                        {
                            combatState.AddCard(scopedCombatCard, player);
                        }
                        ModLogger.Verbose("GameHelper", "Created combat card via CombatState ICardScope.");
                        return scopedCombatCard;
                    }
                }
                catch (Exception ex)
                {
                    ModLogger.Debug($"combatScope.CreateCard notice: {ex.Message}");
                }
            }

            try
            {
                var clone = canonical.CreateClone();
                if (clone != null)
                {
                    if (!combatState.ContainsCard(clone))
                    {
                        combatState.AddCard(clone, player);
                    }
                    ModLogger.Verbose("GameHelper", "Created combat card via canonical.CreateCloneForPlayer and registered in CombatState.");
                    return clone;
                }
            }
            catch { }
        }

        var fallback = CreateCardForPlayer(canonical, player);
        if (fallback != null && combatState != null && player != null && !combatState.ContainsCard(fallback))
        {
            try
            {
                combatState.AddCard(fallback, player);
                ModLogger.Verbose("GameHelper", "Explicitly registered fallback card in CombatState.");
            }
            catch { }
        }
        return fallback;
    }

    /// <summary>
    /// Retrieves all active keywords/attributes assigned to a card model.
    /// </summary>
    public static IReadOnlySet<MegaCrit.Sts2.Core.Entities.Cards.CardKeyword> GetCardKeywords(CardModel card)
    {
        if (card == null) return new HashSet<MegaCrit.Sts2.Core.Entities.Cards.CardKeyword>();
        try
        {
            return card.Keywords ?? new HashSet<MegaCrit.Sts2.Core.Entities.Cards.CardKeyword>();
        }
        catch
        {
            return new HashSet<MegaCrit.Sts2.Core.Entities.Cards.CardKeyword>();
        }
    }

    /// <summary>
    /// Returns whether the card currently possesses the specified keyword/attribute.
    /// </summary>
    public static bool HasCardKeyword(CardModel card, MegaCrit.Sts2.Core.Entities.Cards.CardKeyword keyword)
    {
        if (card == null) return false;
        try
        {
            return card.Keywords != null && card.Keywords.Contains(keyword);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Returns all relevant CardKeyword values available in the game.
    /// </summary>
    public static MegaCrit.Sts2.Core.Entities.Cards.CardKeyword[] GetAllCardKeywords()
    {
        return new[]
        {
            MegaCrit.Sts2.Core.Entities.Cards.CardKeyword.Ethereal,
            MegaCrit.Sts2.Core.Entities.Cards.CardKeyword.Exhaust,
            MegaCrit.Sts2.Core.Entities.Cards.CardKeyword.Eternal,
            MegaCrit.Sts2.Core.Entities.Cards.CardKeyword.Unplayable,
            MegaCrit.Sts2.Core.Entities.Cards.CardKeyword.Retain,
            MegaCrit.Sts2.Core.Entities.Cards.CardKeyword.Innate,
            MegaCrit.Sts2.Core.Entities.Cards.CardKeyword.Sly
        };
    }

    private static readonly Dictionary<MegaCrit.Sts2.Core.Entities.Cards.CardKeyword, Texture2D> _keywordIconCache = new();

    /// <summary>
    /// Returns a distinct theme color for rendering keyword badges.
    /// </summary>
    public static Color GetKeywordBadgeColor(MegaCrit.Sts2.Core.Entities.Cards.CardKeyword keyword)
    {
        return keyword switch
        {
            MegaCrit.Sts2.Core.Entities.Cards.CardKeyword.Ethereal => new Color(0.35f, 0.85f, 1f),      // Cyan / Ghostly
            MegaCrit.Sts2.Core.Entities.Cards.CardKeyword.Exhaust => new Color(1f, 0.55f, 0.2f),       // Fiery Orange
            MegaCrit.Sts2.Core.Entities.Cards.CardKeyword.Eternal => new Color(1f, 0.85f, 0.25f),      // Gold / Eternal
            MegaCrit.Sts2.Core.Entities.Cards.CardKeyword.Unplayable => new Color(1f, 0.35f, 0.35f),   // Crimson / Red
            MegaCrit.Sts2.Core.Entities.Cards.CardKeyword.Retain => new Color(0.4f, 0.95f, 0.45f),     // Emerald Green
            MegaCrit.Sts2.Core.Entities.Cards.CardKeyword.Innate => new Color(0.85f, 0.45f, 1f),      // Magenta / Purple
            MegaCrit.Sts2.Core.Entities.Cards.CardKeyword.Sly => new Color(0.3f, 0.95f, 0.85f),        // Teal / Sly
            _ => new Color(0.8f, 0.8f, 0.8f)
        };
    }

    public static string GetKeywordTitle(CardKeyword keyword)
    {
        try
        {
            if (HoverTipFactory.FromKeyword(keyword) is HoverTip ht && !string.IsNullOrWhiteSpace(ht.Title))
            {
                return CleanBbCode(ht.Title);
            }
        }
        catch { }
        return keyword.ToString();
    }

    public static string GetKeywordDescription(CardKeyword keyword)
    {
        try
        {
            if (HoverTipFactory.FromKeyword(keyword) is HoverTip ht && !string.IsNullOrWhiteSpace(ht.Description))
            {
                return ht.Description.Trim();
            }
        }
        catch { }

        return keyword switch
        {
            CardKeyword.Ethereal => "If this card is still in your hand at the end of turn, Exhaust it.",
            CardKeyword.Exhaust => "Removed from your combat deck until the end of combat when played.",
            CardKeyword.Eternal => "Cannot be Exhausted or removed during combat.",
            CardKeyword.Unplayable => "This card cannot be played from your hand.",
            CardKeyword.Retain => "Stays in your hand at the end of your turn instead of being discarded.",
            CardKeyword.Innate => "Always starts in your opening hand on Turn 1.",
            CardKeyword.Sly => "Triggers or stays active when discarded or played cleanly.",
            _ => $"Card keyword: {keyword}."
        };
    }

    public static string GetKeywordFullTooltip(CardKeyword keyword)
    {
        string title = GetKeywordTitle(keyword);
        string desc = GetKeywordDescription(keyword);
        return $"[b]{title}[/b]\n[color=#99AAB5]Card Attribute / Keyword[/color]\n\n{desc}";
    }

    public static Texture2D GetKeywordIcon(CardKeyword keyword)
    {
        if (_keywordIconCache.TryGetValue(keyword, out var cached) && GodotObject.IsInstanceValid(cached))
        {
            return cached;
        }

        try
        {
            if (HoverTipFactory.FromKeyword(keyword) is HoverTip ht && ht.Icon != null)
            {
                _keywordIconCache[keyword] = ht.Icon;
                return ht.Icon;
            }
        }
        catch { }

        const int size = 20;
        Color accent = GetKeywordBadgeColor(keyword);
        Color bg = new(0.09f, 0.11f, 0.16f, 1f);
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        img.Fill(bg);

        for (int i = 1; i < size - 1; i++)
        {
            img.SetPixel(i, 0, accent);
            img.SetPixel(i, size - 1, accent);
            img.SetPixel(0, i, accent);
            img.SetPixel(size - 1, i, accent);
        }

        void Plot(int x, int y)
        {
            if (x >= 2 && x < size - 2 && y >= 2 && y < size - 2)
            {
                img.SetPixel(x, y, accent);
            }
        }

        switch (keyword)
        {
            case CardKeyword.Ethereal:
                // Hollow diamond
                for (int d = 0; d <= 5; d++)
                {
                    Plot(9 - d, 4 + d); Plot(10 + d, 4 + d);
                    Plot(9 - d, 15 - d); Plot(10 + d, 15 - d);
                }
                break;
            case CardKeyword.Exhaust:
                // Bold X
                for (int i = -4; i <= 4; i++)
                {
                    Plot(9 + i, 9 + i); Plot(10 + i, 9 + i);
                    Plot(9 + i, 10 - i); Plot(10 + i, 10 - i);
                }
                break;
            case CardKeyword.Eternal:
                // Concentric ring
                for (int x = 5; x <= 14; x++)
                {
                    Plot(x, 5); Plot(x, 6);
                    Plot(x, 13); Plot(x, 14);
                }
                for (int y = 5; y <= 14; y++)
                {
                    Plot(5, y); Plot(6, y);
                    Plot(13, y); Plot(14, y);
                }
                break;
            case CardKeyword.Unplayable:
                // Slash-bar across center
                for (int i = -5; i <= 5; i++)
                {
                    Plot(9 + i, 10 - i); Plot(10 + i, 10 - i);
                }
                for (int x = 6; x <= 13; x++) { Plot(x, 4); Plot(x, 15); }
                for (int y = 6; y <= 13; y++) { Plot(4, y); Plot(15, y); }
                break;
            case CardKeyword.Retain:
                // Shield / lock shape
                for (int x = 5; x <= 14; x++) { Plot(x, 5); Plot(x, 6); }
                for (int y = 6; y <= 12; y++) { Plot(5, y); Plot(6, y); Plot(13, y); Plot(14, y); }
                for (int i = 0; i <= 4; i++) { Plot(6 + i, 12 + i / 2); Plot(13 - i, 12 + i / 2); }
                break;
            case CardKeyword.Innate:
                // 4-point star
                for (int i = 4; i <= 15; i++) { Plot(9, i); Plot(10, i); Plot(i, 9); Plot(i, 10); }
                for (int d = -2; d <= 2; d++) { Plot(9 + d, 9 + d); Plot(9 + d, 10 - d); }
                break;
            default:
                // Chevron (Sly / fallback)
                for (int d = 0; d <= 5; d++)
                {
                    Plot(5 + d, 9 - d / 2); Plot(5 + d, 10 + d / 2);
                    Plot(6 + d, 9 - d / 2); Plot(6 + d, 10 + d / 2);
                }
                break;
        }

        var tex = ImageTexture.CreateFromImage(img);
        _keywordIconCache[keyword] = tex;
        return tex;
    }

    public static IReadOnlyList<RelicModel>? GetPlayerRelics()
    {
        try
        {
            var player = GetActivePlayer();
            var relics = player?.Relics;
            ModLogger.Verbose("GameHelper", $"GetPlayerRelics: count={relics?.Count ?? 0}");
            return relics;
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetPlayerRelics error: {ex.Message}");
            return null;
        }
    }

    public static List<string> GetPlayerRelicIds()
    {
        var result = new List<string>();
        try
        {
            var relics = GetPlayerRelics();
            if (relics != null)
            {
                foreach (var r in relics)
                {
                    if (r != null)
                    {
                        result.Add(r.GetType().Name);
                    }
                }
            }
            ModLogger.Verbose("GameHelper", $"GetPlayerRelicIds: retrieved {result.Count} IDs.");
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetPlayerRelicIds error: {ex.Message}");
        }
        return result;
    }

    public static RelicModel? FindCanonicalRelicModel(string relicId)
    {
        if (string.IsNullOrWhiteSpace(relicId)) return null;
        ModLogger.Verbose("GameHelper", $"FindCanonicalRelicModel: searching for relic '{relicId}'");

        try
        {
            if (ModelDb.AllRelics != null)
            {
                var match = ModelDb.AllRelics.FirstOrDefault(r => 
                    r != null && (
                        r.GetType().Name.Equals(relicId, StringComparison.OrdinalIgnoreCase) ||
                        r.Id.Entry.Equals(relicId, StringComparison.OrdinalIgnoreCase) ||
                        (!string.IsNullOrEmpty(r.Title.GetFormattedText()) && r.Title.GetFormattedText().Equals(relicId, StringComparison.OrdinalIgnoreCase))
                    ));
                if (match != null)
                {
                    ModLogger.Verbose("GameHelper", $"Found canonical relic in ModelDb.AllRelics: {match.GetType().Name}");
                    return match;
                }
            }
        }
        catch { }

        try
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            foreach (var asm in assemblies)
            {
                Type[] types;
                try { types = asm.GetTypes(); } catch { continue; }
                foreach (var t in types)
                {
                    if (typeof(RelicModel).IsAssignableFrom(t) && !t.IsAbstract && 
                        (t.Name.Equals(relicId, StringComparison.OrdinalIgnoreCase) || 
                         t.Name.Replace("Relic", "").Equals(relicId, StringComparison.OrdinalIgnoreCase)))
                    {
                        if (t.Namespace?.Contains("Mocks") != true)
                        {
                            try
                            {
                                var instance = Activator.CreateInstance(t) as RelicModel;
                                ModLogger.Verbose("GameHelper", $"Created canonical relic from assembly type: {t.Name}");
                                return instance;
                            }
                            catch { }
                        }
                    }
                }
            }
        }
        catch { }

        ModLogger.Verbose("GameHelper", $"FindCanonicalRelicModel: relic '{relicId}' not found.");
        return null;
    }

    public sealed class OrbInfo
    {
        public string Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public string TypeName { get; }
        public OrbModel? CanonicalInstance { get; }

        public OrbInfo(string id, string displayName, string description, string typeName, OrbModel? canonicalInstance)
        {
            Id = id;
            DisplayName = displayName;
            Description = description;
            TypeName = typeName;
            CanonicalInstance = canonicalInstance;
        }
    }

    private static List<OrbInfo>? _cachedOrbInfos;

    public static List<OrbInfo> GetAllOrbInfos(bool forceRefresh = false)
    {
        if (!forceRefresh && _cachedOrbInfos != null && _cachedOrbInfos.Count > 0)
        {
            return _cachedOrbInfos;
        }

        ModLogger.Verbose("GameHelper", "GetAllOrbInfos: scanning ModelDb and assemblies for orbs...");
        var dict = new Dictionary<string, OrbInfo>(StringComparer.OrdinalIgnoreCase);

        try
        {
            if (ModelDb.Orbs != null)
            {
                foreach (var orb in ModelDb.Orbs)
                {
                    if (orb == null) continue;
                    string typeName = orb.GetType().Name;
                    string entryId = orb.Id.Entry ?? ConvertPascalToScreamingSnake(typeName);
                    string rawTitle = orb.Title?.GetFormattedText() ?? "";
                    string title = !string.IsNullOrWhiteSpace(rawTitle) ? CleanBbCode(rawTitle) : FormatPascalOrSnakeToWords(typeName);
                    string desc = "";
                    try { desc = CleanBbCode(ResolveDynamicVariables(orb.Description?.GetFormattedText() ?? "", orb)); } catch { }

                    dict[typeName] = new OrbInfo(entryId, title, desc, typeName, orb);
                }
            }
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"ModelDb orb scan notice: {ex.Message}");
        }

        try
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = asm.GetTypes(); }
                catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(t => t != null).ToArray()!; }

                foreach (var t in types)
                {
                    if (t != null && !t.IsAbstract && typeof(OrbModel).IsAssignableFrom(t) &&
                        t.Namespace?.Contains("Mocks") != true && !t.Name.Contains("Mock"))
                    {
                        if (!dict.ContainsKey(t.Name))
                        {
                            OrbModel? instance = null;
                            try { instance = ModelDb.DebugOrb(t); } catch { }
                            if (instance == null)
                            {
                                try { instance = Activator.CreateInstance(t) as OrbModel; } catch { }
                            }
                            string entryId = instance?.Id.Entry ?? ConvertPascalToScreamingSnake(t.Name);
                            string rawTitle = instance?.Title?.GetFormattedText() ?? "";
                            string title = !string.IsNullOrWhiteSpace(rawTitle) ? CleanBbCode(rawTitle) : FormatPascalOrSnakeToWords(t.Name);
                            string desc = "";
                            if (instance != null)
                            {
                                try { desc = CleanBbCode(ResolveDynamicVariables(instance.Description?.GetFormattedText() ?? "", instance)); } catch { }
                            }
                            dict[t.Name] = new OrbInfo(entryId, title, desc, t.Name, instance);
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            ModLogger.Error("Failed to scan assemblies for OrbModel types.", ex);
        }

        _cachedOrbInfos = dict.Values.OrderBy(o => o.DisplayName).ToList();
        return _cachedOrbInfos;
    }

    public static OrbModel? FindCanonicalOrbModel(string idOrName)
    {
        if (string.IsNullOrWhiteSpace(idOrName)) return null;
        string clean = idOrName.Trim();

        var match = GetAllOrbInfos().FirstOrDefault(o =>
            o.TypeName.Equals(clean, StringComparison.OrdinalIgnoreCase) ||
            o.Id.Equals(clean, StringComparison.OrdinalIgnoreCase) ||
            o.DisplayName.Equals(clean, StringComparison.OrdinalIgnoreCase) ||
            o.TypeName.Replace("Orb", "").Equals(clean, StringComparison.OrdinalIgnoreCase));

        if (match?.CanonicalInstance != null)
        {
            return match.CanonicalInstance;
        }

        try
        {
            var id = new ModelId("ORB", clean.ToUpperInvariant());
            var found = ModelDb.GetByIdOrNull<OrbModel>(id);
            if (found != null) return found;
        }
        catch { }

        return null;
    }

    public sealed class EncounterInfo
    {
        public string Id { get; }
        public string DisplayName { get; }
        public string TypeName { get; }
        public RoomType RoomType { get; }
        public bool IsWeak { get; }
        public EncounterModel? CanonicalInstance { get; }

        public EncounterInfo(string id, string displayName, string typeName, RoomType roomType, bool isWeak, EncounterModel? canonicalInstance)
        {
            Id = id;
            DisplayName = displayName;
            TypeName = typeName;
            RoomType = roomType;
            IsWeak = isWeak;
            CanonicalInstance = canonicalInstance;
        }
    }

    private static List<EncounterInfo>? _cachedEncounterInfos;

    public static List<EncounterInfo> GetAllEncounterInfos(bool forceRefresh = false)
    {
        if (!forceRefresh && _cachedEncounterInfos != null && _cachedEncounterInfos.Count > 0)
        {
            return _cachedEncounterInfos;
        }

        ModLogger.Verbose("GameHelper", "GetAllEncounterInfos: scanning ModelDb and assemblies for encounters...");
        var dict = new Dictionary<string, EncounterInfo>(StringComparer.OrdinalIgnoreCase);

        try
        {
            if (ModelDb.AllEncounters != null)
            {
                foreach (var enc in ModelDb.AllEncounters)
                {
                    if (enc == null) continue;
                    string typeName = enc.GetType().Name;
                    if (typeName.Contains("Deprecated") || typeName.Contains("Mock")) continue;
                    string entryId = enc.Id.Entry ?? ConvertPascalToScreamingSnake(typeName);
                    string rawTitle = "";
                    try { rawTitle = enc.Title?.GetFormattedText() ?? ""; } catch { }
                    string title = !string.IsNullOrWhiteSpace(rawTitle) ? CleanBbCode(rawTitle) : FormatPascalOrSnakeToWords(typeName);
                    dict[typeName] = new EncounterInfo(entryId, title, typeName, enc.RoomType, enc.IsWeak, enc);
                }
            }
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"ModelDb encounter scan notice: {ex.Message}");
        }

        try
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = asm.GetTypes(); }
                catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(t => t != null).ToArray()!; }

                foreach (var t in types)
                {
                    if (t != null && !t.IsAbstract && typeof(EncounterModel).IsAssignableFrom(t) &&
                        t.Namespace?.Contains("Mocks") != true && !t.Name.Contains("Mock") && !t.Name.Contains("Deprecated"))
                    {
                        if (!dict.ContainsKey(t.Name))
                        {
                            EncounterModel? instance = null;
                            try { instance = Activator.CreateInstance(t) as EncounterModel; } catch { }
                            string entryId = instance?.Id.Entry ?? ModelDb.GetEntry(t) ?? ConvertPascalToScreamingSnake(t.Name);
                            string rawTitle = "";
                            try { rawTitle = instance?.Title?.GetFormattedText() ?? ""; } catch { }
                            string title = !string.IsNullOrWhiteSpace(rawTitle) ? CleanBbCode(rawTitle) : FormatPascalOrSnakeToWords(t.Name);
                            RoomType roomType = instance?.RoomType ?? RoomType.Monster;
                            bool isWeak = instance?.IsWeak ?? false;
                            dict[t.Name] = new EncounterInfo(entryId, title, t.Name, roomType, isWeak, instance);
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            ModLogger.Error("Failed to scan assemblies for EncounterModel types.", ex);
        }

        _cachedEncounterInfos = dict.Values.OrderBy(e => e.RoomType).ThenBy(e => e.DisplayName).ToList();
        return _cachedEncounterInfos;
    }

    public static EncounterModel? FindCanonicalEncounterModel(string idOrName)
    {
        if (string.IsNullOrWhiteSpace(idOrName)) return null;
        string clean = idOrName.Trim();

        var match = GetAllEncounterInfos().FirstOrDefault(e =>
            e.TypeName.Equals(clean, StringComparison.OrdinalIgnoreCase) ||
            e.Id.Equals(clean, StringComparison.OrdinalIgnoreCase) ||
            e.DisplayName.Equals(clean, StringComparison.OrdinalIgnoreCase));

        if (match?.CanonicalInstance != null)
        {
            return match.CanonicalInstance;
        }

        try
        {
            var id = new ModelId("ENCOUNTER", clean.ToUpperInvariant());
            var found = ModelDb.GetByIdOrNull<EncounterModel>(id);
            if (found != null) return found;
        }
        catch { }

        return null;
    }

    public static RelicModel? CreateRelicForPlayer(RelicModel canonical, Player? player = null)
    {
        if (canonical == null) return null;
        player ??= GetActivePlayer();
        ModLogger.Verbose("GameHelper", $"CreateRelicForPlayer: canonical={canonical.GetType().Name}, player={player?.GetType().Name ?? "null"}");

        try
        {
            var mutable = canonical.ToMutable();
            if (mutable != null)
            {
                ModLogger.Verbose("GameHelper", "Created relic via canonical.ToMutable.");
                return mutable;
            }
        }
        catch { }

        try
        {
            var clone = (RelicModel)canonical.ClonePreservingMutability();
            if (clone != null && !clone.IsCanonical)
            {
                ModLogger.Verbose("GameHelper", "Created relic via canonical.ClonePreservingMutability.");
                return clone;
            }
        }
        catch { }

        try
        {
            var inst = Activator.CreateInstance(canonical.GetType()) as RelicModel;
            ModLogger.Verbose("GameHelper", "Created relic via Activator.CreateInstance fallback.");
            return inst;
        }
        catch { }

        return null;
    }

}
