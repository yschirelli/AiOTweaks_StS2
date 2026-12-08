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

namespace AIOTweaks.Cheats;

/// <summary>
/// Atomic director for deck and hand manipulation (spawning cards, upgrading, removing).
/// Directly and immediately modifies the player's master deck and active combat piles without queueing.
/// </summary>
public static class CardDirector
{
    public static event Action? OnDeckChanged;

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
                    if (upgraded)
                    {
                        try
                        {
                            newCard.UpgradeInternal();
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
                                if (upgraded && !combatCard.IsUpgraded)
                                {
                                    combatCard.UpgradeInternal();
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
        return RemoveCardInternal(card, GameHelper.GetActivePlayer(), notify: true);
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
        string cardName = card.GetType().Name;
        ModLogger.Verbose("CardDirector", $"ToggleUpgradeCard called for: {cardName} (Currently Upgraded={card.IsUpgraded})");
        try
        {
            bool targetUpgraded = !card.IsUpgraded;
            if (card.IsUpgraded)
            {
                card.DowngradeInternal();
                ModLogger.Info($"Card '{cardName}' downgraded.");
            }
            else
            {
                card.UpgradeInternal();
                ModLogger.Info($"Card '{cardName}' upgraded.");
            }
            card.Pile?.InvokeContentsChanged();

            SyncLinkedCards(card, linked =>
            {
                if (linked.IsUpgraded != targetUpgraded)
                {
                    if (targetUpgraded) linked.UpgradeInternal(); else linked.DowngradeInternal();
                }
            });

            OnDeckChanged?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to toggle upgrade for card '{cardName}'", ex);
            return false;
        }
    }

    /// <summary>
    /// Toggles upgrade on the first matching card found in the player's deck or combat piles.
    /// </summary>
    public static bool ToggleUpgradeInDeck(string cardId)
    {
        ModLogger.Verbose("CardDirector", $"ToggleUpgradeInDeck called for: '{cardId}'");
        if (string.IsNullOrWhiteSpace(cardId)) return false;
        try
        {
            var match = FindMatchingCard(GameHelper.GetActivePlayer(), cardId);
            if (match != null)
            {
                ModLogger.Verbose("CardDirector", $"Found matching card to toggle upgrade: {match.GetType().Name}");
                return ToggleUpgradeCard(match);
            }

            ModLogger.Verbose("CardDirector", $"Card '{cardId}' not directly found in deck; executing DevConsole command 'upgrade {cardId}'");
            GameHelper.ExecuteConsoleCommand($"upgrade {cardId}");
            ModLogger.Info($"Attempted to upgrade card '{cardId}' via DevConsole fallback.");
            OnDeckChanged?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to upgrade card '{cardId}' in deck", ex);
            return false;
        }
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

    /// <summary>
    /// Upgrades all non-upgraded upgradable cards in the player's master deck and syncs linked combat instances.
    /// </summary>
    public static int UpgradeAllCardsInDeck()
    {
        try
        {
            var player = GameHelper.GetActivePlayer();
            if (player?.Deck?.Cards == null)
            {
                ModLogger.Warn("UpgradeAllCardsInDeck: No active player deck found.");
                return 0;
            }

            int upgraded = 0;
            var upgradedDeckCards = new HashSet<CardModel>();
            foreach (var card in player.Deck.Cards.ToList())
            {
                if (card != null && !card.IsUpgraded && card.CurrentUpgradeLevel < card.MaxUpgradeLevel)
                {
                    try
                    {
                        card.UpgradeInternal();
                        upgradedDeckCards.Add(card);
                        upgraded++;
                    }
                    catch (Exception ex)
                    {
                        ModLogger.Debug($"Skipped upgrading '{card.GetType().Name}': {ex.Message}");
                    }
                }
            }

            if (upgradedDeckCards.Count > 0 && player.PlayerCombatState?.AllCards != null)
            {
                var touchedPiles = new HashSet<CardPile>();
                foreach (var combatCard in player.PlayerCombatState.AllCards)
                {
                    if (combatCard == null) continue;
                    bool linked = (combatCard.DeckVersion != null && upgradedDeckCards.Contains(combatCard.DeckVersion)) ||
                                  (combatCard.CloneOf != null && upgradedDeckCards.Contains(combatCard.CloneOf));
                    if (linked && !combatCard.IsUpgraded && combatCard.CurrentUpgradeLevel < combatCard.MaxUpgradeLevel)
                    {
                        try
                        {
                            combatCard.UpgradeInternal();
                            if (combatCard.Pile != null) touchedPiles.Add(combatCard.Pile);
                        }
                        catch { }
                    }
                }
                foreach (var pile in touchedPiles)
                {
                    try { pile.InvokeContentsChanged(); } catch { }
                }
            }

            if (upgraded > 0)
            {
                player.Deck.InvokeContentsChanged();
                GameHelper.RefreshAllVisibleCards();
                OnDeckChanged?.Invoke();
            }

            ModLogger.Info($"Upgraded {upgraded} cards in Master Deck.");
            return upgraded;
        }
        catch (Exception ex)
        {
            ModLogger.Error("Failed to upgrade all cards in deck", ex);
            return 0;
        }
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

            int removed = 0;
            if (player.Deck?.Cards != null)
            {
                var deckMatches = player.Deck.Cards
                    .Where(c => c != null && (c.Type == CardType.Curse || c.Type == CardType.Status))
                    .ToList();
                foreach (var card in deckMatches)
                {
                    if (RemoveCard(card))
                    {
                        removed++;
                    }
                }
            }

            if (player.PlayerCombatState != null)
            {
                var combatMatches = player.PlayerCombatState.AllPiles
                    .Where(p => p?.Cards != null)
                    .SelectMany(p => p.Cards)
                    .Where(c => c != null && (c.Type == CardType.Curse || c.Type == CardType.Status))
                    .Distinct()
                    .ToList();
                foreach (var card in combatMatches)
                {
                    if (RemoveCard(card))
                    {
                        removed++;
                    }
                }
            }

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
    /// Sets a card's energy cost for the remainder of the current combat.
    /// </summary>
    public static bool SetCardCombatCost(CardModel card, int cost)
    {
        if (card == null) return false;
        try
        {
            int safeCost = Math.Max(0, cost);
            card.EnergyCost?.SetThisCombat(safeCost, false);
            card.Pile?.InvokeContentsChanged();
            SyncLinkedCards(card, linked => linked.EnergyCost?.SetThisCombat(safeCost, false));
            GameHelper.RefreshAllVisibleCards();
            OnDeckChanged?.Invoke();
            ModLogger.Info($"Set combat energy cost of '{card.GetType().Name}' to {safeCost}.");
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to set combat cost for '{card.GetType().Name}'", ex);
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
            if (source.IsUpgraded && !clone.IsUpgraded)
            {
                try { clone.UpgradeInternal(); } catch { }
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
        if (card == null) return false;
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

            TaskHelper.RunSafely(TransformCardRandomAsync(card, rng));
            ModLogger.Info($"Transforming card '{card.GetType().Name}' randomly.");
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to transform card '{card.GetType().Name}'", ex);
            return false;
        }
    }

    private static async System.Threading.Tasks.Task TransformCardRandomAsync(CardModel card, MegaCrit.Sts2.Core.Random.Rng rng)
    {
        try
        {
            await CardCmd.TransformToRandom(card, rng, MegaCrit.Sts2.Core.Nodes.CommonUi.CardPreviewStyle.HorizontalLayout);
            GameHelper.RefreshAllVisibleCards();
            OnDeckChanged?.Invoke();
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Async TransformToRandom failed for '{card.GetType().Name}'", ex);
        }
    }
}
