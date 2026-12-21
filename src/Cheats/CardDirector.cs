using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Runs;
using AIOTweaks.Core;
using AIOTweaks.Core.Logging;
using AIOTweaks.Core.State;
using AIOTweaks.Hooks;

namespace AIOTweaks.Cheats;

/// <summary>
/// Atomic director for deck and hand manipulation (spawning cards, upgrading, removing).
/// Directly and immediately modifies the player's master deck and active combat piles without queueing.
/// </summary>
public static class CardDirector
{
    public static event Action? OnDeckChanged;
    private static bool _isTransformingCard;

    private static bool CardMatchesId(CardModel? card, string cardId)
    {
        return card != null && (
            card.GetType().Name.Equals(cardId, StringComparison.OrdinalIgnoreCase) ||
            card.Id.Entry.Equals(cardId, StringComparison.OrdinalIgnoreCase) ||
            (!string.IsNullOrEmpty(card.Title) && card.Title.Equals(cardId, StringComparison.OrdinalIgnoreCase))
        );
    }

    private static CardModel? FindMatchingCard(MegaCrit.Sts2.Core.Entities.Players.Player? player, string cardId, bool includeDeck = true)
    {
        if (player == null || string.IsNullOrWhiteSpace(cardId)) return null;

        if (includeDeck && player.Deck?.Cards != null)
        {
            var deckMatch = player.Deck.Cards.FirstOrDefault(c => CardMatchesId(c, cardId));
            if (deckMatch != null) return deckMatch;
        }

        if (player.PlayerCombatState != null)
        {
            foreach (var pile in player.PlayerCombatState.AllPiles)
            {
                var combatMatch = pile?.Cards?.FirstOrDefault(c => CardMatchesId(c, cardId));
                if (combatMatch != null) return combatMatch;
            }
        }

        return null;
    }

    private static void SyncLinkedCards(CardModel card, Action<CardModel> mutate)
    {
        var player = GameHelper.GetActivePlayer();
        if (player == null) return;

        if (card.DeckVersion != null && player.Deck?.Cards != null && player.Deck.Cards.Contains(card.DeckVersion))
        {
            mutate(card.DeckVersion);
            player.Deck.InvokeContentsChanged();
        }
        else if (player.PlayerCombatState != null && player.Deck?.Cards != null && player.Deck.Cards.Contains(card))
        {
            var combatCards = player.PlayerCombatState.AllCards?
                .Where(c => c != null && (c.DeckVersion == card || c.CloneOf == card))
                .ToList();
            if (combatCards != null)
            {
                foreach (var combatCard in combatCards)
                {
                    mutate(combatCard);
                    combatCard.Pile?.InvokeContentsChanged();
                }
            }
        }
    }

    private static void ApplyEnchantmentToSingleCard(CardModel target, EnchantmentModel canonical, decimal amount)
    {
        if (target.Enchantment != null)
        {
            try { CardCmd.ClearEnchantment(target); } catch { target.ClearEnchantmentInternal(); }
        }

        var ench = GameHelper.CreateEnchantment(canonical, amount);
        if (ench == null)
        {
            ModLogger.Warn($"ApplyEnchantmentToSingleCard: Could not instantiate enchantment '{canonical.GetType().Name}'.");
            return;
        }

        try
        {
            _ = CardCmd.Enchant(ench, target, amount);
        }
        catch
        {
            target.EnchantInternal(ench, amount);
            ench.ModifyCard();
            target.FinalizeUpgradeInternal();
        }

        try { target.DynamicVars?.RecalculateForUpgradeOrEnchant(); } catch { }
    }

    /// <summary>
    /// Adds a card directly and immediately into the player's master deck.
    /// If currently in combat, also adds an active instance to the player's combat draw pile.
    /// </summary>
    public static bool AddCardToDeck(string cardId, bool upgraded = false)
    {
        ModLogger.Verbose("CardDirector", $"AddCardToDeck called: cardId='{cardId}', upgraded={upgraded}");
        if (string.IsNullOrWhiteSpace(cardId))
        {
            ModLogger.Warn("Card ID cannot be null or empty.");
            return false;
        }
        
        if (cardId.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            ModLogger.Verbose("CardDirector", "AddCardToDeck: Batch adding all available cards to deck...");
            var player = GameHelper.GetActivePlayer();
            var allCards = GameHelper.GetAllCardIds();
            foreach (var c in allCards)
            {
                AddCardToDeckInternal(c, upgraded, player, notify: false);
            }
            player?.Deck?.InvokeContentsChanged();
            player?.Deck?.InvokeCardAddFinished();
            player?.PlayerCombatState?.DrawPile?.InvokeContentsChanged();
            OnDeckChanged?.Invoke();
            return true;
        }

        return AddCardToDeckInternal(cardId, upgraded, GameHelper.GetActivePlayer(), notify: true);
    }

    public static int AddCardsToDeck(IReadOnlyList<string> cardIds, bool upgraded = false)
    {
        if (cardIds == null || cardIds.Count == 0) return 0;
        var player = GameHelper.GetActivePlayer();
        int added = 0;
        foreach (var cardId in cardIds)
        {
            if (string.IsNullOrWhiteSpace(cardId)) continue;
            if (AddCardToDeckInternal(cardId, upgraded, player, notify: false))
            {
                added++;
            }
        }

        if (added > 0)
        {
            try { player?.Deck?.InvokeContentsChanged(); } catch { }
            try { player?.Deck?.InvokeCardAddFinished(); } catch { }
            try { player?.PlayerCombatState?.DrawPile?.InvokeContentsChanged(); } catch { }
            GameHelper.RefreshAllVisibleCards();
            OnDeckChanged?.Invoke();
            ModLogger.Info($"Batch added {added} card(s) to Master Deck.");
        }
        return added;
    }

    private static bool AddCardToDeckInternal(string cardId, bool upgraded, Player? player, bool notify)
    {
        try
        {
            var canonical = GameHelper.FindCanonicalCardModel(cardId);
            ModLogger.Verbose("CardDirector", $"Player resolved: {player != null}, Canonical model resolved: {canonical?.GetType().Name ?? "null"}");

            if (player != null && canonical != null)
            {
                var newCard = GameHelper.CreateCardForPlayer(canonical, player);
                if (newCard != null)
                {
                    if (upgraded && newCard.MaxUpgradeLevel > 0)
                    {
                        try
                        {
                            newCard.UpgradeInternal();
                            newCard.FinalizeUpgradeInternal();
                            ModLogger.Verbose("CardDirector", $"Upgraded new card instance: {newCard.GetType().Name} (IsUpgraded={newCard.IsUpgraded})");
                        }
                        catch (Exception ex)
                        {
                            ModLogger.Warn($"Could not upgrade card '{cardId}': {ex.Message}");
                        }
                    }

                    if (player.Deck != null)
                    {
                        player.Deck.AddInternal(newCard, -1, false);
                        if (notify)
                        {
                            player.Deck.InvokeContentsChanged();
                            player.Deck.InvokeCardAddFinished();
                        }
                        ModLogger.Info($"Card '{canonical.GetType().Name}' (Upgraded: {newCard.IsUpgraded}) added directly to Master Deck. (Deck count: {player.Deck.Cards.Count})");
                    }

                    if (player.PlayerCombatState?.DrawPile != null)
                    {
                        try
                        {
                            var combatCard = GameHelper.CreateCombatCardForPlayer(canonical, player);
                            if (combatCard != null)
                            {
                                if (upgraded && !combatCard.IsUpgraded && combatCard.MaxUpgradeLevel > 0)
                                {
                                    combatCard.UpgradeInternal();
                                    combatCard.FinalizeUpgradeInternal();
                                }
                                combatCard.DeckVersion = newCard;

                                try
                                {
                                    TaskHelper.RunSafely(CardPileCmd.Add(combatCard, PileType.Draw, CardPilePosition.Top, null, true));
                                }
                                catch
                                {
                                    player.PlayerCombatState.DrawPile.AddInternal(combatCard, -1, false);
                                    if (notify)
                                    {
                                        player.PlayerCombatState.DrawPile.InvokeContentsChanged();
                                        player.PlayerCombatState.DrawPile.InvokeCardAddFinished();
                                    }
                                }

                                ModLogger.Debug($"Card '{canonical.GetType().Name}' also added to active Combat Draw Pile. (DrawPile count: {player.PlayerCombatState.DrawPile.Cards.Count})");
                            }
                        }
                        catch (Exception ex)
                        {
                            ModLogger.Debug($"Notice adding card to combat draw pile: {ex.Message}");
                        }
                    }

                    if (notify) OnDeckChanged?.Invoke();
                    return true;
                }
            }

            string cmd = upgraded ? $"card {cardId}+" : $"card {cardId}";
            ModLogger.Verbose("CardDirector", $"Direct addition unfulfilled; executing DevConsole fallback: '{cmd}'");
            GameHelper.ExecuteConsoleCommand(cmd);

            ModLogger.Info($"Card '{cardId}' (Upgraded: {upgraded}) dispatched via DevConsole fallback.");
            if (notify) OnDeckChanged?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to add card '{cardId}' to deck", ex);
            return false;
        }
    }

    /// <summary>
    /// Spawns a card directly into the player's active combat hand.
    /// </summary>
    public static bool SpawnCardInHand(string cardId, int costOverride = -1)
    {
        ModLogger.Verbose("CardDirector", $"SpawnCardInHand called: cardId='{cardId}', costOverride={costOverride}");
        if (string.IsNullOrWhiteSpace(cardId))
        {
            ModLogger.Warn("Card ID cannot be null or empty.");
            return false;
        }

        if (cardId.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            ModLogger.Verbose("CardDirector", "SpawnCardInHand: Batch spawning all cards into hand...");
            var player = GameHelper.GetActivePlayer();
            var allCards = GameHelper.GetAllCardIds();
            foreach (var c in allCards)
            {
                SpawnCardInHandInternal(c, costOverride, player, notify: false);
            }
            player?.PlayerCombatState?.Hand?.InvokeContentsChanged();
            OnDeckChanged?.Invoke();
            return true;
        }

        return SpawnCardInHandInternal(cardId, costOverride, GameHelper.GetActivePlayer(), notify: true);
    }

    public static int SpawnCardsInHand(IReadOnlyList<string> cardIds, int costOverride = -1)
    {
        if (cardIds == null || cardIds.Count == 0) return 0;
        var player = GameHelper.GetActivePlayer();
        int spawned = 0;
        foreach (var cardId in cardIds)
        {
            if (string.IsNullOrWhiteSpace(cardId)) continue;
            if (SpawnCardInHandInternal(cardId, costOverride, player, notify: false))
            {
                spawned++;
            }
        }

        if (spawned > 0)
        {
            try { player?.PlayerCombatState?.Hand?.InvokeContentsChanged(); } catch { }
            GameHelper.RefreshAllVisibleCards();
            OnDeckChanged?.Invoke();
            ModLogger.Info($"Batch spawned {spawned} card(s) into Combat Hand.");
        }
        return spawned;
    }

    private static bool SpawnCardInHandInternal(string cardId, int costOverride, Player? player, bool notify)
    {
        try
        {
            if (player?.PlayerCombatState?.Hand != null)
            {
                var canonical = GameHelper.FindCanonicalCardModel(cardId);
                if (canonical != null)
                {
                    var handCard = GameHelper.CreateCombatCardForPlayer(canonical, player);
                    if (handCard != null)
                    {
                        if (costOverride == 0)
                        {
                            try
                            {
                                handCard.SetToFreeThisTurn();
                                ModLogger.Verbose("CardDirector", $"Set hand card '{handCard.GetType().Name}' to free this turn.");
                            }
                            catch { }
                        }

                        try
                        {
                            TaskHelper.RunSafely(CardPileCmd.Add(handCard, PileType.Hand, CardPilePosition.Top, null, false));
                        }
                        catch (Exception ex)
                        {
                            ModLogger.Warn($"CardPileCmd.Add notice: {ex.Message}");
                            player.PlayerCombatState.Hand.AddInternal(handCard, -1, false);
                            if (notify)
                            {
                                player.PlayerCombatState.Hand.InvokeContentsChanged();
                                player.PlayerCombatState.Hand.InvokeCardAddFinished();
                            }
                        }

                        ModLogger.Info($"Card '{canonical.GetType().Name}' spawned directly into Hand. (Hand count: {player.PlayerCombatState.Hand.Cards.Count})");
                        if (notify) OnDeckChanged?.Invoke();
                        return true;
                    }
                }
            }

            ModLogger.Verbose("CardDirector", $"Player combat hand not ready; dispatching DevConsole command 'card {cardId}'");
            GameHelper.ExecuteConsoleCommand($"card {cardId}");
            ModLogger.Info($"Spawn card requested for '{cardId}' via DevConsole fallback.");
            if (notify) OnDeckChanged?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to spawn card in hand '{cardId}'", ex);
            return false;
        }
    }

    /// <summary>
    /// Removes a specific card model from the player's master deck and all combat piles in real time.
    /// </summary>
    public static bool RemoveCard(MegaCrit.Sts2.Core.Models.CardModel card)
    {
        var player = GameHelper.GetActivePlayer();
        bool result = RemoveCardInternal(card, player, notify: true);
        if (result)
        {
            RunTweaksSaveManager.SyncCustomCardCostsToSnapshot(player);
        }
        return result;
    }

    public static int RemoveCards(IReadOnlyList<CardModel> cards)
    {
        if (cards == null || cards.Count == 0) return 0;
        var player = GameHelper.GetActivePlayer();
        int removed = 0;
        var combatPilesToNotify = new HashSet<CardPile>();
        foreach (var card in cards.Where(c => c != null).Distinct().ToList())
        {
            if (card.Pile != null && card.Pile.Type.IsCombatPile())
            {
                combatPilesToNotify.Add(card.Pile);
            }
            if (RemoveCardInternal(card, player, notify: false))
            {
                removed++;
            }
        }

        if (removed > 0)
        {
            try { player?.Deck?.InvokeContentsChanged(); } catch { }
            try { player?.Deck?.InvokeCardRemoveFinished(); } catch { }
            foreach (var pile in combatPilesToNotify)
            {
                try { pile.InvokeContentsChanged(); } catch { }
                try { pile.InvokeCardRemoveFinished(); } catch { }
            }
            GameHelper.RefreshAllVisibleCards();
            RunTweaksSaveManager.SyncCustomCardCostsToSnapshot(player);
            OnDeckChanged?.Invoke();
            ModLogger.Info($"Batch removed {removed} card(s).");
        }
        return removed;
    }

    private static bool RemoveCardInternal(MegaCrit.Sts2.Core.Models.CardModel card, Player? player, bool notify)
    {
        if (card == null)
        {
            ModLogger.Verbose("CardDirector", "RemoveCard: card argument is null.");
            return false;
        }
        string cardTypeName = card.GetType().Name;
        ModLogger.Verbose("CardDirector", $"RemoveCard called for instance: {cardTypeName} (IsUpgraded={card.IsUpgraded}, Pile={card.Pile?.Type})");
        try
        {
            bool removed = false;

            // Capture matching combat cards and hand state BEFORE mutating any pile
            List<(CardModel Card, bool WasInHand)>? combatMatches = null;
            if (player?.PlayerCombatState != null)
            {
                var handPile = player.PlayerCombatState.Hand;
                combatMatches = player.PlayerCombatState.AllPiles
                    .Where(p => p?.Cards != null)
                    .SelectMany(p => p.Cards)
                    .Where(c => c != null && (
                        c == card ||
                        (card.DeckVersion != null && c.DeckVersion == card.DeckVersion) ||
                        c.DeckVersion == card ||
                        c.CloneOf == card
                    ))
                    .Distinct()
                    .Select(c => (Card: c, WasInHand: c.Pile == handPile))
                    .ToList();
            }

            if (player?.Deck != null)
            {
                if (player.Deck.Cards.Contains(card))
                {
                    ModLogger.Verbose("CardDirector", "Removing card instance directly from Player.Deck...");
                    player.Deck.RemoveInternal(card, false);
                    if (notify)
                    {
                        player.Deck.InvokeContentsChanged();
                        player.Deck.InvokeCardRemoveFinished();
                    }
                    removed = true;
                }
                else if (card.DeckVersion != null && player.Deck.Cards.Contains(card.DeckVersion))
                {
                    ModLogger.Verbose("CardDirector", $"Removing corresponding master deck card for combat clone: {card.DeckVersion.GetType().Name}");
                    player.Deck.RemoveInternal(card.DeckVersion, false);
                    if (notify)
                    {
                        player.Deck.InvokeContentsChanged();
                        player.Deck.InvokeCardRemoveFinished();
                    }
                    removed = true;
                }
            }

            if (!removed && card.Pile != null && (combatMatches == null || !combatMatches.Any(m => m.Card == card)))
            {
                var pile = card.Pile;
                ModLogger.Verbose("CardDirector", $"Removing card from host pile ({pile.Type})...");
                pile.RemoveInternal(card, false);
                if (notify)
                {
                    pile.InvokeContentsChanged();
                    pile.InvokeCardRemoveFinished();
                }
                removed = true;
            }

            if (combatMatches != null)
            {
                bool anyHandRemoved = false;
                foreach (var (combatCard, wasInHand) in combatMatches)
                {
                    ModLogger.Verbose("CardDirector", $"Removing matching combat card ({combatCard.GetType().Name}) from pile {combatCard.Pile?.Type}...");
                    try
                    {
                        TaskHelper.RunSafely(CardPileCmd.RemoveFromCombat(combatCard, true));
                        removed = true;
                    }
                    catch
                    {
                        var cp = combatCard.Pile;
                        cp?.RemoveInternal(combatCard, false);
                        if (notify)
                        {
                            cp?.InvokeContentsChanged();
                            cp?.InvokeCardRemoveFinished();
                        }
                        removed = true;
                    }

                    if (wasInHand && NPlayerHand.Instance != null)
                    {
                        try
                        {
                            NPlayerHand.Instance.Remove(combatCard);
                            anyHandRemoved = true;
                        }
                        catch { }
                    }
                }
                if (anyHandRemoved && NPlayerHand.Instance != null)
                {
                    try { NPlayerHand.Instance.ForceRefreshCardIndices(); } catch { }
                }
            }

            try
            {
                card.RemoveFromState();
                ModLogger.Verbose("CardDirector", "Called card.RemoveFromState().");
            }
            catch { }

            if (removed)
            {
                ModLogger.Info($"Card '{cardTypeName}' successfully removed from player deck and combat piles.");
                if (notify) OnDeckChanged?.Invoke();
                return true;
            }

            ModLogger.Verbose("CardDirector", $"Card '{cardTypeName}' was not found in any active piles.");
            return false;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to remove card '{cardTypeName}'", ex);
            return false;
        }
    }

    /// <summary>
    /// Removes cards matching the ID from the player's deck and active piles in real time.
    /// Supports 'all' to wipe the master deck and combat piles clean.
    /// </summary>
    public static bool RemoveCardFromDeck(string cardId)
    {
        ModLogger.Verbose("CardDirector", $"RemoveCardFromDeck called: cardId='{cardId}'");
        if (string.IsNullOrWhiteSpace(cardId)) return false;

        var player = GameHelper.GetActivePlayer();

        if (cardId.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            ModLogger.Verbose("CardDirector", "RemoveCardFromDeck: Removing ALL cards from Master Deck and combat piles...");
            bool anyRemoved = false;
            if (player?.Deck != null)
            {
                var allCards = player.Deck.Cards.ToList();
                foreach (var card in allCards)
                {
                    if (card == null) continue;
                    player.Deck.RemoveInternal(card, false);
                    try { card.RemoveFromState(); } catch { }
                    anyRemoved = true;
                }
                player.Deck.InvokeContentsChanged();
                player.Deck.InvokeCardRemoveFinished();
            }

            if (player?.PlayerCombatState != null)
            {
                var remainingCombat = new List<(CardModel Card, CardPile Pile)>();
                foreach (var pile in player.PlayerCombatState.AllPiles)
                {
                    if (pile?.Cards != null)
                    {
                        foreach (var c in pile.Cards.ToList())
                        {
                            remainingCombat.Add((c, pile));
                            anyRemoved = true;
                        }
                    }
                }

                if (remainingCombat.Count > 0)
                {
                    TaskHelper.RunSafely(RemoveAllCombatCardsAsync(remainingCombat));
                }
            }

            ModLogger.Info("All cards removed from Master Deck and active combat piles.");
            RunTweaksSaveManager.SyncCustomCardCostsToSnapshot(player);
            OnDeckChanged?.Invoke();
            return anyRemoved;
        }

        try
        {
            var match = FindMatchingCard(player, cardId);
            if (match != null)
            {
                ModLogger.Verbose("CardDirector", $"Found matching card to remove: {match.GetType().Name}");
                return RemoveCard(match);
            }

            ModLogger.Verbose("CardDirector", $"Card '{cardId}' not directly matched; sending DevConsole command 'remove {cardId}'");
            GameHelper.ExecuteConsoleCommand($"remove {cardId}");
            ModLogger.Info($"Attempted to remove card '{cardId}' via DevConsole fallback.");
            OnDeckChanged?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to remove card '{cardId}' from deck", ex);
            return false;
        }
    }

    private static async Task RemoveAllCombatCardsAsync(List<(CardModel Card, CardPile Pile)> entries)
    {
        var touchedPiles = new HashSet<CardPile>();
        foreach (var (c, pile) in entries)
        {
            if (c.Pile == null) continue;
            touchedPiles.Add(pile);
            try
            {
                await CardPileCmd.RemoveFromCombat(c, true);
            }
            catch
            {
                pile.RemoveInternal(c, false);
            }
        }
        foreach (var pile in touchedPiles)
        {
            try { pile.InvokeContentsChanged(); } catch { }
        }
        if (NPlayerHand.Instance != null)
        {
            try
            {
                NPlayerHand.Instance.CancelAllCardPlay();
                NPlayerHand.Instance.ForceRefreshCardIndices();
            }
            catch { }
        }
        OnDeckChanged?.Invoke();
    }

    private static void SyncCardUpgradeLevel(CardModel target, int targetLevel)
    {
        using var _ = CardUpgradeHooks.EnterUnlimitedUpgradeScope();
        targetLevel = Math.Max(0, targetLevel);
        while (target.CurrentUpgradeLevel < targetLevel)
        {
            target.UpgradeInternal();
            target.FinalizeUpgradeInternal();
        }
        if (target.CurrentUpgradeLevel > targetLevel)
        {
            target.DowngradeInternal(target.CurrentUpgradeLevel - targetLevel);
        }
        if (RunTweaksSaveManager.TryGetCustomCardCost(target, out int customCost))
        {
            target.EnergyCost?.SetCustomBaseCost(customCost);
        }
    }

    /// <summary>
    /// Upgrades a specific card model by N levels (uncapped), syncing linked deck and combat instances.
    /// </summary>
    public static bool UpgradeCard(CardModel card, int levels = 1)
    {
        if (card == null || card.MaxUpgradeLevel <= 0) return false;
        int steps = Math.Clamp(levels, 1, 100);
        string cardName = card.GetType().Name;
        try
        {
            int targetLevel;
            using (CardUpgradeHooks.EnterUnlimitedUpgradeScope())
            {
                for (int i = 0; i < steps; i++)
                {
                    card.UpgradeInternal();
                    card.FinalizeUpgradeInternal();
                }
                targetLevel = card.CurrentUpgradeLevel;
                card.Pile?.InvokeContentsChanged();

                SyncLinkedCards(card, linked => SyncCardUpgradeLevel(linked, targetLevel));
            }
            GameHelper.RefreshAllVisibleCards();
            OnDeckChanged?.Invoke();
            ModLogger.Info($"Card '{cardName}' upgraded (+{steps} -> +{targetLevel}).");
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to upgrade card '{cardName}'", ex);
            return false;
        }
    }

    /// <summary>
    /// Downgrades a specific card model by N levels (clamped at 0), syncing linked deck and combat instances.
    /// </summary>
    public static bool DowngradeCard(CardModel card, int levels = 1)
    {
        if (card == null || card.CurrentUpgradeLevel <= 0) return false;
        int steps = Math.Min(Math.Clamp(levels, 1, 100), card.CurrentUpgradeLevel);
        string cardName = card.GetType().Name;
        try
        {
            card.DowngradeInternal(steps);
            if (RunTweaksSaveManager.TryGetCustomCardCost(card, out int customCost))
            {
                card.EnergyCost?.SetCustomBaseCost(customCost);
            }
            int targetLevel = card.CurrentUpgradeLevel;
            card.Pile?.InvokeContentsChanged();

            SyncLinkedCards(card, linked => SyncCardUpgradeLevel(linked, targetLevel));
            GameHelper.RefreshAllVisibleCards();
            OnDeckChanged?.Invoke();
            ModLogger.Info($"Card '{cardName}' downgraded (-{steps} -> +{targetLevel}).");
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to downgrade card '{cardName}'", ex);
            return false;
        }
    }

    /// <summary>
    /// Upgrades or downgrades a specific card model immediately in-place across deck and combat piles.
    /// </summary>
    public static bool ToggleUpgradeCard(MegaCrit.Sts2.Core.Models.CardModel card)
    {
        if (card == null)
        {
            ModLogger.Verbose("CardDirector", "ToggleUpgradeCard: card is null.");
            return false;
        }
        return card.IsUpgraded ? DowngradeCard(card, card.CurrentUpgradeLevel) : UpgradeCard(card, 1);
    }

    /// <summary>
    /// Adjusts upgrade level (+N or -N) on the first matching card found in the player's deck or combat piles.
    /// </summary>
    public static bool AdjustUpgradeInDeck(string cardId, int delta = 1)
    {
        ModLogger.Verbose("CardDirector", $"AdjustUpgradeInDeck called for: '{cardId}' (delta={delta})");
        if (string.IsNullOrWhiteSpace(cardId) || delta == 0) return false;
        try
        {
            var match = FindMatchingCard(GameHelper.GetActivePlayer(), cardId);
            if (match != null)
            {
                return delta > 0 ? UpgradeCard(match, delta) : DowngradeCard(match, -delta);
            }

            if (delta > 0)
            {
                ModLogger.Verbose("CardDirector", $"Card '{cardId}' not directly found in deck; executing DevConsole command 'upgrade {cardId}'");
                GameHelper.ExecuteConsoleCommand($"upgrade {cardId}");
                ModLogger.Info($"Attempted to upgrade card '{cardId}' via DevConsole fallback.");
                OnDeckChanged?.Invoke();
                return true;
            }
            ModLogger.Warn($"Card '{cardId}' not found in deck to downgrade.");
            return false;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to adjust upgrade for card '{cardId}'", ex);
            return false;
        }
    }

    /// <summary>
    /// Upgrades the first matching card found in the player's deck or combat piles.
    /// </summary>
    public static bool ToggleUpgradeInDeck(string cardId) => AdjustUpgradeInDeck(cardId, 1);

    private static CardPile? GetCombatPile(PlayerCombatState combatState, PileType destination) => destination switch
    {
        PileType.Hand => combatState.Hand,
        PileType.Draw => combatState.DrawPile,
        PileType.Discard => combatState.DiscardPile,
        PileType.Exhaust => combatState.ExhaustPile,
        _ => null
    };

    private static void ManualMoveCardToPile(CardModel targetCard, CardPile? oldPile, CardPile targetPile, PlayerCombatState combatState, bool wasInHand)
    {
        if (oldPile != null)
        {
            oldPile.RemoveInternal(targetCard, false);
            oldPile.InvokeContentsChanged();
        }
        else
        {
            foreach (var pile in combatState.AllPiles)
            {
                if (pile?.Cards != null && pile.Cards.Contains(targetCard))
                {
                    pile.RemoveInternal(targetCard, false);
                    pile.InvokeContentsChanged();
                }
            }
        }

        if (wasInHand && NPlayerHand.Instance != null)
        {
            try { NPlayerHand.Instance.Remove(targetCard); } catch { }
        }

        targetPile.AddInternal(targetCard, -1, false);
        targetPile.InvokeContentsChanged();
        targetPile.InvokeCardAddFinished();
    }

    private static async Task MoveCardToPileAsync(
        CardModel targetCard,
        CardPile? oldPile,
        CardPile targetPile,
        PlayerCombatState combatState,
        PileType destination,
        CardPilePosition position,
        bool wasInHand)
    {
        try
        {
            await CardPileCmd.Add(targetCard, destination, position, null, false);
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"CardPileCmd.Add fallback notice for '{targetCard.GetType().Name}' -> {destination}: {ex.Message}");
            ManualMoveCardToPile(targetCard, oldPile, targetPile, combatState, wasInHand);
        }

        try { oldPile?.InvokeContentsChanged(); } catch { }
        try { targetPile.InvokeContentsChanged(); } catch { }
        try { targetPile.InvokeCardAddFinished(); } catch { }
        if (wasInHand || destination == PileType.Hand)
        {
            try { NPlayerHand.Instance?.ForceRefreshCardIndices(); } catch { }
        }
        GameHelper.RefreshAllVisibleCards();
        OnDeckChanged?.Invoke();
    }

    /// <summary>
    /// Moves a combat card model directly to the specified combat pile (Hand, Draw, Discard, or Exhaust).
    /// </summary>
    public static bool MoveCardToPile(CardModel card, PileType destination)
    {
        if (card == null)
        {
            ModLogger.Verbose("CardDirector", "MoveCardToPile: card is null.");
            return false;
        }

        string cardName = card.GetType().Name;
        var player = GameHelper.GetActivePlayer();
        var combatState = player?.PlayerCombatState;
        if (combatState == null)
        {
            ModLogger.Warn($"Cannot move card '{cardName}' to {destination}: not currently in combat.");
            return false;
        }

        var targetPile = GetCombatPile(combatState, destination);
        if (targetPile == null)
        {
            ModLogger.Warn($"Cannot move card '{cardName}': unsupported destination pile '{destination}'.");
            return false;
        }

        var targetCombatCard = card;
        if (card.Pile == null || !combatState.AllPiles.Any(p => p == card.Pile))
        {
            var match = combatState.AllPiles
                .Where(p => p?.Cards != null)
                .SelectMany(p => p.Cards)
                .FirstOrDefault(c => c != null && (
                    c == card ||
                    (card.DeckVersion != null && c.DeckVersion == card.DeckVersion) ||
                    c.DeckVersion == card ||
                    c.CloneOf == card
                ));

            if (match == null)
            {
                ModLogger.Warn($"Cannot move card '{cardName}' to {destination}: no matching combat instance found.");
                return false;
            }
            targetCombatCard = match;
        }

        if (targetCombatCard.Pile == targetPile)
        {
            ModLogger.Info($"Card '{cardName}' is already in {destination}.");
            return false;
        }

        var oldPile = targetCombatCard.Pile;
        bool wasInHand = oldPile == combatState.Hand;
        var position = destination is PileType.Hand or PileType.Draw
            ? CardPilePosition.Top
            : CardPilePosition.Bottom;

        try
        {
            TaskHelper.RunSafely(MoveCardToPileAsync(targetCombatCard, oldPile, targetPile, combatState, destination, position, wasInHand));
            ModLogger.Info($"Moved card '{cardName}' from {oldPile?.Type.ToString() ?? "Unknown"} to {destination}.");
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"MoveCardToPile async dispatch fallback for '{cardName}' -> {destination}: {ex.Message}");
            try
            {
                ManualMoveCardToPile(targetCombatCard, oldPile, targetPile, combatState, wasInHand);
                if (wasInHand || destination == PileType.Hand)
                {
                    try { NPlayerHand.Instance?.ForceRefreshCardIndices(); } catch { }
                }
                GameHelper.RefreshAllVisibleCards();
                OnDeckChanged?.Invoke();
                return true;
            }
            catch (Exception fallbackEx)
            {
                ModLogger.Error($"Failed to move card '{cardName}' to {destination}", fallbackEx);
                return false;
            }
        }
    }

    /// <summary>
    /// Moves the first matching combat card not already in the destination pile to the specified combat pile.
    /// </summary>
    public static bool MoveCardToPile(string cardId, PileType destination)
    {
        if (string.IsNullOrWhiteSpace(cardId)) return false;

        var player = GameHelper.GetActivePlayer();
        var combatState = player?.PlayerCombatState;
        if (combatState == null)
        {
            ModLogger.Warn($"Cannot move card '{cardId}' to {destination}: not currently in combat.");
            return false;
        }

        var targetPile = GetCombatPile(combatState, destination);
        if (targetPile == null)
        {
            ModLogger.Warn($"Cannot move card '{cardId}': unsupported destination pile '{destination}'.");
            return false;
        }

        CardModel? match = null;
        foreach (var pile in combatState.AllPiles)
        {
            if (pile == null || pile == targetPile || pile.Cards == null) continue;
            match = pile.Cards.FirstOrDefault(c => CardMatchesId(c, cardId));
            if (match != null) break;
        }

        if (match == null)
        {
            bool alreadyInTarget = targetPile.Cards?.Any(c => CardMatchesId(c, cardId)) == true;
            ModLogger.Warn(alreadyInTarget
                ? $"Cannot move card '{cardId}': all matching copies are already in {destination}."
                : $"Cannot move card '{cardId}': not found in any active combat pile.");
            return false;
        }

        return MoveCardToPile(match, destination);
    }

    /// <summary>
    /// Moves a card from any combat pile (Draw, Discard, Exhaust) directly into the active combat hand.
    /// Creates the visual card node in the scene tree in real time.
    /// </summary>
    public static bool DrawCardToHand(MegaCrit.Sts2.Core.Models.CardModel card)
    {
        if (card == null)
        {
            ModLogger.Verbose("CardDirector", "DrawCardToHand: card is null.");
            return false;
        }
        string cardName = card.GetType().Name;
        ModLogger.Verbose("CardDirector", $"DrawCardToHand called for: {cardName} (Currently in pile: {card.Pile?.Type})");
        try
        {
            var player = GameHelper.GetActivePlayer();
            if (player?.PlayerCombatState == null)
            {
                ModLogger.Warn("Cannot draw card: not currently in combat.");
                return false;
            }

            if (card.Pile == player.PlayerCombatState.Hand)
            {
                ModLogger.Info($"Card '{cardName}' is already in combat hand.");
                return true;
            }

            try
            {
                TaskHelper.RunSafely(CardPileCmd.Add(card, PileType.Hand, CardPilePosition.Top, null, false));
                ModLogger.Verbose("CardDirector", "Drawn to hand via CardPileCmd.Add.");
            }
            catch (Exception ex)
            {
                ModLogger.Debug($"CardPileCmd.Add fallback notice: {ex.Message}");
                var oldPile = card.Pile;
                if (oldPile != null)
                {
                    oldPile.RemoveInternal(card, false);
                    oldPile.InvokeContentsChanged();
                }
                player.PlayerCombatState.Hand?.AddInternal(card, -1, false);
                player.PlayerCombatState.Hand?.InvokeContentsChanged();
            }

            ModLogger.Info($"Card '{cardName}' drawn directly to combat hand. (Hand count: {player.PlayerCombatState.Hand?.Cards.Count ?? 0})");
            OnDeckChanged?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to draw card '{cardName}' to hand", ex);
            return false;
        }
    }

    /// <summary>
    /// Force exhausts a card model immediately in real-time, moving it to the player's Exhaust pile.
    /// Supports cards in Hand, Draw, Discard, or any active combat pile.
    /// </summary>
    public static bool ExhaustCard(MegaCrit.Sts2.Core.Models.CardModel card)
    {
        if (card == null)
        {
            ModLogger.Verbose("CardDirector", "ExhaustCard: card is null.");
            return false;
        }

        string cardName = card.GetType().Name;
        ModLogger.Verbose("CardDirector", $"ExhaustCard called for: {cardName} (Currently in pile: {card.Pile?.Type})");

        try
        {
            var player = GameHelper.GetActivePlayer();
            if (player?.PlayerCombatState == null)
            {
                ModLogger.Warn("Cannot exhaust card: not currently in combat.");
                return false;
            }

            var combatState = player.PlayerCombatState;

            // If card is from master deck, find active combat match
            var targetCombatCard = card;
            if (card.Pile == null || !combatState.AllPiles.Any(p => p == card.Pile))
            {
                var match = combatState.AllPiles
                    .Where(p => p?.Cards != null)
                    .SelectMany(p => p.Cards)
                    .FirstOrDefault(c => c != null && (
                        c == card ||
                        (card.DeckVersion != null && c.DeckVersion == card.DeckVersion) ||
                        c.DeckVersion == card ||
                        c.CloneOf == card
                    ));

                if (match != null)
                {
                    targetCombatCard = match;
                }
            }

            if (targetCombatCard.Pile == combatState.ExhaustPile)
            {
                ModLogger.Info($"Card '{cardName}' is already in exhaust pile.");
                return true;
            }

            try
            {
                TaskHelper.RunSafely(CardPileCmd.Add(targetCombatCard, PileType.Exhaust, CardPilePosition.Bottom, null, false));
                ModLogger.Info($"Card '{cardName}' force exhausted via CardPileCmd.Add.");
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"CardPileCmd.Add notice: {ex.Message}, falling back to manual pile manipulation.");
                var oldPile = targetCombatCard.Pile;
                if (oldPile != null)
                {
                    oldPile.RemoveInternal(targetCombatCard, false);
                    oldPile.InvokeContentsChanged();
                }
                else
                {
                    foreach (var pile in combatState.AllPiles)
                    {
                        if (pile?.Cards != null && pile.Cards.Contains(targetCombatCard))
                        {
                            pile.RemoveInternal(targetCombatCard, false);
                            pile.InvokeContentsChanged();
                        }
                    }
                }

                combatState.ExhaustPile?.AddInternal(targetCombatCard, -1, false);
                combatState.ExhaustPile?.InvokeContentsChanged();
            }

            OnDeckChanged?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to force exhaust card '{cardName}'", ex);
            return false;
        }
    }

    /// <summary>
    /// Force exhausts the first matching card found in the active combat piles.
    /// </summary>
    public static bool ExhaustCardFromDeck(string cardId)
    {
        ModLogger.Verbose("CardDirector", $"ExhaustCardFromDeck called for: '{cardId}'");
        if (string.IsNullOrWhiteSpace(cardId)) return false;

        try
        {
            var combatCard = FindMatchingCard(GameHelper.GetActivePlayer(), cardId, includeDeck: false);
            if (combatCard != null)
            {
                ModLogger.Verbose("CardDirector", $"Found matching combat card to exhaust: {combatCard.GetType().Name}");
                return ExhaustCard(combatCard);
            }

            ModLogger.Warn($"Cannot exhaust card '{cardId}': not found in any active combat pile.");
            return false;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to exhaust card '{cardId}'", ex);
            return false;
        }
    }

    /// <summary>
    /// Enchants a specific card model with the specified enchantment in real-time,
    /// synchronizing with matching deck and combat instances.
    /// </summary>
    public static bool EnchantCard(MegaCrit.Sts2.Core.Models.CardModel card, string enchantmentId, decimal amount = 1)
    {
        if (card == null)
        {
            ModLogger.Verbose("CardDirector", "EnchantCard: card is null.");
            return false;
        }
        if (string.IsNullOrWhiteSpace(enchantmentId)) return false;

        string cardName = card.GetType().Name;
        amount = Math.Max(1, amount);
        ModLogger.Verbose("CardDirector", $"EnchantCard called: card='{cardName}', enchantment='{enchantmentId}', amount={amount}");

        try
        {
            var canonical = GameHelper.FindCanonicalEnchantmentModel(enchantmentId);
            if (canonical == null)
            {
                ModLogger.Warn($"Enchantment '{enchantmentId}' could not be resolved.");
                return false;
            }

            ApplyEnchantmentToSingleCard(card, canonical, amount);
            card.Pile?.InvokeContentsChanged();

            SyncLinkedCards(card, linked => ApplyEnchantmentToSingleCard(linked, canonical, amount));

            GameHelper.RefreshAllVisibleCards();
            ModLogger.Info($"Card '{cardName}' successfully enchanted with '{enchantmentId}' (Amount: {amount}).");
            OnDeckChanged?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to enchant card '{cardName}'", ex);
            return false;
        }
    }

    /// <summary>
    /// Clears any active enchantment from the card model immediately across deck and combat piles.
    /// </summary>
    public static bool ClearEnchantment(MegaCrit.Sts2.Core.Models.CardModel card)
    {
        if (card == null)
        {
            ModLogger.Verbose("CardDirector", "ClearEnchantment: card is null.");
            return false;
        }

        string cardName = card.GetType().Name;
        ModLogger.Verbose("CardDirector", $"ClearEnchantment called for: {cardName}");

        try
        {
            static void ClearOne(CardModel target)
            {
                try { CardCmd.ClearEnchantment(target); } catch { target.ClearEnchantmentInternal(); }
            }

            ClearOne(card);
            card.Pile?.InvokeContentsChanged();
            SyncLinkedCards(card, ClearOne);

            GameHelper.RefreshAllVisibleCards();
            ModLogger.Info($"Enchantment cleared from card '{cardName}'.");
            OnDeckChanged?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to clear enchantment on card '{cardName}'", ex);
            return false;
        }
    }

    /// <summary>
    /// Enchants the first matching card found in the player's deck or combat piles.
    /// </summary>
    public static bool EnchantCardInDeck(string cardId, string enchantmentId, decimal amount = 1)
    {
        if (string.IsNullOrWhiteSpace(cardId) || string.IsNullOrWhiteSpace(enchantmentId)) return false;
        var match = FindMatchingCard(GameHelper.GetActivePlayer(), cardId);
        if (match != null) return EnchantCard(match, enchantmentId, amount);

        ModLogger.Warn($"Card '{cardId}' not found to enchant.");
        return false;
    }

    /// <summary>
    /// Clears enchantment on the first matching card found in the player's deck or combat piles.
    /// </summary>
    public static bool ClearEnchantmentInDeck(string cardId)
    {
        if (string.IsNullOrWhiteSpace(cardId)) return false;
        var match = FindMatchingCard(GameHelper.GetActivePlayer(), cardId);
        if (match != null) return ClearEnchantment(match);

        ModLogger.Warn($"Card '{cardId}' not found to clear enchantment.");
        return false;
    }

    /// <summary>
    /// Adds a keyword/attribute (e.g. Ethereal, Exhaust, Eternal, Unplayable, Retain, Innate, Sly) to a card model in real-time,
    /// synchronizing with matching deck and combat instances.
    /// </summary>
    public static bool AddKeyword(MegaCrit.Sts2.Core.Models.CardModel card, MegaCrit.Sts2.Core.Entities.Cards.CardKeyword keyword)
    {
        if (card == null || keyword == MegaCrit.Sts2.Core.Entities.Cards.CardKeyword.None) return false;
        string cardName = card.GetType().Name;
        ModLogger.Verbose("CardDirector", $"AddKeyword called: card='{cardName}', keyword='{keyword}'");

        try
        {
            void ApplyOne(CardModel target)
            {
                try { CardCmd.ApplyKeyword(target, keyword); } catch { target.AddKeyword(keyword); }
            }

            ApplyOne(card);
            card.Pile?.InvokeContentsChanged();
            SyncLinkedCards(card, ApplyOne);

            ModLogger.Info($"Keyword '{keyword}' added to card '{cardName}'.");
            OnDeckChanged?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to add keyword '{keyword}' to card '{cardName}'", ex);
            return false;
        }
    }

    /// <summary>
    /// Removes a keyword/attribute from a card model in real-time, synchronizing across deck and combat instances.
    /// </summary>
    public static bool RemoveKeyword(MegaCrit.Sts2.Core.Models.CardModel card, MegaCrit.Sts2.Core.Entities.Cards.CardKeyword keyword)
    {
        if (card == null || keyword == MegaCrit.Sts2.Core.Entities.Cards.CardKeyword.None) return false;
        string cardName = card.GetType().Name;
        ModLogger.Verbose("CardDirector", $"RemoveKeyword called: card='{cardName}', keyword='{keyword}'");

        try
        {
            void RemoveOne(CardModel target)
            {
                try { CardCmd.RemoveKeyword(target, keyword); } catch { target.RemoveKeyword(keyword); }
            }

            RemoveOne(card);
            card.Pile?.InvokeContentsChanged();
            SyncLinkedCards(card, RemoveOne);

            ModLogger.Info($"Keyword '{keyword}' removed from card '{cardName}'.");
            OnDeckChanged?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to remove keyword '{keyword}' from card '{cardName}'", ex);
            return false;
        }
    }

    /// <summary>
    /// Toggles a keyword/attribute on a card model.
    /// </summary>
    public static bool ToggleKeyword(MegaCrit.Sts2.Core.Models.CardModel card, MegaCrit.Sts2.Core.Entities.Cards.CardKeyword keyword)
    {
        if (card == null || keyword == MegaCrit.Sts2.Core.Entities.Cards.CardKeyword.None) return false;
        if (GameHelper.HasCardKeyword(card, keyword))
        {
            return RemoveKeyword(card, keyword);
        }
        else
        {
            return AddKeyword(card, keyword);
        }
    }

    /// <summary>
    /// Adds a keyword to the first matching card found in the player's deck or combat piles.
    /// </summary>
    public static bool AddKeywordToDeck(string cardId, MegaCrit.Sts2.Core.Entities.Cards.CardKeyword keyword)
    {
        if (string.IsNullOrWhiteSpace(cardId)) return false;
        var match = FindMatchingCard(GameHelper.GetActivePlayer(), cardId);
        if (match != null) return AddKeyword(match, keyword);

        ModLogger.Warn($"Card '{cardId}' not found to add keyword '{keyword}'.");
        return false;
    }

    /// <summary>
    /// Removes a keyword from the first matching card found in the player's deck or combat piles.
    /// </summary>
    public static bool RemoveKeywordFromDeck(string cardId, MegaCrit.Sts2.Core.Entities.Cards.CardKeyword keyword)
    {
        if (string.IsNullOrWhiteSpace(cardId)) return false;
        var match = FindMatchingCard(GameHelper.GetActivePlayer(), cardId);
        if (match != null) return RemoveKeyword(match, keyword);

        ModLogger.Warn($"Card '{cardId}' not found to remove keyword '{keyword}'.");
        return false;
    }

    /// <summary>
    /// Toggles a keyword on the first matching card found in the player's deck or combat piles.
    /// </summary>
    public static bool ToggleKeywordInDeck(string cardId, MegaCrit.Sts2.Core.Entities.Cards.CardKeyword keyword)
    {
        if (string.IsNullOrWhiteSpace(cardId)) return false;
        var match = FindMatchingCard(GameHelper.GetActivePlayer(), cardId);
        if (match != null) return ToggleKeyword(match, keyword);

        ModLogger.Warn($"Card '{cardId}' not found to toggle keyword '{keyword}'.");
        return false;
    }

    private static int BatchAdjustCardUpgrades(IReadOnlyList<CardModel> cards, int delta)
    {
        if (cards == null || cards.Count == 0 || delta == 0) return 0;
        try
        {
            var player = GameHelper.GetActivePlayer();
            int steps = Math.Clamp(Math.Abs(delta), 1, 100);
            int adjusted = 0;
            var targetLevels = new Dictionary<CardModel, int>();
            var touchedPiles = new HashSet<CardPile>();
            bool deckTouched = false;

            using (CardUpgradeHooks.EnterUnlimitedUpgradeScope())
            {
                foreach (var card in cards.Where(c => c != null).Distinct().ToList())
                {
                    try
                    {
                        if (delta > 0)
                        {
                            if (card.MaxUpgradeLevel <= 0) continue;
                            for (int i = 0; i < steps; i++)
                            {
                                card.UpgradeInternal();
                                card.FinalizeUpgradeInternal();
                            }
                            targetLevels[card] = card.CurrentUpgradeLevel;
                            if (card.Pile != null) touchedPiles.Add(card.Pile);
                            if (card.DeckVersion != null && player?.Deck?.Cards != null && player.Deck.Cards.Contains(card.DeckVersion))
                            {
                                if (card.DeckVersion.CurrentUpgradeLevel != card.CurrentUpgradeLevel)
                                {
                                    SyncCardUpgradeLevel(card.DeckVersion, card.CurrentUpgradeLevel);
                                    deckTouched = true;
                                }
                                targetLevels[card.DeckVersion] = card.CurrentUpgradeLevel;
                            }
                            adjusted++;
                        }
                        else if (card.CurrentUpgradeLevel > 0)
                        {
                            int down = Math.Min(steps, card.CurrentUpgradeLevel);
                            card.DowngradeInternal(down);
                            if (RunTweaksSaveManager.TryGetCustomCardCost(card, out int customCost))
                            {
                                card.EnergyCost?.SetCustomBaseCost(customCost);
                            }
                            targetLevels[card] = card.CurrentUpgradeLevel;
                            if (card.Pile != null) touchedPiles.Add(card.Pile);
                            if (card.DeckVersion != null && player?.Deck?.Cards != null && player.Deck.Cards.Contains(card.DeckVersion))
                            {
                                if (card.DeckVersion.CurrentUpgradeLevel != card.CurrentUpgradeLevel)
                                {
                                    SyncCardUpgradeLevel(card.DeckVersion, card.CurrentUpgradeLevel);
                                    deckTouched = true;
                                }
                                targetLevels[card.DeckVersion] = card.CurrentUpgradeLevel;
                            }
                            adjusted++;
                        }
                    }
                    catch (Exception ex)
                    {
                        ModLogger.Debug($"Skipped adjusting '{card.GetType().Name}': {ex.Message}");
                    }
                }

                if (targetLevels.Count > 0 && player?.PlayerCombatState?.AllCards != null)
                {
                    foreach (var combatCard in player.PlayerCombatState.AllCards)
                    {
                        if (combatCard == null) continue;
                        int? desired = null;
                        if (combatCard.DeckVersion != null && targetLevels.TryGetValue(combatCard.DeckVersion, out int dl)) desired = dl;
                        else if (combatCard.CloneOf != null && targetLevels.TryGetValue(combatCard.CloneOf, out int cl)) desired = cl;

                        if (desired.HasValue && combatCard.CurrentUpgradeLevel != desired.Value)
                        {
                            try
                            {
                                SyncCardUpgradeLevel(combatCard, desired.Value);
                                if (combatCard.Pile != null) touchedPiles.Add(combatCard.Pile);
                            }
                            catch { }
                        }
                    }
                }
            }

            if (adjusted > 0)
            {
                foreach (var pile in touchedPiles)
                {
                    try { pile.InvokeContentsChanged(); } catch { }
                }
                if (deckTouched || (player?.Deck != null && touchedPiles.Contains(player.Deck)))
                {
                    try { player?.Deck?.InvokeContentsChanged(); } catch { }
                }
                GameHelper.RefreshAllVisibleCards();
                OnDeckChanged?.Invoke();
            }
            return adjusted;
        }
        catch (Exception ex)
        {
            ModLogger.Error("Failed to batch adjust card upgrades", ex);
            return 0;
        }
    }

    public static int UpgradeCards(IReadOnlyList<CardModel> cards, int levels = 1)
    {
        int count = BatchAdjustCardUpgrades(cards, Math.Max(1, levels));
        ModLogger.Info($"Upgraded {count} card(s).");
        return count;
    }

    public static int DowngradeCards(IReadOnlyList<CardModel> cards, int levels = 1)
    {
        int count = BatchAdjustCardUpgrades(cards, -Math.Max(1, levels));
        ModLogger.Info($"Downgraded {count} card(s).");
        return count;
    }

    /// <summary>
    /// Upgrades all cards in the player's master deck by +1 level (uncapped) and syncs linked combat instances.
    /// </summary>
    public static int UpgradeAllCardsInDeck(int levels = 1)
    {
        var player = GameHelper.GetActivePlayer();
        if (player?.Deck?.Cards == null)
        {
            ModLogger.Warn("UpgradeAllCardsInDeck: No active player deck found.");
            return 0;
        }
        return UpgradeCards(player.Deck.Cards.ToList(), levels);
    }

    public static int DowngradeAllCardsInDeck(int levels = 1)
    {
        var player = GameHelper.GetActivePlayer();
        if (player?.Deck?.Cards == null)
        {
            ModLogger.Warn("DowngradeAllCardsInDeck: No active player deck found.");
            return 0;
        }
        return DowngradeCards(player.Deck.Cards.ToList(), levels);
    }

    /// <summary>
    /// Removes all Curse and Status cards from the player's master deck and active combat piles.
    /// </summary>
    public static int RemoveAllCursesAndStatuses()
    {
        try
        {
            var player = GameHelper.GetActivePlayer();
            if (player == null)
            {
                ModLogger.Warn("RemoveAllCursesAndStatuses: No active player found.");
                return 0;
            }

            var deckMatches = new HashSet<CardModel>();
            if (player.Deck?.Cards != null)
            {
                foreach (var c in player.Deck.Cards)
                {
                    if (c != null && (c.Type == CardType.Curse || c.Type == CardType.Status))
                    {
                        deckMatches.Add(c);
                    }
                }
            }

            var matches = new List<CardModel>(deckMatches);
            if (player.PlayerCombatState != null)
            {
                matches.AddRange(player.PlayerCombatState.AllPiles
                    .Where(p => p?.Cards != null)
                    .SelectMany(p => p.Cards)
                    .Where(c => c != null && (c.Type == CardType.Curse || c.Type == CardType.Status) &&
                                (c.DeckVersion == null || !deckMatches.Contains(c.DeckVersion))));
            }

            int removed = RemoveCards(matches);
            ModLogger.Info($"Removed {removed} Curse/Status cards.");
            return removed;
        }
        catch (Exception ex)
        {
            ModLogger.Error("Failed to remove curses and statuses", ex);
            return 0;
        }
    }

    /// <summary>
    /// Sets a card's base energy cost across the entire run (and persists across Save & Quit).
    /// </summary>
    public static bool SetCardBaseCost(CardModel card, int cost)
    {
        if (card?.EnergyCost == null || card.EnergyCost.CostsX) return false;
        try
        {
            int safeCost = Math.Max(0, cost);
            void ApplyCost(CardModel target)
            {
                target.EnergyCost?.SetCustomBaseCost(safeCost);
                if (target.EnergyCost != null && target.EnergyCost.HasLocalModifiers)
                {
                    target.EnergyCost.SetThisCombat(safeCost, false);
                }
            }

            ApplyCost(card);
            card.Pile?.InvokeContentsChanged();
            SyncLinkedCards(card, ApplyCost);
            RunTweaksSaveManager.RecordCustomCardCost(card.DeckVersion ?? card, safeCost);
            GameHelper.RefreshAllVisibleCards();
            OnDeckChanged?.Invoke();
            ModLogger.Info($"Set base energy cost of '{card.GetType().Name}' to {safeCost} (persisted for run).");
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to set base cost for '{card.GetType().Name}'", ex);
            return false;
        }
    }

    /// <summary>
    /// Restores a card's canonical energy cost (accounting for upgrade level) and clears saved override.
    /// </summary>
    public static bool ResetCardCost(CardModel card)
    {
        if (card?.EnergyCost == null) return false;
        try
        {
            RunTweaksSaveManager.ClearCustomCardCost(card.DeckVersion ?? card);
            static void ResetSingle(CardModel target)
            {
                target.EnergyCost?.ResetForDowngrade();
                if (target.CurrentUpgradeLevel > 0)
                {
                    target.DowngradeInternal(0);
                }
                if (target.EnergyCost != null && target.EnergyCost.HasLocalModifiers)
                {
                    int resolvedBase = Math.Max(0, target.EnergyCost.GetWithModifiers(CostModifiers.None));
                    target.EnergyCost.SetThisCombat(resolvedBase, false);
                }
            }

            ResetSingle(card);
            card.Pile?.InvokeContentsChanged();
            SyncLinkedCards(card, ResetSingle);
            GameHelper.RefreshAllVisibleCards();
            OnDeckChanged?.Invoke();
            ModLogger.Info($"Reset energy cost of '{card.GetType().Name}' to canonical.");
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to reset energy cost for '{card.GetType().Name}'", ex);
            return false;
        }
    }

    private static CardModel? CreateDuplicateCardInstance(CardModel source, Player player, bool combatScoped)
    {
        CardModel? clone = null;
        if (combatScoped && source.Pile != null && source.Pile.Type.IsCombatPile())
        {
            try
            {
                clone = source.CreateClone();
                var combatState = GameHelper.GetCombatState();
                if (clone != null && combatState != null && !combatState.ContainsCard(clone))
                {
                    combatState.AddCard(clone, player);
                }
                return clone;
            }
            catch { }
        }

        if (!combatScoped && player.RunState is RunState rs && (source.Pile == null || !source.Pile.Type.IsCombatPile()))
        {
            try
            {
                clone = rs.CloneCard(source);
                if (clone != null) return clone;
            }
            catch { }
        }

        var canonical = source.CanonicalInstance ?? source;
        clone = combatScoped
            ? GameHelper.CreateCombatCardForPlayer(canonical, player)
            : GameHelper.CreateCardForPlayer(canonical, player);

        if (clone != null)
        {
            try
            {
                using var _ = CardUpgradeHooks.EnterUnlimitedUpgradeScope();
                while (clone.CurrentUpgradeLevel < source.CurrentUpgradeLevel)
                {
                    clone.UpgradeInternal();
                    clone.FinalizeUpgradeInternal();
                }
            }
            catch { }
            if (RunTweaksSaveManager.TryGetCustomCardCost(source, out int customCost))
            {
                try { clone.EnergyCost?.SetCustomBaseCost(customCost); } catch { }
            }
            if (source.Enchantment != null)
            {
                try { ApplyEnchantmentToSingleCard(clone, source.Enchantment.CanonicalInstance ?? source.Enchantment, source.Enchantment.Amount); } catch { }
            }
        }
        return clone;
    }

    /// <summary>
    /// Duplicates a card either into the active combat hand or into the master deck.
    /// </summary>
    public static bool DuplicateCard(CardModel card, bool toHand)
    {
        if (card == null) return false;
        try
        {
            var player = GameHelper.GetActivePlayer();
            if (player == null)
            {
                ModLogger.Warn("DuplicateCard: No active player found.");
                return false;
            }

            if (toHand)
            {
                if (player.PlayerCombatState?.Hand == null)
                {
                    ModLogger.Warn("DuplicateCard(toHand=true): Player is not in combat.");
                    return false;
                }

                var handCopy = CreateDuplicateCardInstance(card, player, combatScoped: true);
                if (handCopy == null) return false;

                try
                {
                    TaskHelper.RunSafely(CardPileCmd.Add(handCopy, PileType.Hand, CardPilePosition.Top, null, false));
                }
                catch
                {
                    player.PlayerCombatState.Hand.AddInternal(handCopy, -1, false);
                    player.PlayerCombatState.Hand.InvokeContentsChanged();
                    player.PlayerCombatState.Hand.InvokeCardAddFinished();
                }

                ModLogger.Info($"Duplicated card '{card.GetType().Name}' into combat hand.");
                OnDeckChanged?.Invoke();
                return true;
            }

            if (player.Deck == null) return false;
            var deckCopy = CreateDuplicateCardInstance(card, player, combatScoped: false);
            if (deckCopy == null) return false;

            player.Deck.AddInternal(deckCopy, -1, false);
            if (RunTweaksSaveManager.TryGetCustomCardCost(card, out int customDeckCost))
            {
                try { deckCopy.EnergyCost?.SetCustomBaseCost(customDeckCost); } catch { }
                RunTweaksSaveManager.RecordCustomCardCost(deckCopy, customDeckCost);
            }
            player.Deck.InvokeContentsChanged();
            player.Deck.InvokeCardAddFinished();

            if (player.PlayerCombatState?.DrawPile != null)
            {
                var drawCopy = CreateDuplicateCardInstance(card, player, combatScoped: true);
                if (drawCopy != null)
                {
                    drawCopy.DeckVersion = deckCopy;
                    try
                    {
                        TaskHelper.RunSafely(CardPileCmd.Add(drawCopy, PileType.Draw, CardPilePosition.Top, null, true));
                    }
                    catch
                    {
                        player.PlayerCombatState.DrawPile.AddInternal(drawCopy, -1, false);
                        player.PlayerCombatState.DrawPile.InvokeContentsChanged();
                    }
                }
            }

            ModLogger.Info($"Duplicated card '{card.GetType().Name}' into Master Deck.");
            OnDeckChanged?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to duplicate card '{card.GetType().Name}'", ex);
            return false;
        }
    }

    /// <summary>
    /// Transforms a card into a random card using CardCmd.TransformToRandom.
    /// </summary>
    public static bool TransformCardRandom(CardModel card)
    {
        if (card == null || _isTransformingCard) return false;
        if (!card.IsTransformable || card.Pile == null)
        {
            ModLogger.Warn($"TransformCardRandom: Card '{card.GetType().Name}' is not transformable or has no host pile.");
            return false;
        }
        try
        {
            var player = GameHelper.GetActivePlayer();
            var rng = player?.PlayerRng?.Transformations
                ?? (player?.RunState as RunState)?.Rng?.UpFront
                ?? GameHelper.CreateRng((ulong)Environment.TickCount64, "AIOTweaksTransform");

            _isTransformingCard = true;
            TaskHelper.RunSafely(TransformCardRandomAsync(card, rng));
            ModLogger.Info($"Transforming card '{card.GetType().Name}' randomly.");
            return true;
        }
        catch (Exception ex)
        {
            _isTransformingCard = false;
            ModLogger.Error($"Failed to transform card '{card.GetType().Name}'", ex);
            return false;
        }
    }

    private static async System.Threading.Tasks.Task TransformCardRandomAsync(CardModel card, MegaCrit.Sts2.Core.Random.Rng rng)
    {
        bool wasInHand = card.Pile?.Type == PileType.Hand;
        try
        {
            await CardCmd.TransformToRandom(card, rng, MegaCrit.Sts2.Core.Nodes.CommonUi.CardPreviewStyle.None);
            if (wasInHand && NPlayerHand.Instance != null)
            {
                try { NPlayerHand.Instance.ForceRefreshCardIndices(); } catch { }
            }
            RunTweaksSaveManager.SyncCustomCardCostsToSnapshot(GameHelper.GetActivePlayer());
            GameHelper.RefreshAllVisibleCards();
            OnDeckChanged?.Invoke();
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Async TransformToRandom failed for '{card.GetType().Name}'", ex);
        }
        finally
        {
            _isTransformingCard = false;
        }
    }
}
