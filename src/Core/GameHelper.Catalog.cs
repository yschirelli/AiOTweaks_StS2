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
    private static List<string>? _cachedPowerIds;
    private static List<string>? _cachedOrbIds;
    private static List<string>? _cachedEncounterIds;
    private static Dictionary<string, RelicModel>? _canonicalRelicIndex;
    private static Dictionary<string, CardModel>? _canonicalCardIndex;


    public static List<string> GetAllRelicIds(bool forceRefresh = false)
    {
        if (!forceRefresh && _cachedRelicIds != null && _cachedRelicIds.Count > 0)
        {
            ModLogger.Verbose("GameHelper", $"GetAllRelicIds: returning {_cachedRelicIds.Count} cached relic IDs.");
            return _cachedRelicIds;
        }

        _canonicalRelicIndex = null;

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

        _canonicalCardIndex = null;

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
        if (!AIOTweaks.Hooks.RunTweaksSaveManager.HasActiveRunSnapshot)
        {
            ConfigManager.Current.PreRunTweaks.PotionSlots = slots;
        }
        if (AIOTweaks.Hooks.RunTweaksSaveManager.ActiveSnapshot?.PreRunTweaks != null)
        {
            AIOTweaks.Hooks.RunTweaksSaveManager.ActiveSnapshot.PreRunTweaks.PotionSlots = slots;
            if (slots != 3 || AIOTweaks.Hooks.RunTweaksSaveManager.IsCustomRun(AIOTweaks.Hooks.RunTweaksSaveManager.ActiveSnapshot.PreRunTweaks))
            {
                AIOTweaks.Hooks.RunTweaksSaveManager.EnsureActiveRunMarkedCustomIfNeeded();
            }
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
        _cachedPowerIds = null;
        return _cachedPowerInfos;
    }

    public static List<string> GetAllPowerIds(bool forceRefresh = false)
    {
        if (!forceRefresh && _cachedPowerIds != null && _cachedPowerIds.Count > 0)
        {
            return _cachedPowerIds;
        }
        _cachedPowerIds = GetAllPowerInfos(forceRefresh).Select(p => p.TypeName).ToList();
        return _cachedPowerIds;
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
        if (!forceRefresh && _cachedEventIds is { Count: > 0 })
        {
            return _cachedEventIds;
        }
        GetAllEventInfos(forceRefresh);
        return _cachedEventIds ?? new List<string>();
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
                Type? type = null;
                try
                {
                    type = asm.GetType($"MegaCrit.Sts2.Core.Models.Events.{clean}") ??
                           asm.GetType($"MegaCrit.Sts2.Core.Models.Events.Mocks.{clean}");
                    if (type == null)
                    {
                        Type?[] types;
                        try { types = asm.GetTypes(); }
                        catch (ReflectionTypeLoadException ex) { types = ex.Types; }
                        type = types.FirstOrDefault(t => t != null && typeof(EventModel).IsAssignableFrom(t) && !t.IsAbstract &&
                            (t.Name.Equals(clean, StringComparison.OrdinalIgnoreCase) || (ModelDb.GetEntry(t) ?? "").Equals(upper, StringComparison.OrdinalIgnoreCase)));
                    }
                }
                catch { continue; }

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

    private static Dictionary<string, CardModel> GetCanonicalCardIndex()
    {
        if (_canonicalCardIndex != null) return _canonicalCardIndex;

        var index = new Dictionary<string, CardModel>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (ModelDb.AllCards != null)
            {
                foreach (var c in ModelDb.AllCards)
                {
                    if (c == null) continue;
                    index.TryAdd(c.GetType().Name, c);
                    index.TryAdd(c.Id.Entry, c);
                }
                foreach (var c in ModelDb.AllCards)
                {
                    if (c == null || string.IsNullOrEmpty(c.Title)) continue;
                    index.TryAdd(c.Title, c);
                }
            }
        }
        catch { }

        if (index.Count > 0)
        {
            _canonicalCardIndex = index;
        }
        return index;
    }

    public static CardModel? FindCanonicalCardModel(string cardId)
    {
        if (string.IsNullOrWhiteSpace(cardId)) return null;
        ModLogger.Verbose("GameHelper", $"FindCanonicalCardModel: searching for card '{cardId}'");

        if (GetCanonicalCardIndex().TryGetValue(cardId, out var indexedMatch))
        {
            ModLogger.Verbose("GameHelper", $"Found canonical card model in index: {indexedMatch.GetType().Name}");
            return indexedMatch;
        }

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

    private static Dictionary<string, RelicModel> GetCanonicalRelicIndex()
    {
        if (_canonicalRelicIndex != null) return _canonicalRelicIndex;

        var index = new Dictionary<string, RelicModel>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (ModelDb.AllRelics != null)
            {
                foreach (var r in ModelDb.AllRelics)
                {
                    if (r == null) continue;
                    index.TryAdd(r.GetType().Name, r);
                    index.TryAdd(r.Id.Entry, r);
                }
                foreach (var r in ModelDb.AllRelics)
                {
                    if (r == null) continue;
                    string title = r.Title.GetFormattedText();
                    if (!string.IsNullOrEmpty(title))
                    {
                        index.TryAdd(title, r);
                    }
                }
            }
        }
        catch { }

        if (index.Count > 0)
        {
            _canonicalRelicIndex = index;
        }
        return index;
    }

    public static RelicModel? FindCanonicalRelicModel(string relicId)
    {
        if (string.IsNullOrWhiteSpace(relicId)) return null;
        ModLogger.Verbose("GameHelper", $"FindCanonicalRelicModel: searching for relic '{relicId}'");

        if (GetCanonicalRelicIndex().TryGetValue(relicId, out var indexedMatch))
        {
            ModLogger.Verbose("GameHelper", $"Found canonical relic in index: {indexedMatch.GetType().Name}");
            return indexedMatch;
        }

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
        _cachedOrbIds = null;
        return _cachedOrbInfos;
    }

    public static List<string> GetAllOrbIds(bool forceRefresh = false)
    {
        if (!forceRefresh && _cachedOrbIds != null && _cachedOrbIds.Count > 0)
        {
            return _cachedOrbIds;
        }
        _cachedOrbIds = GetAllOrbInfos(forceRefresh).Select(o => o.Id).ToList();
        return _cachedOrbIds;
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
        _cachedEncounterIds = null;
        return _cachedEncounterInfos;
    }

    public static List<string> GetAllEncounterIds(bool forceRefresh = false)
    {
        if (!forceRefresh && _cachedEncounterIds != null && _cachedEncounterIds.Count > 0)
        {
            return _cachedEncounterIds;
        }
        _cachedEncounterIds = GetAllEncounterInfos(forceRefresh).Select(e => e.Id).ToList();
        return _cachedEncounterIds;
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
