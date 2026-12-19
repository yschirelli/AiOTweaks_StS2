using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using AIOTweaks.Core;
using AIOTweaks.Core.Logging;
using AIOTweaks.Core.State;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace AIOTweaks.Cheats;

/// <summary>
/// Atomic director for inspecting, granting, and removing relics at runtime.
/// Directly grants relics via RelicCmd to properly initialize hooks and UI icons.
/// </summary>
public static class RelicDirector
{
    public static event Action? OnRelicsChanged;
    private static readonly MethodInfo? InvokeDisplayAmountChangedMethod =
        typeof(RelicModel).GetMethod("InvokeDisplayAmountChanged", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

    /// <summary>
    /// Adds a relic directly to the active player's inventory.
    /// Uses RelicCmd.Obtain to properly initialize relic hooks, state, and NRelicInventory UI nodes.
    /// </summary>
    public static bool AddRelic(string relicId, int counter = 0)
    {
        ModLogger.Verbose("RelicDirector", $"AddRelic called: relicId='{relicId}', counter={counter}");
        if (string.IsNullOrWhiteSpace(relicId))
        {
            ModLogger.Warn("Cannot add relic with null or empty ID.");
            return false;
        }

        if (relicId.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            ModLogger.Verbose("RelicDirector", "AddRelic: Batch adding all available relics to inventory...");
            var player = GameHelper.GetActivePlayer();
            if (player == null)
            {
                ModLogger.Warn("No active player run detected; cannot add all relics.");
                return false;
            }
            var allRelics = GameHelper.GetAllRelicIds();
            TaskHelper.RunSafely(ObtainAllRelicsAsync(allRelics, player, counter));
            return true;
        }

        try
        {
            var player = GameHelper.GetActivePlayer();
            var canonical = GameHelper.FindCanonicalRelicModel(relicId);
            ModLogger.Verbose("RelicDirector", $"Player resolved: {player != null}, Canonical relic model resolved: {canonical?.GetType().Name ?? "null"}");

            if (player != null && canonical != null)
            {
                var relicInstance = GameHelper.CreateRelicForPlayer(canonical, player);
                if (relicInstance != null)
                {
                    if (counter > 0)
                    {
                        SetRelicCounter(relicInstance, counter);
                    }

                    // RelicCmd.Obtain correctly attaches to player, sets up hooks, and fires RelicObtained for NRelicInventory
                    ModLogger.Verbose("RelicDirector", $"Calling RelicCmd.Obtain for '{relicInstance.GetType().Name}'...");
                    TaskHelper.RunSafely(ObtainRelicAsync(relicInstance, player, canonical.GetType().Name));
                    return true;
                }
            }

            // Fallback: If player not yet in an active run, we cannot add the relic
            ModLogger.Warn($"No active player run detected; cannot add relic '{relicId}'.");
            return false;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to add relic '{relicId}'", ex);
            return false;
        }
    }

    /// <summary>
    /// Removes a relic from the active player's inventory by type name, entry ID, or title.
    /// Uses RelicCmd.Remove to properly deactivate hooks and clean up NRelicInventory UI nodes.
    /// </summary>
    public static bool RemoveRelic(string relicId)
    {
        ModLogger.Verbose("RelicDirector", $"RemoveRelic called: relicId='{relicId}'");
        if (string.IsNullOrWhiteSpace(relicId))
        {
            ModLogger.Warn("Cannot remove relic with null or empty ID.");
            return false;
        }

        var player = GameHelper.GetActivePlayer();

        if (relicId.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            ModLogger.Verbose("RelicDirector", "RemoveRelic: Removing ALL relics from player inventory...");
            if (player?.Relics != null)
            {
                var allPlayerRelics = player.Relics.ToList();
                TaskHelper.RunSafely(RemoveAllRelicsAsync(allPlayerRelics));
                return true;
            }
            return false;
        }

        try
        {
            if (player != null && player.Relics != null)
            {
                var matchingRelic = player.Relics.FirstOrDefault(r => 
                    r != null && (
                        r.GetType().Name.Equals(relicId, StringComparison.OrdinalIgnoreCase) ||
                        r.Id.Entry.Equals(relicId, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(r.Title?.GetFormattedText(), relicId, StringComparison.OrdinalIgnoreCase)
                    ));

                if (matchingRelic != null)
                {
                    ModLogger.Verbose("RelicDirector", $"Found matching relic in inventory: {matchingRelic.GetType().Name}. Calling RelicCmd.Remove...");
                    TaskHelper.RunSafely(RemoveRelicAsync(matchingRelic, player));
                    return true;
                }
                else
                {
                    ModLogger.Warn($"Relic '{relicId}' was not found in player's current relics ({player.Relics.Count} checked).");
                    return false;
                }
            }

            ModLogger.Warn($"Cannot remove relic '{relicId}': player or player.Relics is null.");
            return false;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to remove relic '{relicId}'", ex);
            return false;
        }
    }

    public static int AddRelics(IReadOnlyList<string> relicIds, int counter = 0)
    {
        if (relicIds == null || relicIds.Count == 0) return 0;
        var player = GameHelper.GetActivePlayer();
        if (player == null)
        {
            ModLogger.Warn("No active player run detected; cannot add selected relics.");
            return 0;
        }

        var validIds = relicIds.Where(id => !string.IsNullOrWhiteSpace(id)).ToList();
        if (validIds.Count == 0) return 0;

        TaskHelper.RunSafely(ObtainAllRelicsAsync(validIds, player, counter));
        return validIds.Count;
    }

    public static int RemoveRelics(IReadOnlyList<RelicModel> relics)
    {
        if (relics == null || relics.Count == 0) return 0;
        var player = GameHelper.GetActivePlayer();
        if (player?.Relics == null)
        {
            ModLogger.Warn("Cannot remove selected relics: no active player relics found.");
            return 0;
        }

        var owned = new HashSet<RelicModel>(player.Relics);
        var toRemove = relics.Where(r => r != null && owned.Contains(r)).Distinct().ToList();
        if (toRemove.Count == 0) return 0;

        TaskHelper.RunSafely(RemoveAllRelicsAsync(toRemove));
        return toRemove.Count;
    }

    private static async Task ObtainRelicAsync(RelicModel relicInstance, Player player, string resName)
    {
        try
        {
            await RelicCmd.Obtain(relicInstance, player, -1);
            ModLogger.Info($"Relic '{resName}' successfully obtained via RelicCmd.Obtain. (Player relics count: {player.Relics.Count})");
            OnRelicsChanged?.Invoke();
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Async RelicCmd.Obtain failed for '{resName}'", ex);
        }
    }

    private static async Task RemoveRelicAsync(RelicModel relic, Player player)
    {
        string rName = relic.GetType().Name;
        try
        {
            await RelicCmd.Remove(relic);
            ModLogger.Info($"Relic '{rName}' successfully removed via RelicCmd.Remove. (Remaining: {player.Relics.Count})");
            OnRelicsChanged?.Invoke();
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Async RelicCmd.Remove failed for '{rName}'", ex);
        }
    }

    private static async Task ObtainAllRelicsAsync(System.Collections.Generic.IReadOnlyList<string> relicIds, Player player, int counter)
    {
        int obtained = 0;
        foreach (var relicId in relicIds)
        {
            try
            {
                var canonical = GameHelper.FindCanonicalRelicModel(relicId);
                var relicInstance = canonical != null ? GameHelper.CreateRelicForPlayer(canonical, player) : null;
                if (relicInstance == null) continue;

                if (counter > 0)
                {
                    SetRelicCounter(relicInstance, counter);
                }

                await RelicCmd.Obtain(relicInstance, player, -1);
                obtained++;
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"Error obtaining relic '{relicId}': {ex.Message}");
            }
        }
        ModLogger.Info($"Batch obtained {obtained} relics via RelicCmd.Obtain.");
        OnRelicsChanged?.Invoke();
    }

    private static async Task RemoveAllRelicsAsync(System.Collections.Generic.List<RelicModel> relics)
    {
        foreach (var r in relics)
        {
            try
            {
                await RelicCmd.Remove(r);
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"Error removing relic '{r?.GetType().Name}': {ex.Message}");
            }
        }
        ModLogger.Info("All player relics removed via RelicCmd.Remove.");
        OnRelicsChanged?.Invoke();
    }

    public static bool CanEditRelicCounter(RelicModel? relic)
    {
        if (relic == null || !OverridesDisplayAmount(relic) || FindCounterMember(relic) == null)
        {
            return false;
        }

        return relic.ShowCounter ||
               relic.IsUsedUp ||
               relic.Status == RelicStatus.Disabled ||
               GetCountdownRelicSpec(relic) != null ||
               HasSavedIntProperty(relic);
    }

    private static bool OverridesDisplayAmount(RelicModel relic)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        return relic.GetType().GetProperty(nameof(RelicModel.DisplayAmount), flags) != null;
    }

    private static bool HasSavedIntProperty(RelicModel relic)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        return relic.GetType().GetProperties(flags).Any(p =>
            p.PropertyType == typeof(int) &&
            p.CanRead &&
            p.CanWrite &&
            p.GetIndexParameters().Length == 0 &&
            p.IsDefined(typeof(SavedPropertyAttribute), inherit: true));
    }

    public static bool SetRelicCounter(RelicModel? relic, int value)
    {
        if (relic == null) return false;
        var member = FindCounterMember(relic);
        if (member == null) return false;

        int safeValue = Math.Max(0, value);
        try
        {
            if (relic is MegaCrit.Sts2.Core.Models.Relics.Wuppy wuppy)
            {
                int hp = Math.Max(1, safeValue);
                wuppy.MaxHp = hp;
                wuppy.CurrentHp = hp;
                if (wuppy.CombatWuppy != null && !wuppy.CombatWuppy.IsDead)
                {
                    wuppy.CombatWuppy.SetMaxHpInternal(hp);
                    wuppy.CombatWuppy.SetCurrentHpInternal(hp);
                }
                InvokeDisplayAmountChangedMethod?.Invoke(relic, null);
                ModLogger.Info($"Set Wuppy HP/counter to {hp}.");
                return true;
            }

            const BindingFlags invokeFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            Type relicType = relic.GetType();
            int valueToWrite = safeValue;
            if (GetCountdownRelicSpec(relic) is { } countdownSpec)
            {
                member = relicType.GetProperty(countdownSpec.PropertyName, invokeFlags) ?? member;
                valueToWrite = ModMath.ComputeCountdownRawValue(countdownSpec.BaseTotal, safeValue);

                if (relic is MegaCrit.Sts2.Core.Models.Relics.WongosMysteryTicket && safeValue > 0)
                {
                    relicType
                        .GetProperty("GaveRelic", invokeFlags)
                        ?.SetValue(relic, false);
                }
            }

            if (member is PropertyInfo prop)
            {
                prop.SetValue(relic, valueToWrite);
            }
            else if (member is FieldInfo field)
            {
                field.SetValue(relic, valueToWrite);
            }
            else
            {
                return false;
            }

            if (safeValue > 0 && relic.Status == RelicStatus.Disabled)
            {
                relic.Status = RelicStatus.Normal;
            }

            try
            {
                var updateDisplay = relicType.GetMethod("UpdateDisplay", invokeFlags, null, Type.EmptyTypes, null);
                updateDisplay?.Invoke(relic, null);
            }
            catch { }
            try
            {
                var checkUsedUp = relicType.GetMethod("CheckIfUsedUp", invokeFlags, null, Type.EmptyTypes, null);
                checkUsedUp?.Invoke(relic, null);
            }
            catch { }

            InvokeDisplayAmountChangedMethod?.Invoke(relic, null);
            ModLogger.Info($"Set counter of relic '{relicType.Name}' to {safeValue}.");
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to set counter for relic '{relic.GetType().Name}'", ex);
            return false;
        }
    }

    private static (string PropertyName, int BaseTotal)? GetCountdownRelicSpec(RelicModel relic) => relic switch
    {
        MegaCrit.Sts2.Core.Models.Relics.WingedBoots => ("TimesUsed", 3),
        MegaCrit.Sts2.Core.Models.Relics.SilverCrucible => ("TimesUsed", 3),
        MegaCrit.Sts2.Core.Models.Relics.WongosMysteryTicket => ("CombatsFinished", 5),
        _ => null
    };

    private static MemberInfo? FindCounterMember(RelicModel relic)
    {
        try
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            Type type = relic.GetType();
            if (GetCountdownRelicSpec(relic) is { } countdownSpec)
            {
                var explicitProp = type.GetProperty(countdownSpec.PropertyName, flags);
                if (explicitProp != null) return explicitProp;
            }

            int display = relic.DisplayAmount;

            static object? SafeGetValue(Func<object?> getter)
            {
                try { return getter(); } catch { return null; }
            }

            var savedProps = type.GetProperties(flags)
                .Where(p => p.PropertyType == typeof(int) &&
                            p.CanRead &&
                            p.CanWrite &&
                            p.GetIndexParameters().Length == 0 &&
                            p.IsDefined(typeof(SavedPropertyAttribute), inherit: true))
                .ToList();
            if (savedProps.Count > 0)
            {
                return savedProps.FirstOrDefault(p => Equals(SafeGetValue(() => p.GetValue(relic)), display)) ?? savedProps[0];
            }

            var declaredProps = type.GetProperties(flags | BindingFlags.DeclaredOnly)
                .Where(p => p.PropertyType == typeof(int) &&
                            p.CanRead &&
                            p.CanWrite &&
                            p.GetIndexParameters().Length == 0 &&
                            p.Name != nameof(RelicModel.StackCount) &&
                            p.Name != nameof(RelicModel.DisplayAmount))
                .ToList();
            if (declaredProps.Count > 0)
            {
                return declaredProps.FirstOrDefault(p => Equals(SafeGetValue(() => p.GetValue(relic)), display)) ?? declaredProps[0];
            }

            return type.GetFields(flags | BindingFlags.DeclaredOnly)
                .Where(f => f.FieldType == typeof(int) && !f.IsInitOnly)
                .FirstOrDefault(f => Equals(SafeGetValue(() => f.GetValue(relic)), display));
        }
        catch
        {
            return null;
        }
    }
}


