using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AIOTweaks.Core;
using AIOTweaks.Core.Config;
using AIOTweaks.Core.Logging;
using AIOTweaks.Hooks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace AIOTweaks.Cheats;

/// <summary>
/// Captures, summarizes, and applies complete player Build Loadouts (deck, relics, potions, vitals, gold).
/// </summary>
public static class LoadoutDirector
{
    public static event Action? OnLoadoutApplied;

    private static bool _isApplyingLoadout;

    public static bool IsApplyingLoadout => _isApplyingLoadout;

    public static BuildLoadout? CaptureCurrentBuild(string name)
    {
        var player = GameHelper.GetActivePlayer();
        if (player == null)
        {
            ModLogger.Warn("LoadoutDirector.CaptureCurrentBuild: No active run detected.");
            return null;
        }

        string safeName = string.IsNullOrWhiteSpace(name) ? "Unnamed Loadout" : name.Trim();
        var loadout = new BuildLoadout
        {
            SchemaVersion = BuildLoadout.CurrentSchemaVersion,
            Name = safeName,
            SavedAtUtc = DateTime.UtcNow,
            CharacterId = player.Character?.GetType().Name ?? player.Character?.Id?.Entry ?? "",
            Gold = player.Gold,
            CurrentHp = player.Creature != null ? player.Creature.CurrentHp : 0,
            MaxHp = player.Creature != null ? player.Creature.MaxHp : 0,
            MaxPotionSlots = Math.Clamp(player.MaxPotionCount, 1, 10),
            Cards = new List<LoadoutCardEntry>(),
            Relics = new List<LoadoutRelicEntry>(),
            Potions = new List<string>()
        };

        if (player.Deck?.Cards != null)
        {
            foreach (var card in player.Deck.Cards)
            {
                if (card == null) continue;

                string typeName = card.GetType().Name;
                var entry = new LoadoutCardEntry
                {
                    Id = typeName,
                    UpgradeLevel = Math.Max(0, card.CurrentUpgradeLevel)
                };

                if (RunTweaksSaveManager.TryGetCustomCardCost(card, out int customCost))
                {
                    entry.EnergyCost = Math.Max(0, customCost);
                }

                if (card.Enchantment != null)
                {
                    entry.EnchantmentId = card.Enchantment.GetType().Name;
                    entry.EnchantmentAmount = card.Enchantment.Amount;
                }

                var canonical = card.CanonicalInstance ?? GameHelper.FindCanonicalCardModel(typeName);
                var currentKeywords = GameHelper.GetCardKeywords(card);
                var canonicalKeywords = canonical != null
                    ? GameHelper.GetCardKeywords(canonical)
                    : new HashSet<CardKeyword>();

                var added = new List<string>();
                foreach (var kw in currentKeywords)
                {
                    if (kw == CardKeyword.None) continue;
                    if (!canonicalKeywords.Contains(kw))
                    {
                        added.Add(kw.ToString());
                    }
                }

                var removed = new List<string>();
                foreach (var kw in canonicalKeywords)
                {
                    if (kw == CardKeyword.None) continue;
                    if (!currentKeywords.Contains(kw))
                    {
                        removed.Add(kw.ToString());
                    }
                }

                if (added.Count > 0)
                {
                    added.Sort(StringComparer.OrdinalIgnoreCase);
                    entry.AddedKeywords = added;
                }

                if (removed.Count > 0)
                {
                    removed.Sort(StringComparer.OrdinalIgnoreCase);
                    entry.RemovedKeywords = removed;
                }

                loadout.Cards.Add(entry);
            }
        }

        if (player.Relics != null)
        {
            foreach (var relic in player.Relics)
            {
                if (relic == null) continue;

                var entry = new LoadoutRelicEntry
                {
                    Id = relic.GetType().Name
                };

                if (RelicDirector.CanEditRelicCounter(relic))
                {
                    entry.Counter = relic.DisplayAmount;
                }

                loadout.Relics.Add(entry);
            }
        }

        if (player.Potions != null)
        {
            foreach (var potion in player.Potions)
            {
                if (potion == null) continue;
                loadout.Potions.Add(potion.GetType().Name);
            }
        }

        return loadout;
    }

    public static string FormatLoadoutSummary(BuildLoadout loadout)
    {
        if (loadout == null) return "Invalid loadout";

        string characterName = ResolveCharacterDisplayName(loadout.CharacterId);
        int cardCount = loadout.Cards?.Count ?? 0;
        int relicCount = loadout.Relics?.Count ?? 0;
        int potionCount = loadout.Potions?.Count ?? 0;

        string cardsText = cardCount == 1 ? "1 card" : $"{cardCount} cards";
        string relicsText = relicCount == 1 ? "1 relic" : $"{relicCount} relics";
        string potionsText = potionCount == 1 ? "1 potion" : $"{potionCount} potions";

        return $"{characterName} • {cardsText}, {relicsText}, {potionsText}, {loadout.Gold}g";
    }

    public static void ApplyLoadout(BuildLoadout loadout, LoadoutApplyOptions options)
    {
        if (loadout == null)
        {
            ModLogger.Warn("LoadoutDirector.ApplyLoadout: Loadout is null.");
            return;
        }

        TaskHelper.RunSafely(ApplyLoadoutAsync(loadout, options ?? new LoadoutApplyOptions()));
    }

    public static async Task ApplyLoadoutAsync(BuildLoadout loadout, LoadoutApplyOptions options)
    {
        if (loadout == null)
        {
            ModLogger.Warn("LoadoutDirector.ApplyLoadoutAsync: Loadout is null.");
            return;
        }

        options ??= new LoadoutApplyOptions();

        if (_isApplyingLoadout)
        {
            ModLogger.Warn("LoadoutDirector: A loadout apply operation is already in progress; ignoring overlapping request.");
            return;
        }

        var player = GameHelper.GetActivePlayer();
        if (player == null)
        {
            ModLogger.Warn($"LoadoutDirector: Cannot apply loadout '{loadout.Name}' — no active run detected.");
            return;
        }

        _isApplyingLoadout = true;
        int appliedCards = 0;
        int appliedRelics = 0;
        int appliedPotions = 0;
        int skippedUnknown = 0;

        try
        {
            // 1. Vitals & Gold
            if (options.ApplyVitalsAndGold)
            {
                ApplyVitalsAndGold(player, loadout);
            }

            // 2. Relics
            if (options.ApplyRelics)
            {
                (appliedRelics, int skippedRelics) = await ApplyRelicsAsync(player, loadout, options.ReplaceExisting);
                skippedUnknown += skippedRelics;
            }

            // 3. Deck
            if (options.ApplyDeck)
            {
                (appliedCards, int skippedCards) = await ApplyDeckAsync(player, loadout, options.ReplaceExisting);
                skippedUnknown += skippedCards;
            }

            // 4. Potions
            if (options.ApplyPotions)
            {
                (appliedPotions, int skippedPotions) = await ApplyPotionsAsync(player, loadout, options.ReplaceExisting);
                skippedUnknown += skippedPotions;
            }

            string summary = $"Applied '{loadout.Name}' — {appliedCards} cards, {appliedRelics} relics, {appliedPotions} potions ({skippedUnknown} unknown IDs skipped)";
            ModLogger.Info(summary);
            OnLoadoutApplied?.Invoke();
        }
        catch (Exception ex)
        {
            ModLogger.Error($"LoadoutDirector: Failed while applying loadout '{loadout.Name}'", ex);
        }
        finally
        {
            _isApplyingLoadout = false;
        }
    }

    private static void ApplyVitalsAndGold(Player player, BuildLoadout loadout)
    {
        int targetMaxHp = Math.Max(1, loadout.MaxHp);
        int targetCurrentHp = Math.Clamp(loadout.CurrentHp > 0 ? loadout.CurrentHp : targetMaxHp, 1, targetMaxHp);

        InventoryDirector.SetMaxHp(targetMaxHp);
        if (player.Creature != null)
        {
            GameHelper.SetCreatureHealthExact(player.Creature, targetCurrentHp, targetMaxHp);
        }

        InventoryDirector.SetGold(Math.Max(0, loadout.Gold));
        PotionDirector.SetMaxPotionSlots(Math.Clamp(loadout.MaxPotionSlots, 1, 10));
    }

    private static async Task<(int Applied, int Skipped)> ApplyRelicsAsync(Player player, BuildLoadout loadout, bool replaceExisting)
    {
        int applied = 0;
        int skipped = 0;

        if (replaceExisting && player.Relics != null)
        {
            var existingRelics = player.Relics.ToList();
            foreach (var r in existingRelics)
            {
                if (r == null) continue;
                try
                {
                    await RelicCmd.Remove(r);
                }
                catch (Exception ex)
                {
                    ModLogger.Warn($"LoadoutDirector: Error removing existing relic '{r.GetType().Name}': {ex.Message}");
                }
            }
        }

        if (loadout.Relics != null)
        {
            foreach (var entry in loadout.Relics)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.Id))
                {
                    skipped++;
                    continue;
                }

                var canonical = GameHelper.FindCanonicalRelicModel(entry.Id);
                if (canonical == null)
                {
                    ModLogger.Warn($"LoadoutDirector: Unknown relic ID '{entry.Id}' skipped.");
                    skipped++;
                    continue;
                }

                var relicInstance = GameHelper.CreateRelicForPlayer(canonical, player);
                if (relicInstance == null)
                {
                    ModLogger.Warn($"LoadoutDirector: Failed to instantiate relic '{entry.Id}'; skipped.");
                    skipped++;
                    continue;
                }

                try
                {
                    await RelicCmd.Obtain(relicInstance, player, -1);
                    if (entry.Counter.HasValue)
                    {
                        RelicDirector.SetRelicCounter(relicInstance, entry.Counter.Value);
                    }
                    applied++;
                }
                catch (Exception ex)
                {
                    ModLogger.Warn($"LoadoutDirector: Failed to obtain relic '{entry.Id}': {ex.Message}");
                    skipped++;
                }
            }
        }

        return (applied, skipped);
    }

    private static async Task<(int Applied, int Skipped)> ApplyDeckAsync(Player player, BuildLoadout loadout, bool replaceExisting)
    {
        int applied = 0;
        int skipped = 0;

        if (replaceExisting)
        {
            if (player.Deck?.Cards != null)
            {
                var existingDeck = player.Deck.Cards.ToList();
                foreach (var card in existingDeck)
                {
                    if (card == null) continue;
                    player.Deck.RemoveInternal(card, false);
                    try { card.RemoveFromState(); } catch { }
                }
            }

            if (player.PlayerCombatState != null)
            {
                var combatCards = new List<(CardModel Card, CardPile Pile)>();
                foreach (var pile in player.PlayerCombatState.AllPiles)
                {
                    if (pile?.Cards == null) continue;
                    foreach (var c in pile.Cards.ToList())
                    {
                        if (c != null) combatCards.Add((c, pile));
                    }
                }

                foreach (var (c, pile) in combatCards)
                {
                    if (c.Pile == null) continue;
                    try
                    {
                        await CardPileCmd.RemoveFromCombat(c, true);
                    }
                    catch
                    {
                        pile.RemoveInternal(c, false);
                    }
                }

                if (NPlayerHand.Instance != null)
                {
                    try
                    {
                        NPlayerHand.Instance.CancelAllCardPlay();
                    }
                    catch { }
                }
            }

            RunTweaksSaveManager.SyncCustomCardCostsToSnapshot(player, saveToDisk: false);
        }

        if (loadout.Cards != null)
        {
            foreach (var entry in loadout.Cards)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.Id))
                {
                    skipped++;
                    continue;
                }

                var canonical = GameHelper.FindCanonicalCardModel(entry.Id);
                if (canonical == null)
                {
                    ModLogger.Warn($"LoadoutDirector: Unknown card ID '{entry.Id}' skipped.");
                    skipped++;
                    continue;
                }

                var deckCard = GameHelper.CreateCardForPlayer(canonical, player);
                if (deckCard == null)
                {
                    ModLogger.Warn($"LoadoutDirector: Failed to instantiate card '{entry.Id}'; skipped.");
                    skipped++;
                    continue;
                }

                ConfigureCardFromLoadout(deckCard, entry, recordCustomCost: true, ref skipped, trackUnknowns: true);
                player.Deck?.AddInternal(deckCard, -1, false);

                if (player.PlayerCombatState?.DrawPile != null)
                {
                    try
                    {
                        var combatCard = GameHelper.CreateCombatCardForPlayer(canonical, player);
                        if (combatCard != null)
                        {
                            ConfigureCardFromLoadout(combatCard, entry, recordCustomCost: false, ref skipped, trackUnknowns: false);
                            combatCard.DeckVersion = deckCard;
                            try
                            {
                                await CardPileCmd.Add(combatCard, PileType.Draw, CardPilePosition.Top, null, true);
                            }
                            catch
                            {
                                player.PlayerCombatState.DrawPile.AddInternal(combatCard, -1, false);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        ModLogger.Debug($"LoadoutDirector: Notice adding '{entry.Id}' to combat draw pile: {ex.Message}");
                    }
                }

                applied++;
            }
        }

        try { player.Deck?.InvokeContentsChanged(); } catch { }
        try { player.Deck?.InvokeCardAddFinished(); } catch { }

        if (player.PlayerCombatState != null)
        {
            foreach (var pile in player.PlayerCombatState.AllPiles)
            {
                try { pile?.InvokeContentsChanged(); } catch { }
            }
            if (NPlayerHand.Instance != null)
            {
                try { NPlayerHand.Instance.ForceRefreshCardIndices(); } catch { }
            }
        }

        RunTweaksSaveManager.SyncCustomCardCostsToSnapshot(player, saveToDisk: true);
        GameHelper.RefreshAllVisibleCards();
        return (applied, skipped);
    }

    private static void ConfigureCardFromLoadout(
        CardModel card,
        LoadoutCardEntry entry,
        bool recordCustomCost,
        ref int skippedUnknown,
        bool trackUnknowns)
    {
        // 1. Upgrade level (uncapped via CardUpgradeHooks)
        int targetUpgrade = Math.Max(0, entry.UpgradeLevel);
        if (targetUpgrade > 0 && card.MaxUpgradeLevel > 0)
        {
            try
            {
                using var _ = CardUpgradeHooks.EnterUnlimitedUpgradeScope();
                while (card.CurrentUpgradeLevel < targetUpgrade)
                {
                    card.UpgradeInternal();
                    card.FinalizeUpgradeInternal();
                }
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"LoadoutDirector: Could not upgrade '{entry.Id}' to +{targetUpgrade}: {ex.Message}");
            }
        }

        // 2. Enchantment
        if (!string.IsNullOrWhiteSpace(entry.EnchantmentId))
        {
            var canonicalEnch = GameHelper.FindCanonicalEnchantmentModel(entry.EnchantmentId);
            if (canonicalEnch == null)
            {
                if (trackUnknowns)
                {
                    ModLogger.Warn($"LoadoutDirector: Unknown enchantment ID '{entry.EnchantmentId}' on card '{entry.Id}' skipped.");
                    skippedUnknown++;
                }
            }
            else
            {
                decimal amount = entry.EnchantmentAmount > 0 ? entry.EnchantmentAmount : 1;
                var ench = GameHelper.CreateEnchantment(canonicalEnch, amount);
                if (ench != null)
                {
                    try
                    {
                        _ = CardCmd.Enchant(ench, card, amount);
                    }
                    catch
                    {
                        card.EnchantInternal(ench, amount);
                        ench.ModifyCard();
                        card.FinalizeUpgradeInternal();
                    }

                    try { card.DynamicVars?.RecalculateForUpgradeOrEnchant(); } catch { }
                }
            }
        }

        // 3. Keywords diff
        if (entry.AddedKeywords != null)
        {
            foreach (var kwName in entry.AddedKeywords)
            {
                if (string.IsNullOrWhiteSpace(kwName)) continue;
                if (Enum.TryParse<CardKeyword>(kwName, true, out var kw) && kw != CardKeyword.None)
                {
                    try { CardCmd.ApplyKeyword(card, kw); } catch { card.AddKeyword(kw); }
                }
                else if (trackUnknowns)
                {
                    ModLogger.Warn($"LoadoutDirector: Unknown keyword '{kwName}' on card '{entry.Id}' skipped.");
                    skippedUnknown++;
                }
            }
        }

        if (entry.RemovedKeywords != null)
        {
            foreach (var kwName in entry.RemovedKeywords)
            {
                if (string.IsNullOrWhiteSpace(kwName)) continue;
                if (Enum.TryParse<CardKeyword>(kwName, true, out var kw) && kw != CardKeyword.None)
                {
                    try { CardCmd.RemoveKeyword(card, kw); } catch { card.RemoveKeyword(kw); }
                }
                else if (trackUnknowns)
                {
                    ModLogger.Warn($"LoadoutDirector: Unknown keyword '{kwName}' on card '{entry.Id}' skipped.");
                    skippedUnknown++;
                }
            }
        }

        // 4. Custom energy cost override (applied last so upgrades/enchantments don't clobber it)
        if (entry.EnergyCost.HasValue && card.EnergyCost != null && !card.EnergyCost.CostsX)
        {
            int safeCost = Math.Max(0, entry.EnergyCost.Value);
            try
            {
                card.EnergyCost.SetCustomBaseCost(safeCost);
                if (recordCustomCost)
                {
                    RunTweaksSaveManager.RecordCustomCardCost(card, safeCost);
                }
            }
            catch (Exception ex)
            {
                ModLogger.Debug($"LoadoutDirector: Failed to apply custom cost {safeCost} on '{entry.Id}': {ex.Message}");
            }
        }
    }

    private static async Task<(int Applied, int Skipped)> ApplyPotionsAsync(Player player, BuildLoadout loadout, bool replaceExisting)
    {
        int applied = 0;
        int skipped = 0;

        if (replaceExisting)
        {
            PotionDirector.ClearAllPotions();
        }

        if (loadout.Potions != null)
        {
            foreach (var potionId in loadout.Potions)
            {
                if (string.IsNullOrWhiteSpace(potionId))
                {
                    skipped++;
                    continue;
                }

                var canonical = GameHelper.FindCanonicalPotionModel(potionId);
                if (canonical == null)
                {
                    ModLogger.Warn($"LoadoutDirector: Unknown potion ID '{potionId}' skipped.");
                    skipped++;
                    continue;
                }

                var mutable = canonical.ToMutable();
                if (mutable == null)
                {
                    ModLogger.Warn($"LoadoutDirector: Failed to instantiate potion '{potionId}'; skipped.");
                    skipped++;
                    continue;
                }

                try
                {
                    await PotionCmd.TryToProcure(mutable, player, -1);
                }
                catch (Exception ex)
                {
                    ModLogger.Warn($"LoadoutDirector: PotionCmd.TryToProcure failed for '{potionId}': {ex.Message}; attempting direct fallback.");
                }

                if (player.GetPotionSlotIndex(mutable) == -1 && player.HasOpenPotionSlots)
                {
                    player.AddPotionInternal(mutable, -1, false);
                }

                if (player.GetPotionSlotIndex(mutable) != -1)
                {
                    applied++;
                }
                else
                {
                    ModLogger.Warn($"LoadoutDirector: Could not add potion '{potionId}' (no open slots or procurement rejected).");
                }
            }
        }

        return (applied, skipped);
    }

    private static string ResolveCharacterDisplayName(string? characterId)
    {
        if (string.IsNullOrWhiteSpace(characterId))
        {
            return "Unknown";
        }

        try
        {
            if (ModelDb.AllCharacters != null)
            {
                foreach (var ch in ModelDb.AllCharacters)
                {
                    if (ch == null) continue;
                    if (ch.GetType().Name.Equals(characterId, StringComparison.OrdinalIgnoreCase) ||
                        ch.Id.Entry.Equals(characterId, StringComparison.OrdinalIgnoreCase))
                    {
                        string title = ch.Title.GetFormattedText();
                        if (!string.IsNullOrWhiteSpace(title))
                        {
                            return title;
                        }
                    }
                }
            }
        }
        catch { }

        return characterId;
    }
}
