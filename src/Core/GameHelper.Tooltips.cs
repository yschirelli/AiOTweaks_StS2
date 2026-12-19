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
    private static readonly Dictionary<Type, (PropertyInfo? DynamicVars, PropertyInfo? CanonicalVars, PropertyInfo? CanonicalInstance)> ModelVarPropsCache = new();
    private static readonly Dictionary<Type, (PropertyInfo? PortraitPath, MethodInfo? GetPortraitPath)> CardPortraitMemberCache = new();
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

    public static bool IsValidTexture([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] Texture2D? tex)
    {
        return tex != null && GodotObject.IsInstanceValid(tex);
    }

    public static Texture2D? GetPotionIcon(PotionModel? potion)
    {
        if (potion == null) return null;
        try
        {
            if (IsValidTexture(potion.Image)) return potion.Image;
            if (IsValidTexture(potion.Outline)) return potion.Outline;

            if (!string.IsNullOrEmpty(potion.ImagePath))
            {
                try { var t = GD.Load<Texture2D>(potion.ImagePath); if (IsValidTexture(t)) return t; } catch { }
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
            if (IsValidTexture(power.Icon)) return power.Icon;
            if (IsValidTexture(power.BigIcon)) return power.BigIcon;

            if (!string.IsNullOrEmpty(power.IconPath))
            {
                try { var t = GD.Load<Texture2D>(power.IconPath); if (IsValidTexture(t)) return t; } catch { }
            }
            if (!string.IsNullOrEmpty(power.PackedIconPath))
            {
                try { var t = GD.Load<Texture2D>(power.PackedIconPath); if (IsValidTexture(t)) return t; } catch { }
            }
            if (!string.IsNullOrEmpty(power.ResolvedBigIconPath))
            {
                try { var t = GD.Load<Texture2D>(power.ResolvedBigIconPath); if (IsValidTexture(t)) return t; } catch { }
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

    public static string FormatBbCodeForGodot(string? text) => TextFormatting.FormatBbCodeForGodot(text);

    public static string CleanBbCode(string? text) => TextFormatting.CleanBbCode(text);

    private static (PropertyInfo? DynamicVars, PropertyInfo? CanonicalVars, PropertyInfo? CanonicalInstance) GetModelVarProps(Type type)
    {
        if (!ModelVarPropsCache.TryGetValue(type, out var props))
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            props = (
                type.GetProperty("DynamicVars", flags),
                type.GetProperty("CanonicalVars", flags),
                type.GetProperty("CanonicalInstance", flags)
            );
            ModelVarPropsCache[type] = props;
        }
        return props;
    }

    public static Dictionary<string, decimal> ExtractModelVariables(AbstractModel? model)
    {
        var dict = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        if (model == null) return dict;

        var (dvarsProp, canVarsProp, canInstProp) = GetModelVarProps(model.GetType());

        try
        {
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
            // Canonical events (Owner == null) crash in AncientEventModel/WuppyInTrouble InitialDescription when a run is in progress.
            MegaCrit.Sts2.Core.Localization.LocString? initLoc = ev.Owner != null
                ? ev.InitialDescription
                : (!string.IsNullOrEmpty(ev.Id.Entry)
                    ? new MegaCrit.Sts2.Core.Localization.LocString(ev.LocTable, $"{ev.Id.Entry}.pages.INITIAL.description")
                    : null);
            string initDesc = FormatEventLocString(initLoc, ev);
            if (!string.IsNullOrWhiteSpace(initDesc)) return initDesc;

            string desc = FormatEventLocString(ev.Description, ev);
            if (!string.IsNullOrWhiteSpace(desc)) return desc;

            foreach (var prop in ev.GetType().GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                if (prop.Name.Equals("InitialDescription", StringComparison.OrdinalIgnoreCase) ||
                    prop.Name.Equals("Description", StringComparison.OrdinalIgnoreCase) ||
                    prop.GetIndexParameters().Length > 0)
                    continue;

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
                        if (options == null && ev.Owner != null)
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

    public static string ConvertPascalToScreamingSnake(string input) => TextFormatting.ConvertPascalToScreamingSnake(input);

    public static string FormatPascalOrSnakeToWords(string input) => TextFormatting.FormatPascalOrSnakeToWords(input);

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
                int baseCost = card.EnergyCost.GetWithModifiers(MegaCrit.Sts2.Core.Entities.Cards.CostModifiers.None);
                string energyCostText = card.EnergyCost.CostsX
                    ? "X"
                    : (card.EnergyCost.HasLocalModifiers
                        ? card.EnergyCost.GetResolved().ToString()
                        : (baseCost >= 0 ? baseCost.ToString() : "Unplayable"));
                sb.AppendLine($"[color=#87CEEB]Cost: {energyCostText}[/color]");
            }
            if (card.HasStarCostX)
            {
                sb.AppendLine("[color=#EFC851]Stars: X[/color]");
            }
            else if (card.CurrentStarCost > 0 || card.CanonicalStarCost > 0)
            {
                sb.AppendLine($"[color=#EFC851]Stars: {(card.CurrentStarCost >= 0 ? card.CurrentStarCost : card.CanonicalStarCost)}[/color]");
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
            if (IsValidTexture(relic.Icon)) return relic.Icon;
            if (IsValidTexture(relic.BigIcon)) return relic.BigIcon;
            if (!string.IsNullOrEmpty(relic.IconPath))
            {
                try { var t = GD.Load<Texture2D>(relic.IconPath); if (IsValidTexture(t)) return t; } catch {}
            }
            if (!string.IsNullOrEmpty(relic.PackedIconPath))
            {
                try { var t = GD.Load<Texture2D>(relic.PackedIconPath); if (IsValidTexture(t)) return t; } catch {}
            }
        }
        catch { }
        return null;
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

    public static Texture2D? GetEnchantmentIcon(EnchantmentModel? enchantment)
    {
        if (enchantment == null) return null;
        try
        {
            if (IsValidTexture(enchantment.Icon)) return enchantment.Icon;

            foreach (string? path in new[] { enchantment.IconPath, enchantment.IntendedIconPath })
            {
                if (!string.IsNullOrEmpty(path))
                {
                    try
                    {
                        var tex = GD.Load<Texture2D>(path);
                        if (IsValidTexture(tex)) return tex;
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

    public static string? GetCardPortraitPath(string cardId)
    {
        try
        {
            if (GetCanonicalCardIndex().TryGetValue(cardId, out var model) && model != null)
            {
                var type = model.GetType();
                if (!CardPortraitMemberCache.TryGetValue(type, out var members))
                {
                    const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                    members = (type.GetProperty("PortraitPath", flags), type.GetMethod("GetPortraitPath", flags));
                    CardPortraitMemberCache[type] = members;
                }
                if (members.PortraitPath != null) return members.PortraitPath.GetValue(model) as string;
                if (members.GetPortraitPath != null) return members.GetPortraitPath.Invoke(model, null) as string;
            }
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"GetCardPortraitPath error: {ex.Message}");
        }
        return null;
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
            if (HoverTipFactory.FromKeyword(keyword) is HoverTip ht && IsValidTexture(ht.Icon))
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

}
