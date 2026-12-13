using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using AIOTweaks.Core;
using AIOTweaks.Core.Config;
using AIOTweaks.Core.Logging;
using AIOTweaks.Core.State;
using AIOTweaks.Cheats;
using AIOTweaks.Hooks;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace AIOTweaks.UI.Menu;

public partial class ModSettingsDialog : CanvasLayer
{
    private TabContainer? _cardsSubTabs;
    private Action? _syncDefaultCardPoolFilter;
    private bool _hasUserEditedPoolFilter = false;
    private Button? _addSelectedCardsBtn;
    private Button? _addSelectedToHandBtn;
    private readonly Dictionary<string, HashSet<MegaCrit.Sts2.Core.Models.CardModel>> _selectedPileCards = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<MegaCrit.Sts2.Core.Models.CardModel>> _currentPileCards = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Dictionary<MegaCrit.Sts2.Core.Models.CardModel, (CheckBox Check, StyleBoxFlat Style, Color DefaultBorder)>> _pileTileWidgets = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Action> _updatePileSelectionButtons = new(StringComparer.OrdinalIgnoreCase);

    private Control BuildCardsTab()
    {
        var cardsRoot = new VBoxContainer { Name = "Cards", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        
        var subTabs = new TabContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _cardsSubTabs = subTabs;
        cardsRoot.AddChild(subTabs);

        subTabs.AddChild(BuildAvailableCardsSubTab());
        subTabs.AddChild(BuildDeckSubTab());
        subTabs.AddChild(BuildCombatPileSubTab("hand", "Hand", "Combat Hand:", new Color(0.4f, 0.9f, 1f), out _handTitleLabel, out _handGrid));
        subTabs.AddChild(BuildCombatPileSubTab("draw", "Draw", "Draw Pile:", new Color(1f, 0.9f, 0.4f), out _drawTitleLabel, out _drawGrid));
        subTabs.AddChild(BuildCombatPileSubTab("discard", "Discard", "Discard Pile:", new Color(1f, 0.4f, 0.4f), out _discardTitleLabel, out _discardGrid));
        subTabs.AddChild(BuildCombatPileSubTab("exhaust", "Exhaust", "Exhaust Pile:", new Color(0.85f, 0.5f, 1f), out _exhaustTitleLabel, out _exhaustGrid));

        subTabs.SetTabIcon(0, ModIcons.Get("catalog", new Color(0.40f, 0.80f, 1f)));
        subTabs.SetTabIcon(1, ModIcons.Get("deck", new Color(0.45f, 0.95f, 0.55f)));
        subTabs.SetTabIcon(2, ModIcons.Get("hand", new Color(0.40f, 0.90f, 1f)));
        subTabs.SetTabIcon(3, ModIcons.Get("draw", new Color(1f, 0.88f, 0.38f)));
        subTabs.SetTabIcon(4, ModIcons.Get("discard", new Color(1f, 0.45f, 0.45f)));
        subTabs.SetTabIcon(5, ModIcons.Get("exhaust", new Color(0.85f, 0.50f, 1f)));

        AttachTabAnimations(subTabs, new Color(0.4f, 0.8f, 1f, 0.95f));

        subTabs.TabChanged += (subTabIdx) => RefreshRealTimeCardTabs();

        return cardsRoot;
    }

    private Control BuildAvailableCardsSubTab()
    {
        var root = new VBoxContainer
        {
            Name = "Catalog",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        root.AddThemeConstantOverride("separation", 8);

        var titleBox = new HBoxContainer();
        titleBox.AddThemeConstantOverride("separation", 6);
        titleBox.AddChild(new Label { Text = "Cards:", Modulate = new Color(0.4f, 0.8f, 1f), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });

        static void ApplyCatalogCardBorder(StyleBoxFlat style, bool selected)
        {
            style.BorderColor = selected
                ? new Color(0.35f, 0.88f, 1f, 1f)
                : new Color(0.28f, 0.32f, 0.45f, 0.8f);
            style.BgColor = selected
                ? new Color(0.14f, 0.20f, 0.28f, 0.98f)
                : new Color(0.14f, 0.15f, 0.20f, 0.95f);
        }

        void UpdateCatalogSelectionButtons()
        {
            int count = _availableCardEntries.Count(e => e.SelectCheckBox?.ButtonPressed == true);
            if (_addSelectedCardsBtn != null && GodotObject.IsInstanceValid(_addSelectedCardsBtn))
            {
                _addSelectedCardsBtn.Text = $"Add Selected ({count})";
                _addSelectedCardsBtn.Disabled = count == 0;
            }
            if (_addSelectedToHandBtn != null && GodotObject.IsInstanceValid(_addSelectedToHandBtn))
            {
                _addSelectedToHandBtn.Text = $"+Hand ({count})";
                _addSelectedToHandBtn.Disabled = count == 0 || !GameHelper.IsInCombat();
            }
        }

        void SetCatalogEntriesChecked(bool checkOnlyVisible)
        {
            foreach (var entry in _availableCardEntries)
            {
                bool target = checkOnlyVisible ? (entry.Container.Visible ? true : entry.SelectCheckBox?.ButtonPressed == true) : false;
                if (entry.SelectCheckBox != null && entry.SelectCheckBox.ButtonPressed != target)
                {
                    entry.SelectCheckBox.SetPressedNoSignal(target);
                }
                if (entry.CardStyle != null)
                {
                    ApplyCatalogCardBorder(entry.CardStyle, target);
                }
            }
            UpdateCatalogSelectionButtons();
        }

        var selectAllBtn = new Button { Text = "Select All", TooltipText = "Select all currently filtered cards" };
        selectAllBtn.Pressed += () => SetCatalogEntriesChecked(checkOnlyVisible: true);
        titleBox.AddChild(selectAllBtn);

        var unselectAllBtn = new Button { Text = "Unselect All", TooltipText = "Clear card selection" };
        unselectAllBtn.Pressed += () => SetCatalogEntriesChecked(checkOnlyVisible: false);
        titleBox.AddChild(unselectAllBtn);

        _addSelectedCardsBtn = new Button
        {
            Text = "Add Selected (0)",
            Icon = ModIcons.Get("add", new Color(0.45f, 0.95f, 0.65f)),
            Disabled = true,
            TooltipText = "Add all selected cards to your Master Deck (and Draw Pile in combat)"
        };
        _addSelectedCardsBtn.Pressed += () =>
        {
            var selectedIds = _availableCardEntries
                .Where(e => e.SelectCheckBox?.ButtonPressed == true)
                .Select(e => e.Id)
                .ToList();
            if (selectedIds.Count == 0) return;

            void DoAdd()
            {
                CardDirector.AddCardsToDeck(selectedIds);
                SetCatalogEntriesChecked(checkOnlyVisible: false);
            }

            if (selectedIds.Count > 15)
            {
                ShowConfirmModal(
                    "Add Selected Cards",
                    $"Add {selectedIds.Count} selected cards to your deck?",
                    DoAdd,
                    confirmText: $"Add {selectedIds.Count}",
                    isDestructive: false);
            }
            else
            {
                DoAdd();
            }
        };
        titleBox.AddChild(_addSelectedCardsBtn);

        _addSelectedToHandBtn = new Button
        {
            Text = "+Hand (0)",
            Icon = ModIcons.Get("hand", new Color(0.40f, 0.90f, 1f)),
            Disabled = true,
            TooltipText = "Spawn all selected cards directly into your combat hand (requires active combat)"
        };
        _addSelectedToHandBtn.Pressed += () =>
        {
            var selectedIds = _availableCardEntries
                .Where(e => e.SelectCheckBox?.ButtonPressed == true)
                .Select(e => e.Id)
                .ToList();
            if (selectedIds.Count == 0) return;
            CardDirector.SpawnCardsInHand(selectedIds);
            SetCatalogEntriesChecked(checkOnlyVisible: false);
        };
        titleBox.AddChild(_addSelectedToHandBtn);

        root.AddChild(titleBox);

        var filterRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var searchInput = new LineEdit
        {
            PlaceholderText = "Search cards...",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClearButtonEnabled = true
        };
        filterRow.AddChild(searchInput);

        Action? applyFilter = null;
        var charPools = GameHelper.GetAvailableCharacterCardPools();
        var poolItems = charPools.Select(p => (Value: p.Item1, DisplayName: p.Item2)).ToList();
        var selectedPools = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var poolFilter = AddMultiSelectFilter(
            filterRow,
            "All Pools",
            "Pools",
            160,
            poolItems,
            selectedPools,
            () => applyFilter?.Invoke(),
            () => _hasUserEditedPoolFilter = true);

        var selectedTypes = new HashSet<MegaCrit.Sts2.Core.Entities.Cards.CardType>();
        var cardTypes = new[]
        {
            MegaCrit.Sts2.Core.Entities.Cards.CardType.Attack,
            MegaCrit.Sts2.Core.Entities.Cards.CardType.Skill,
            MegaCrit.Sts2.Core.Entities.Cards.CardType.Power,
            MegaCrit.Sts2.Core.Entities.Cards.CardType.Status,
            MegaCrit.Sts2.Core.Entities.Cards.CardType.Curse
        };
        AddMultiSelectFilter(
            filterRow,
            "All Types",
            "Types",
            140,
            cardTypes.Select(t => (Value: t, DisplayName: t.ToString())).ToList(),
            selectedTypes,
            () => applyFilter?.Invoke());

        var selectedRarities = new HashSet<MegaCrit.Sts2.Core.Entities.Cards.CardRarity>();
        var cardRarities = new[]
        {
            MegaCrit.Sts2.Core.Entities.Cards.CardRarity.Basic,
            MegaCrit.Sts2.Core.Entities.Cards.CardRarity.Common,
            MegaCrit.Sts2.Core.Entities.Cards.CardRarity.Uncommon,
            MegaCrit.Sts2.Core.Entities.Cards.CardRarity.Rare,
            MegaCrit.Sts2.Core.Entities.Cards.CardRarity.Ancient,
            MegaCrit.Sts2.Core.Entities.Cards.CardRarity.Event,
            MegaCrit.Sts2.Core.Entities.Cards.CardRarity.Curse
        };
        AddMultiSelectFilter(
            filterRow,
            "All Rarities",
            "Rarities",
            140,
            cardRarities.Select(r => (Value: r, DisplayName: r.ToString())).ToList(),
            selectedRarities,
            () => applyFilter?.Invoke());

        root.AddChild(filterRow);
        root.AddChild(new HSeparator());

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        root.AddChild(scroll);

        var grid = new GridContainer 
        { 
            Columns = 4, 
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        grid.AddThemeConstantOverride("h_separation", 15);
        grid.AddThemeConstantOverride("v_separation", 15);
        scroll.AddChild(grid);

        var allCards = AIOTweaks.Core.GameHelper.GetAllCardIds();
        var cardToPool = AIOTweaks.Core.GameHelper.GetCardPoolMapping();
        _availableCardEntries.Clear();

        foreach (var c in allCards)
        {
            var canonical = GameHelper.FindCanonicalCardModel(c);
            string fullTooltip = canonical != null ? GameHelper.GetCardFullTooltip(canonical) : c;

            var panel = new FormattedTooltipPanel 
            { 
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                TooltipText = fullTooltip
            };
            var style = new StyleBoxFlat 
            { 
                BgColor = new Color(0.14f, 0.15f, 0.20f, 0.95f), 
                BorderColor = new Color(0.28f, 0.32f, 0.45f, 0.8f),
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 8, 
                CornerRadiusTopRight = 8, 
                CornerRadiusBottomLeft = 8, 
                CornerRadiusBottomRight = 8 
            };
            panel.AddThemeStyleboxOverride("panel", style);

            var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Pass };
            margin.AddThemeConstantOverride("margin_top", 8);
            margin.AddThemeConstantOverride("margin_bottom", 8);
            margin.AddThemeConstantOverride("margin_left", 8);
            margin.AddThemeConstantOverride("margin_right", 8);
            panel.AddChild(margin);

            var cardVbox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Pass };
            margin.AddChild(cardVbox);

            var selectRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Pass };
            var selectCb = new CheckBox
            {
                Text = "",
                TooltipText = "Select card for batch add"
            };
            selectCb.Toggled += active =>
            {
                ApplyCatalogCardBorder(style, active);
                UpdateCatalogSelectionButtons();
            };
            selectRow.AddChild(selectCb);
            cardVbox.AddChild(selectRow);

            Texture2D? tex = canonical?.Portrait;
            if (tex == null && !string.IsNullOrEmpty(canonical?.PortraitPath))
            {
                try { tex = GD.Load<Texture2D>(canonical.PortraitPath); } catch {}
            }
            if (tex == null)
            {
                var texPath = GameHelper.GetCardPortraitPath(c);
                if (!string.IsNullOrEmpty(texPath))
                {
                    try { tex = GD.Load<Texture2D>(texPath); } catch {}
                }
            }

            if (tex != null)
            {
                var texRect = new TextureRect 
                { 
                    Texture = tex, 
                    ExpandMode = TextureRect.ExpandModeEnum.FitWidth, 
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    CustomMinimumSize = new Vector2(100, 110),
                    SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
                    MouseFilter = Control.MouseFilterEnum.Pass
                };
                cardVbox.AddChild(texRect);
            }

            string cardTitle = !string.IsNullOrWhiteSpace(canonical?.Title) ? canonical.Title : c;
            var lbl = new FormattedTooltipLabel 
            { 
                Text = cardTitle, 
                CustomMinimumSize = new Vector2(110, 24), 
                ClipText = true, 
                HorizontalAlignment = HorizontalAlignment.Center,
                TooltipText = fullTooltip
            };
            cardVbox.AddChild(lbl);

            if (canonical != null)
            {
                string costText = canonical.EnergyCost?.CostsX == true ? "X" : (canonical.EnergyCost?.Canonical >= 0 ? canonical.EnergyCost.Canonical.ToString() : "-");
                var badgeLbl = new FormattedTooltipLabel
                {
                    Text = $"[{costText}E | {canonical.Type}]",
                    CustomMinimumSize = new Vector2(110, 18),
                    ClipText = true,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Modulate = new Color(0.7f, 0.75f, 0.85f, 0.8f),
                    TooltipText = fullTooltip
                };
                cardVbox.AddChild(badgeLbl);

                var canonicalKws = GameHelper.GetCardKeywords(canonical);
                if (canonicalKws != null && canonicalKws.Count > 0)
                {
                    var kwHBox = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Pass };
                    kwHBox.AddThemeConstantOverride("separation", 2);
                    foreach (var kw in canonicalKws)
                    {
                        if (kw == MegaCrit.Sts2.Core.Entities.Cards.CardKeyword.None) continue;
                        var kwLbl = new FormattedTooltipLabel
                        {
                            Text = $"[{kw}]",
                            Modulate = GameHelper.GetKeywordBadgeColor(kw),
                            TooltipText = fullTooltip
                        };
                        kwHBox.AddChild(kwLbl);
                    }
                    cardVbox.AddChild(kwHBox);
                }
            }

            var actionGrid = new GridContainer 
            { 
                Columns = 2, 
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter 
            };
            actionGrid.AddThemeConstantOverride("h_separation", 6);
            actionGrid.AddThemeConstantOverride("v_separation", 4);

            string cardId = c;
            var addBtn = new Button { Text = "+Deck", TooltipText = "Add to deck" };
            addBtn.Pressed += () => CardDirector.AddCardToDeck(cardId);
            var addUpBtn = new Button { Text = "+Deck(Up)", TooltipText = "Add upgraded to deck" };
            addUpBtn.Pressed += () => CardDirector.AddCardToDeck(cardId, true);
            var handBtn = new Button { Text = "+Hand", TooltipText = "Add to hand" };
            handBtn.Pressed += () => CardDirector.SpawnCardInHand(cardId);

            actionGrid.AddChild(addBtn);
            actionGrid.AddChild(addUpBtn);
            actionGrid.AddChild(handBtn);
            cardVbox.AddChild(actionGrid);

            grid.AddChild(panel);
            string poolId = cardToPool.TryGetValue(c, out var pId) ? pId : "";
            var cardType = canonical?.Type ?? MegaCrit.Sts2.Core.Entities.Cards.CardType.Attack;
            var cardRarity = canonical?.Rarity ?? MegaCrit.Sts2.Core.Entities.Cards.CardRarity.Common;
            var entry = new ItemEntry(c, panel, lbl, poolId, cardType, cardRarity)
            {
                SelectCheckBox = selectCb,
                CardStyle = style
            };
            _availableCardEntries.Add(entry);
        }

        applyFilter = () =>
        {
            string q = searchInput.Text.Trim();

            foreach (var entry in _availableCardEntries)
            {
                bool matchesSearch = string.IsNullOrEmpty(q) ||
                                     entry.SearchText.Contains(q, StringComparison.OrdinalIgnoreCase);
                bool matchesPool = selectedPools.Count == 0 || (!string.IsNullOrEmpty(entry.PoolId) && selectedPools.Contains(entry.PoolId));
                bool matchesType = selectedTypes.Count == 0 || selectedTypes.Contains(entry.CardType);
                bool matchesRarity = selectedRarities.Count == 0 || selectedRarities.Contains(entry.CardRarity);

                entry.Container.Visible = matchesSearch && matchesPool && matchesType && matchesRarity;
            }
        };

        _syncDefaultCardPoolFilter = () =>
        {
            if (_hasUserEditedPoolFilter) return;
            string? activePoolId = GameHelper.GetCurrentPlayerCharacterPoolId();
            selectedPools.Clear();
            for (int i = 0; i < charPools.Count; i++)
            {
                bool match = !string.IsNullOrEmpty(activePoolId) &&
                             charPools[i].Item1.Equals(activePoolId, StringComparison.OrdinalIgnoreCase);
                poolFilter.Popup.SetItemChecked(3 + i, match);
                if (match)
                {
                    selectedPools.Add(charPools[i].Item1);
                }
            }
            poolFilter.UpdateText();
            applyFilter();
        };

        searchInput.TextChanged += _ => applyFilter();
        _syncDefaultCardPoolFilter();

        return root;
    }

    private (MenuButton Button, PopupMenu Popup, Action UpdateText) AddMultiSelectFilter<T>(
        HBoxContainer parentRow,
        string allLabel,
        string pluralNoun,
        float minWidth,
        IReadOnlyList<(T Value, string DisplayName)> items,
        HashSet<T> selectedSet,
        Action onChanged,
        Action? onUserInteract = null)
    {
        const int itemOffset = 3;
        var button = new MenuButton
        {
            Text = allLabel,
            CustomMinimumSize = new Vector2(minWidth, 0),
            Flat = false
        };
        var popup = button.GetPopup();
        popup.HideOnCheckableItemSelection = false;
        popup.AddItem("Select All", 0);
        popup.AddItem("Clear", 1);
        popup.AddSeparator();

        for (int i = 0; i < items.Count; i++)
        {
            popup.AddCheckItem(items[i].DisplayName, itemOffset + i);
        }

        void UpdateText()
        {
            if (selectedSet.Count == 0)
            {
                button.Text = allLabel;
            }
            else if (selectedSet.Count == 1)
            {
                T single = selectedSet.First();
                string? displayName = null;
                for (int i = 0; i < items.Count; i++)
                {
                    if (EqualityComparer<T>.Default.Equals(items[i].Value, single))
                    {
                        displayName = items[i].DisplayName;
                        break;
                    }
                }
                button.Text = displayName ?? single?.ToString() ?? allLabel;
            }
            else
            {
                button.Text = $"{selectedSet.Count} {pluralNoun}";
            }
        }

        popup.IndexPressed += (long index) =>
        {
            onUserInteract?.Invoke();
            int idx = (int)index;
            if (idx == 0)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    popup.SetItemChecked(itemOffset + i, true);
                    selectedSet.Add(items[i].Value);
                }
            }
            else if (idx == 1)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    popup.SetItemChecked(itemOffset + i, false);
                }
                selectedSet.Clear();
            }
            else if (idx >= itemOffset)
            {
                int listIdx = idx - itemOffset;
                if (listIdx >= 0 && listIdx < items.Count)
                {
                    bool isChecked = !popup.IsItemChecked(idx);
                    popup.SetItemChecked(idx, isChecked);
                    if (isChecked) selectedSet.Add(items[listIdx].Value);
                    else selectedSet.Remove(items[listIdx].Value);
                }
            }
            UpdateText();
            onChanged();
        };

        UpdateText();
        parentRow.AddChild(button);
        return (button, popup, UpdateText);
    }

    private HashSet<MegaCrit.Sts2.Core.Models.CardModel> GetOrCreatePileSelection(string pileKey)
    {
        if (!_selectedPileCards.TryGetValue(pileKey, out var set))
        {
            set = new HashSet<MegaCrit.Sts2.Core.Models.CardModel>();
            _selectedPileCards[pileKey] = set;
        }
        return set;
    }

    private static void ApplyPileCardBorder(StyleBoxFlat style, bool selected)
    {
        style.BgColor = selected
            ? new Color(0.15f, 0.22f, 0.30f, 0.98f)
            : new Color(0.15f, 0.15f, 0.20f, 0.90f);
        style.BorderColor = selected
            ? new Color(0.35f, 0.88f, 1f, 1f)
            : new Color(0.26f, 0.28f, 0.36f, 0.70f);
    }

    private void AddPileSelectionToolbarButtons(
        HBoxContainer titleBox,
        string pileKey,
        string removeModalTitle,
        Action? extraUpdate = null)
    {
        titleBox.AddThemeConstantOverride("separation", 6);
        var selectedSet = GetOrCreatePileSelection(pileKey);

        void ApplyBulkCheck(bool checkAll)
        {
            selectedSet.Clear();
            if (checkAll && _currentPileCards.TryGetValue(pileKey, out var list))
            {
                foreach (var c in list)
                {
                    if (c != null) selectedSet.Add(c);
                }
            }

            if (_pileTileWidgets.TryGetValue(pileKey, out var widgets))
            {
                foreach (var kvp in widgets)
                {
                    bool isChecked = selectedSet.Contains(kvp.Key);
                    if (kvp.Value.Check != null && GodotObject.IsInstanceValid(kvp.Value.Check))
                    {
                        kvp.Value.Check.SetPressedNoSignal(isChecked);
                    }
                    if (kvp.Value.Style != null)
                    {
                        ApplyPileCardBorder(kvp.Value.Style, isChecked);
                    }
                }
            }
            _updatePileSelectionButtons.GetValueOrDefault(pileKey)?.Invoke();
        }

        var selectAllBtn = new Button { Text = "Select All", TooltipText = "Select all cards in this view" };
        selectAllBtn.Pressed += () => ApplyBulkCheck(true);
        titleBox.AddChild(selectAllBtn);

        var unselectAllBtn = new Button { Text = "Unselect All", TooltipText = "Clear selection" };
        unselectAllBtn.Pressed += () => ApplyBulkCheck(false);
        titleBox.AddChild(unselectAllBtn);

        var rmSelectedBtn = new Button
        {
            Text = "Remove Selected (0)",
            Icon = ModIcons.Get("delete", new Color(1f, 0.45f, 0.45f)),
            Disabled = true,
            TooltipText = "Remove all checked cards"
        };
        rmSelectedBtn.Pressed += () =>
        {
            var toRemove = selectedSet.ToList();
            if (toRemove.Count == 0) return;
            ShowDeckConfirmation(
                removeModalTitle,
                $"Remove {toRemove.Count} selected card(s)?",
                () =>
                {
                    CardDirector.RemoveCards(toRemove);
                    selectedSet.Clear();
                },
                confirmText: $"Remove {toRemove.Count}",
                isDestructive: true);
        };
        titleBox.AddChild(rmSelectedBtn);

        _updatePileSelectionButtons[pileKey] = () =>
        {
            int count = selectedSet.Count;
            if (GodotObject.IsInstanceValid(rmSelectedBtn))
            {
                rmSelectedBtn.Text = $"Remove Selected ({count})";
                rmSelectedBtn.Disabled = count == 0;
            }
            extraUpdate?.Invoke();
        };
    }

    private Control BuildDeckSubTab()
    {
        var root = new VBoxContainer { Name = "Deck", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 8);

        var titleBox = new HBoxContainer();
        _deckTitleLabel = new Label { Text = "Current Deck:", Modulate = new Color(0.4f, 1f, 0.4f), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        titleBox.AddChild(_deckTitleLabel);

        var upgradeAllBtn = new Button
        {
            Text = "Upgrade All",
            Icon = ModIcons.Get("upgrade", new Color(0.45f, 0.95f, 0.55f)),
            TooltipText = "Upgrade selected cards (+1), or all deck cards if none are selected"
        };
        var downgradeAllBtn = new Button
        {
            Text = "Downgrade All",
            Icon = ModIcons.Get("discard", new Color(1f, 0.72f, 0.35f)),
            TooltipText = "Downgrade selected cards (-1), or all upgraded deck cards if none are selected"
        };

        AddPileSelectionToolbarButtons(titleBox, "deck", "Remove Selected Cards", () =>
        {
            var selected = GetOrCreatePileSelection("deck");
            _currentPileCards.TryGetValue("deck", out var deckList);
            int selCount = selected.Count;

            if (GodotObject.IsInstanceValid(upgradeAllBtn))
            {
                upgradeAllBtn.Text = selCount > 0 ? $"Upgrade ({selCount})" : "Upgrade All";
                upgradeAllBtn.Disabled = selCount == 0 && (deckList == null || deckList.Count == 0);
            }
            if (GodotObject.IsInstanceValid(downgradeAllBtn))
            {
                downgradeAllBtn.Text = selCount > 0 ? $"Downgrade ({selCount})" : "Downgrade All";
                bool anyCanDowngrade = selCount > 0
                    ? selected.Any(c => c != null && c.CurrentUpgradeLevel > 0)
                    : (deckList != null && deckList.Any(c => c != null && c.CurrentUpgradeLevel > 0));
                downgradeAllBtn.Disabled = !anyCanDowngrade;
            }
        });

        upgradeAllBtn.Pressed += () =>
        {
            var selected = GetOrCreatePileSelection("deck").ToList();
            if (selected.Count > 0)
            {
                CardDirector.UpgradeCards(selected, 1);
            }
            else
            {
                ShowDeckConfirmation(
                    "Upgrade All",
                    "Upgrade all cards in your deck by +1 level?",
                    () => CardDirector.UpgradeAllCardsInDeck(1),
                    confirmText: "Upgrade All",
                    isDestructive: false);
            }
        };
        titleBox.AddChild(upgradeAllBtn);

        downgradeAllBtn.Pressed += () =>
        {
            var selected = GetOrCreatePileSelection("deck").ToList();
            if (selected.Count > 0)
            {
                CardDirector.DowngradeCards(selected, 1);
            }
            else
            {
                ShowDeckConfirmation(
                    "Downgrade All",
                    "Downgrade all upgraded cards in your deck by -1 level?",
                    () => CardDirector.DowngradeAllCardsInDeck(1),
                    confirmText: "Downgrade All",
                    isDestructive: false);
            }
        };
        titleBox.AddChild(downgradeAllBtn);

        var removeCursesBtn = new Button
        {
            Text = "Purge Curses",
            Icon = ModIcons.Get("delete", new Color(1f, 0.65f, 0.35f))
        };
        removeCursesBtn.Pressed += () => ShowDeckConfirmation(
            "Purge Curses & Statuses",
            "Remove all Curses and Statuses?",
            () => CardDirector.RemoveAllCursesAndStatuses(),
            confirmText: "Purge Curses",
            isDestructive: true);
        titleBox.AddChild(removeCursesBtn);

        var refreshBtn = new Button
        {
            Text = "Refresh",
            Icon = ModIcons.Get("refresh", new Color(0.55f, 0.85f, 1f))
        };
        refreshBtn.Pressed += () => RefreshRealTimeCardTabs();
        titleBox.AddChild(refreshBtn);
        root.AddChild(titleBox);
        root.AddChild(new HSeparator());

        var scroll = new ScrollContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        root.AddChild(scroll);

        _deckGrid = new GridContainer { Columns = 4, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        scroll.AddChild(_deckGrid);
        return root;
    }

    private Control BuildCombatPileSubTab(string pileKey, string tabName, string headerText, Color headerColor, out Label titleLabel, out GridContainer grid)
    {
        var root = new VBoxContainer { Name = tabName, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 8);

        var titleBox = new HBoxContainer();
        titleLabel = new Label { Text = headerText, Modulate = headerColor, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        titleBox.AddChild(titleLabel);

        AddPileSelectionToolbarButtons(titleBox, pileKey, $"Remove Selected from {tabName}");

        var refreshBtn = new Button
        {
            Text = "Refresh",
            Icon = ModIcons.Get("refresh", new Color(0.55f, 0.85f, 1f))
        };
        refreshBtn.Pressed += () => RefreshRealTimeCardTabs();
        titleBox.AddChild(refreshBtn);
        root.AddChild(titleBox);
        root.AddChild(new HSeparator());

        var scroll = new ScrollContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        root.AddChild(scroll);

        grid = new GridContainer { Columns = 4, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        scroll.AddChild(grid);
        return root;
    }

    private void RefreshRealTimeCardTabs()
    {
        _deckRefreshPending = false;
        if (_dialogPanel == null || !_dialogPanel.Visible) return;
        
        var deckCards = GameHelper.GetPlayerDeckCards();
        var handCards = GameHelper.GetPlayerHandCards();
        var drawCards = GameHelper.GetPlayerDrawPileCards();
        var discardCards = GameHelper.GetPlayerDiscardPileCards();
        var exhaustCards = GameHelper.GetPlayerExhaustPileCards();
        bool inCombat = GameHelper.IsInCombat();

        if (_deckTitleLabel != null) _deckTitleLabel.Text = $"Deck ({deckCards?.Count ?? 0})";
        if (_handTitleLabel != null) _handTitleLabel.Text = inCombat ? $"Hand ({handCards?.Count ?? 0})" : "Hand (Not in combat)";
        if (_drawTitleLabel != null) _drawTitleLabel.Text = inCombat ? $"Draw ({drawCards?.Count ?? 0})" : "Draw (Not in combat)";
        if (_discardTitleLabel != null) _discardTitleLabel.Text = inCombat ? $"Discard ({discardCards?.Count ?? 0})" : "Discard (Not in combat)";
        if (_exhaustTitleLabel != null) _exhaustTitleLabel.Text = inCombat ? $"Exhaust ({exhaustCards?.Count ?? 0})" : "Exhaust (Not in combat)";

        if (_addSelectedToHandBtn != null && GodotObject.IsInstanceValid(_addSelectedToHandBtn))
        {
            int selCount = _availableCardEntries.Count(e => e.SelectCheckBox?.ButtonPressed == true);
            _addSelectedToHandBtn.Disabled = selCount == 0 || !inCombat;
        }

        switch (_cardsSubTabs?.CurrentTab ?? 0)
        {
            case 0:
                var deckCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                if (deckCards != null)
                {
                    foreach (var card in deckCards)
                    {
                        if (card != null)
                        {
                            string name = card.GetType().Name;
                            deckCounts[name] = deckCounts.TryGetValue(name, out int c) ? c + 1 : 1;
                        }
                    }
                }

                var handCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                if (inCombat && handCards != null)
                {
                    foreach (var card in handCards)
                    {
                        if (card != null)
                        {
                            string name = card.GetType().Name;
                            handCounts[name] = handCounts.TryGetValue(name, out int c) ? c + 1 : 1;
                        }
                    }
                }

                foreach (var entry in _availableCardEntries)
                {
                    if (entry.Label != null)
                    {
                        deckCounts.TryGetValue(entry.Id, out int deckCount);
                        handCounts.TryGetValue(entry.Id, out int handCount);

                        string baseTitle = !string.IsNullOrWhiteSpace(entry.DisplayName) ? entry.DisplayName : entry.Id;
                        string displayText = baseTitle;

                        if (deckCount > 0)
                        {
                            displayText += $" (x{deckCount})";
                        }
                        if (handCount > 0)
                        {
                            displayText += handCount > 1 ? $" (H x{handCount})" : " (H)";
                        }

                        if (entry.Label.Text != displayText) entry.Label.Text = displayText;
                        Color targetModulate = handCount > 0
                            ? new Color(0.4f, 1f, 0.9f)
                            : (deckCount > 0 ? new Color(0.8f, 1f, 0.6f) : entry.DefaultColor);
                        if (entry.Label.Modulate != targetModulate) entry.Label.Modulate = targetModulate;
                    }
                }
                break;
            case 1:
                RefreshGrid(_deckGrid, deckCards, true, "deck");
                break;
            case 2:
                RefreshGrid(_handGrid, handCards, false, "hand");
                break;
            case 3:
                RefreshGrid(_drawGrid, drawCards, false, "draw");
                break;
            case 4:
                RefreshGrid(_discardGrid, discardCards, false, "discard");
                break;
            case 5:
                RefreshGrid(_exhaustGrid, exhaustCards, false, "exhaust");
                break;
        }
    }

    private void RefreshGrid(GridContainer? grid, System.Collections.Generic.IReadOnlyList<MegaCrit.Sts2.Core.Models.CardModel>? cards, bool isDeck, string pileType)
    {
        if (grid == null) return;
        
        grid.AddThemeConstantOverride("h_separation", 15);
        grid.AddThemeConstantOverride("v_separation", 15);
        
        foreach (Node child in grid.GetChildren())
        {
            grid.RemoveChild(child);
            child.QueueFree();
        }

        var player = GameHelper.GetActivePlayer();
        ModLogger.Verbose("ModSettingsDialog", $"RefreshGrid for {pileType}: cardsCount={cards?.Count ?? 0}, playerFound={player != null}, inCombat={GameHelper.IsInCombat()}");

        var currentList = cards?.Where(c => c != null).ToList() ?? new List<MegaCrit.Sts2.Core.Models.CardModel>();
        _currentPileCards[pileType] = currentList;
        var selectedSet = GetOrCreatePileSelection(pileType);
        selectedSet.IntersectWith(currentList);
        var tileWidgets = new Dictionary<MegaCrit.Sts2.Core.Models.CardModel, (CheckBox Check, StyleBoxFlat Style, Color DefaultBorder)>();
        _pileTileWidgets[pileType] = tileWidgets;

        if (player == null)
        {
            _updatePileSelectionButtons.GetValueOrDefault(pileType)?.Invoke();
            var noticeLabel = new Label
            {
                Text = "Start a run to view cards.",
                Modulate = new Color(0.8f, 0.8f, 0.8f, 0.7f),
                HorizontalAlignment = HorizontalAlignment.Center,
                CustomMinimumSize = new Vector2(400, 80),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            };
            grid.AddChild(noticeLabel);
            return;
        }

        if (!isDeck && !GameHelper.IsInCombat())
        {
            _updatePileSelectionButtons.GetValueOrDefault(pileType)?.Invoke();
            var combatNotice = new Label
            {
                Text = "Enter combat to view this pile.",
                Modulate = new Color(1f, 0.8f, 0.4f, 0.8f),
                HorizontalAlignment = HorizontalAlignment.Center,
                CustomMinimumSize = new Vector2(450, 80),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            };
            grid.AddChild(combatNotice);
            return;
        }

        if (currentList.Count == 0)
        {
            _updatePileSelectionButtons.GetValueOrDefault(pileType)?.Invoke();
            string emptyMsg = isDeck ? "Deck is empty." : $"{pileType} pile is empty.";
            var emptyLabel = new Label
            {
                Text = emptyMsg,
                Modulate = new Color(0.7f, 0.7f, 0.7f, 0.7f),
                HorizontalAlignment = HorizontalAlignment.Center,
                CustomMinimumSize = new Vector2(400, 60),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            };
            grid.AddChild(emptyLabel);
            return;
        }

        var handCards = GameHelper.GetPlayerHandCards();
        bool inCombat = GameHelper.IsInCombat();

        foreach (var c in currentList)
        {
            string fullTooltip = GameHelper.GetCardFullTooltip(c);

            var panel = new FormattedTooltipPanel 
            { 
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                TooltipText = fullTooltip
            };
            bool isInitiallyChecked = selectedSet.Contains(c);
            var style = new StyleBoxFlat
            {
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 8,
                CornerRadiusTopRight = 8,
                CornerRadiusBottomLeft = 8,
                CornerRadiusBottomRight = 8
            };
            ApplyPileCardBorder(style, isInitiallyChecked);
            panel.AddThemeStyleboxOverride("panel", style);
            
            var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Pass };
            margin.AddThemeConstantOverride("margin_top", 8);
            margin.AddThemeConstantOverride("margin_bottom", 8);
            margin.AddThemeConstantOverride("margin_left", 8);
            margin.AddThemeConstantOverride("margin_right", 8);
            panel.AddChild(margin);

            var vbox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Pass };
            margin.AddChild(vbox);

            var selectRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Pass };
            var selectCb = new CheckBox
            {
                Text = "",
                ButtonPressed = isInitiallyChecked,
                TooltipText = "Select card for batch actions"
            };
            var capturedCard = c;
            selectCb.Toggled += active =>
            {
                if (active) selectedSet.Add(capturedCard);
                else selectedSet.Remove(capturedCard);
                ApplyPileCardBorder(style, active);
                _updatePileSelectionButtons.GetValueOrDefault(pileType)?.Invoke();
            };
            selectRow.AddChild(selectCb);
            vbox.AddChild(selectRow);
            tileWidgets[c] = (selectCb, style, style.BorderColor);
            
            Texture2D? tex = c.Portrait;
            if (tex == null && !string.IsNullOrEmpty(c.PortraitPath))
            {
                try { tex = GD.Load<Texture2D>(c.PortraitPath); } catch {}
            }
            if (tex == null)
            {
                var texPath = GameHelper.GetCardPortraitPath(c.GetType().Name);
                if (!string.IsNullOrEmpty(texPath))
                {
                    try { tex = GD.Load<Texture2D>(texPath); } catch {}
                }
            }
            
            if (tex != null)
            {
                var texRect = new TextureRect { 
                    Texture = tex, 
                    ExpandMode = TextureRect.ExpandModeEnum.FitWidth, 
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    CustomMinimumSize = new Vector2(100, 110),
                    SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
                    MouseFilter = Control.MouseFilterEnum.Pass
                };
                vbox.AddChild(texRect);
            }

            bool isInHand = false;
            if (inCombat && handCards != null)
            {
                if (pileType == "hand" || c.Pile == player.PlayerCombatState?.Hand)
                {
                    isInHand = true;
                }
                else if (isDeck)
                {
                    isInHand = handCards.Any(h => h != null && (
                        h == c || 
                        h.DeckVersion == c || 
                        h.CloneOf == c || 
                        (h.GetType() == c.GetType() && h.CurrentUpgradeLevel == c.CurrentUpgradeLevel)
                    ));
                }
            }

            string cardTitle = !string.IsNullOrWhiteSpace(c.Title) ? c.Title : c.GetType().Name;
            if (c.IsUpgraded && !cardTitle.Contains('+'))
            {
                cardTitle += " (+)";
            }
            if (isInHand)
            {
                cardTitle += " (H)";
            }

            Color titleColor;
            if (isInHand)
            {
                titleColor = new Color(0.4f, 1f, 0.9f);
            }
            else if (c.IsUpgraded)
            {
                titleColor = new Color(0.4f, 1f, 0.5f);
            }
            else
            {
                titleColor = new Color(1f, 1f, 1f);
            }

            var lbl = new FormattedTooltipLabel { 
                Text = cardTitle, 
                CustomMinimumSize = new Vector2(110, 24), 
                ClipText = true, 
                HorizontalAlignment = HorizontalAlignment.Center,
                Modulate = titleColor,
                TooltipText = fullTooltip
            };
            vbox.AddChild(lbl);

            if (c.Enchantment != null)
            {
                string enchName = !string.IsNullOrWhiteSpace(c.Enchantment.Title?.GetFormattedText()) 
                    ? c.Enchantment.Title.GetFormattedText() 
                    : c.Enchantment.GetType().Name;
                string enchText = c.Enchantment.Amount > 1 
                    ? $"{enchName} (x{c.Enchantment.Amount})" 
                    : $"{enchName}";

                var enchBadge = new FormattedTooltipLabel
                {
                    Text = enchText,
                    CustomMinimumSize = new Vector2(110, 20),
                    ClipText = true,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Modulate = new Color(0.9f, 0.65f, 1f),
                    TooltipText = fullTooltip
                };
                vbox.AddChild(enchBadge);
            }

            var cardKeywords = GameHelper.GetCardKeywords(c);
            if (cardKeywords != null && cardKeywords.Count > 0)
            {
                var kwHBox = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Pass };
                kwHBox.AddThemeConstantOverride("separation", 2);
                foreach (var kw in cardKeywords)
                {
                    if (kw == MegaCrit.Sts2.Core.Entities.Cards.CardKeyword.None) continue;
                    var kwBadge = new FormattedTooltipLabel
                    {
                        Text = $"[{kw}]",
                        Modulate = GameHelper.GetKeywordBadgeColor(kw),
                        TooltipText = fullTooltip
                    };
                    kwHBox.AddChild(kwBadge);
                }
                vbox.AddChild(kwHBox);
            }

            var actionGrid = new GridContainer 
            { 
                Columns = 2, 
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter 
            };
            actionGrid.AddThemeConstantOverride("h_separation", 6);
            actionGrid.AddThemeConstantOverride("v_separation", 4);

            var targetCard = c;

            if (isDeck)
            {
                if (inCombat)
                {
                    var handBtn = new Button { Text = "+Hand", TooltipText = "Add copy to hand" };
                    handBtn.Pressed += () => CardDirector.SpawnCardInHand(targetCard.GetType().Name);
                    var exhaustBtn = new Button { Text = "Exhaust", TooltipText = "Exhaust card" };
                    exhaustBtn.Pressed += () => CardDirector.ExhaustCard(targetCard);
                    actionGrid.AddChild(handBtn);
                    actionGrid.AddChild(exhaustBtn);
                }
            }
            else if (pileType == "hand")
            {
                var exhaustBtn = new Button { Text = "Exhaust", TooltipText = "Exhaust card" };
                exhaustBtn.Pressed += () => CardDirector.ExhaustCard(targetCard);
                actionGrid.AddChild(exhaustBtn);
            }
            else if (pileType == "draw" || pileType == "discard")
            {
                var handBtn = new Button { Text = "Draw", TooltipText = "Draw to hand" };
                handBtn.Pressed += () => CardDirector.DrawCardToHand(targetCard);
                var exhaustBtn = new Button { Text = "Exhaust", TooltipText = "Exhaust card" };
                exhaustBtn.Pressed += () => CardDirector.ExhaustCard(targetCard);
                actionGrid.AddChild(handBtn);
                actionGrid.AddChild(exhaustBtn);
            }
            else if (pileType == "exhaust")
            {
                var handBtn = new Button { Text = "Draw to Hand", TooltipText = "Recover to hand" };
                handBtn.Pressed += () => CardDirector.DrawCardToHand(targetCard);
                actionGrid.AddChild(handBtn);
            }

            var downBtn = new Button
            {
                Text = "Upg -",
                Disabled = targetCard.CurrentUpgradeLevel <= 0,
                TooltipText = $"Downgrade -1 level (currently +{targetCard.CurrentUpgradeLevel})"
            };
            downBtn.Pressed += () => CardDirector.DowngradeCard(targetCard, 1);
            var upBtn = new Button
            {
                Text = "Upg +",
                TooltipText = $"Upgrade +1 level (currently +{targetCard.CurrentUpgradeLevel}, uncapped)"
            };
            upBtn.Pressed += () => CardDirector.UpgradeCard(targetCard, 1);
            var rmBtn = new Button { Text = "Remove", TooltipText = "Remove card" };
            rmBtn.Pressed += () => CardDirector.RemoveCard(targetCard);
            var attrBtn = new Button { Text = "Attrs", TooltipText = "Edit keywords & energy cost" };
            attrBtn.Pressed += () => ShowAttributePicker(targetCard);
            var enchBtn = new Button { Text = "Enchant", TooltipText = "Enchant card" };
            enchBtn.Pressed += () => ShowEnchantmentPicker(targetCard);
            actionGrid.AddChild(downBtn);
            actionGrid.AddChild(upBtn);
            actionGrid.AddChild(rmBtn);
            actionGrid.AddChild(attrBtn);
            actionGrid.AddChild(enchBtn);

            AddExtraCardRowActions(actionGrid, targetCard, duplicateToHand: pileType is "hand" or "exhaust");

            if (targetCard.Enchantment != null)
            {
                var disBtn = new Button { Text = "Disenchant", TooltipText = "Remove enchantment" };
                disBtn.Pressed += () => CardDirector.ClearEnchantment(targetCard);
                actionGrid.AddChild(disBtn);
            }

            vbox.AddChild(actionGrid);
            grid.AddChild(panel);
        }

        _updatePileSelectionButtons.GetValueOrDefault(pileType)?.Invoke();
    }

    private void ShowEnchantmentPicker(MegaCrit.Sts2.Core.Models.CardModel card)
    {
        string cardTitle = !string.IsNullOrWhiteSpace(card.Title) ? card.Title : card.GetType().Name;
        var allEnchantments = GameHelper.GetAllEnchantmentIds();

        var body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 8);

        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 8);
        var searchInput = new LineEdit
        {
            PlaceholderText = "Search enchantments...",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClearButtonEnabled = true
        };
        topRow.AddChild(searchInput);
        topRow.AddChild(new Label { Text = "Amount:", Modulate = new Color(0.78f, 0.84f, 0.94f) });
        var amountSpin = new SpinBox
        {
            MinValue = 1,
            MaxValue = 999,
            Step = 1,
            Value = card.Enchantment?.Amount > 0 ? card.Enchantment.Amount : 1,
            CustomMinimumSize = new Vector2(88, 0),
            TooltipText = "Enchantment stack/value amount"
        }.MakeNumericOnly();
        topRow.AddChild(amountSpin);
        body.AddChild(topRow);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        var grid = new GridContainer
        {
            Columns = 2,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 8);
        scroll.AddChild(grid);
        body.AddChild(scroll);

        var previewPanel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        previewPanel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.08f, 0.09f, 0.14f, 0.96f),
            BorderColor = new Color(0.45f, 0.34f, 0.62f, 0.8f),
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            BorderWidthTop = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5,
            CornerRadiusBottomLeft = 5,
            CornerRadiusBottomRight = 5,
            ContentMarginLeft = 10,
            ContentMarginRight = 10,
            ContentMarginTop = 8,
            ContentMarginBottom = 8
        });
        var previewHBox = new HBoxContainer();
        previewHBox.AddThemeConstantOverride("separation", 10);
        var previewIcon = new TextureRect
        {
            CustomMinimumSize = new Vector2(28, 28),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        previewHBox.AddChild(previewIcon);
        var previewTextBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        previewTextBox.AddThemeConstantOverride("separation", 2);
        var previewTitle = new Label { Modulate = new Color(0.90f, 0.68f, 1f) };
        var previewDesc = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(0, 38)
        };
        previewTextBox.AddChild(previewTitle);
        previewTextBox.AddChild(previewDesc);
        previewHBox.AddChild(previewTextBox);
        previewPanel.AddChild(previewHBox);
        body.AddChild(previewPanel);

        string selectedId = "";
        var cards = new List<(string Id, string SearchText, string Title, string FormattedDesc, Texture2D? Icon, FormattedTooltipPanel Panel, StyleBoxFlat Style)>();

        static void ApplySelectionStyle(StyleBoxFlat style, bool selected)
        {
            style.BgColor = selected ? new Color(0.17f, 0.13f, 0.25f, 0.98f) : new Color(0.10f, 0.11f, 0.16f, 0.92f);
            style.BorderColor = selected ? new Color(0.85f, 0.55f, 1f, 1f) : new Color(0.24f, 0.28f, 0.38f, 0.85f);
        }

        void SelectEnchantment(string targetId)
        {
            selectedId = targetId;
            foreach (var item in cards)
            {
                bool isSelected = item.Id.Equals(selectedId, StringComparison.OrdinalIgnoreCase);
                ApplySelectionStyle(item.Style, isSelected);
                if (isSelected)
                {
                    previewIcon.Texture = item.Icon;
                    previewIcon.Visible = item.Icon != null;
                    previewTitle.Text = item.Title;
                    previewDesc.Text = !string.IsNullOrWhiteSpace(item.FormattedDesc)
                        ? item.FormattedDesc
                        : "[color=#99AAB5]No description.[/color]";
                }
            }
        }

        void ApplySelectedEnchantment()
        {
            if (string.IsNullOrWhiteSpace(selectedId)) return;
            CardDirector.EnchantCard(card, selectedId, (decimal)amountSpin.Value);
            CloseActiveModal();
        }

        string initialId = allEnchantments.FirstOrDefault() ?? "";
        foreach (string eId in allEnchantments)
        {
            var model = GameHelper.FindCanonicalEnchantmentModel(eId);
            string title = GameHelper.GetEnchantmentTitle(model, eId);
            string rawDesc = GameHelper.GetEnchantmentDescription(model);
            string cleanDesc = GameHelper.CleanBbCode(rawDesc).Replace("\n", " ").Replace("\r", " ").Trim();
            string formattedDesc = GameHelper.FormatBbCodeForGodot(rawDesc);
            string fullTooltip = GameHelper.GetEnchantmentFullTooltip(model, card);
            if (string.IsNullOrWhiteSpace(fullTooltip)) fullTooltip = $"[b]{title}[/b]\n{eId}";
            var iconTex = GameHelper.GetEnchantmentIcon(model);

            if (card.Enchantment != null && card.Enchantment.GetType().Name.Equals(eId, StringComparison.OrdinalIgnoreCase))
            {
                initialId = eId;
            }

            var itemStyle = new StyleBoxFlat
            {
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 4,
                CornerRadiusTopRight = 4,
                CornerRadiusBottomLeft = 4,
                CornerRadiusBottomRight = 4,
                ContentMarginLeft = 8,
                ContentMarginRight = 8,
                ContentMarginTop = 6,
                ContentMarginBottom = 6
            };
            ApplySelectionStyle(itemStyle, false);

            var cardPanel = new FormattedTooltipPanel
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                TooltipText = fullTooltip,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            cardPanel.AddThemeStyleboxOverride("panel", itemStyle);

            var hbox = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            hbox.AddThemeConstantOverride("separation", 8);

            if (iconTex != null)
            {
                hbox.AddChild(new TextureRect
                {
                    Texture = iconTex,
                    CustomMinimumSize = new Vector2(28, 28),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                });
            }
            else
            {
                hbox.AddChild(new Label
                {
                    Text = "✦",
                    Modulate = new Color(0.85f, 0.55f, 1f),
                    CustomMinimumSize = new Vector2(28, 28),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                });
            }

            var textVBox = new VBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            textVBox.AddThemeConstantOverride("separation", 1);
            textVBox.AddChild(new Label
            {
                Text = title,
                Modulate = new Color(0.92f, 0.86f, 1f),
                ClipText = true,
                MouseFilter = Control.MouseFilterEnum.Ignore
            });
            textVBox.AddChild(new Label
            {
                Text = !string.IsNullOrWhiteSpace(cleanDesc) ? cleanDesc : eId,
                Modulate = new Color(0.62f, 0.68f, 0.78f, 0.88f),
                ClipText = true,
                MouseFilter = Control.MouseFilterEnum.Ignore
            });
            hbox.AddChild(textVBox);
            cardPanel.AddChild(hbox);

            string capturedId = eId;
            cardPanel.GuiInput += @event =>
            {
                if (@event is InputEventMouseButton mouse && mouse.Pressed && mouse.ButtonIndex == MouseButton.Left)
                {
                    SelectEnchantment(capturedId);
                    if (mouse.DoubleClick)
                    {
                        ApplySelectedEnchantment();
                    }
                }
            };

            grid.AddChild(cardPanel);
            cards.Add((eId, $"{title} {eId} {cleanDesc}".ToLowerInvariant(), title, formattedDesc, iconTex, cardPanel, itemStyle));
        }

        if (!string.IsNullOrEmpty(initialId))
        {
            SelectEnchantment(initialId);
        }
        else
        {
            previewTitle.Text = "No enchantments";
            previewDesc.Text = "[color=#99AAB5]No enchantments found.[/color]";
            previewIcon.Visible = false;
        }

        searchInput.TextChanged += query =>
        {
            string q = query.Trim().ToLowerInvariant();
            foreach (var item in cards)
            {
                item.Panel.Visible = string.IsNullOrEmpty(q) || item.SearchText.Contains(q);
            }
        };

        Button? clearBtn = null;
        if (card.Enchantment != null)
        {
            clearBtn = new Button
            {
                Text = " Remove ",
                CustomMinimumSize = new Vector2(145, 30),
                TooltipText = "Remove enchantment"
            };
            clearBtn.Pressed += () =>
            {
                CardDirector.ClearEnchantment(card);
                CloseActiveModal();
            };
        }

        OpenThemedModal(
            $"Enchant: {cardTitle}",
            new Color(0.85f, 0.55f, 1f),
            new Vector2(680, 560),
            body,
            "Apply",
            ApplySelectedEnchantment,
            confirmIsDestructive: false,
            footerLeftExtra: clearBtn,
            headerIcon: GameHelper.GetEnchantmentIcon(card.Enchantment));
    }

    private void ShowAttributePicker(MegaCrit.Sts2.Core.Models.CardModel card)
    {
        string cardTitle = !string.IsNullOrWhiteSpace(card.Title) ? card.Title : card.GetType().Name;

        var body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 10);

        var costRow = new HBoxContainer();
        costRow.AddThemeConstantOverride("separation", 8);
        costRow.AddChild(new Label { Text = "Energy Cost:", CustomMinimumSize = new Vector2(100, 0) });

        SpinBox? costSpin = null;
        bool costEdited = false;
        bool resetCost = false;
        bool isXCost = card.EnergyCost?.CostsX == true;

        if (isXCost || card.EnergyCost == null)
        {
            costRow.AddChild(new Label
            {
                Text = isXCost ? "X-Cost (cannot set fixed cost)" : "No energy cost",
                Modulate = new Color(0.85f, 0.78f, 0.55f),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            });
        }
        else
        {
            int canonicalCost = Math.Max(0, card.EnergyCost.Canonical);
            int currentCost = Math.Max(0, card.EnergyCost.GetWithModifiers(MegaCrit.Sts2.Core.Entities.Cards.CostModifiers.None));
            costSpin = new SpinBox
            {
                MinValue = 0,
                MaxValue = 99,
                Step = 1,
                Value = currentCost,
                CustomMinimumSize = new Vector2(88, 0),
                TooltipText = $"Base energy cost (canonical: {canonicalCost}). Persists across combats and Save & Quit for this run."
            }.MakeNumericOnly();
            costSpin.ValueChanged += _ =>
            {
                costEdited = true;
                resetCost = false;
            };
            costRow.AddChild(costSpin);

            var resetCostBtn = new Button
            {
                Text = "Reset",
                Icon = ModIcons.Get("reset", new Color(0.95f, 0.72f, 0.38f)),
                TooltipText = $"Restore canonical energy cost ({canonicalCost}) and clear saved override"
            };
            resetCostBtn.Pressed += () =>
            {
                resetCost = true;
                costEdited = false;
                costSpin.SetValueNoSignal(canonicalCost);
            };
            costRow.AddChild(resetCostBtn);

            costRow.AddChild(new Label
            {
                Text = $"(Canonical: {(card.EnergyCost.Canonical >= 0 ? canonicalCost.ToString() : "Unplayable")})",
                Modulate = new Color(0.65f, 0.72f, 0.82f, 0.85f)
            });
        }

        body.AddChild(costRow);
        body.AddChild(new HSeparator());

        body.AddChild(new Label
        {
            Text = "Card Keywords:",
            Modulate = new Color(0.75f, 0.85f, 0.95f, 0.9f)
        });

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        var grid = new GridContainer
        {
            Columns = 2,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 8);
        scroll.AddChild(grid);
        body.AddChild(scroll);

        var allKeywords = GameHelper.GetAllCardKeywords();
        var activeKeywords = GameHelper.GetCardKeywords(card);
        var checkBoxes = new System.Collections.Generic.Dictionary<MegaCrit.Sts2.Core.Entities.Cards.CardKeyword, CheckBox>();

        foreach (var kw in allKeywords)
        {
            bool isActive = activeKeywords.Contains(kw);
            Color kwColor = GameHelper.GetKeywordBadgeColor(kw);
            string fullTooltip = GameHelper.GetKeywordFullTooltip(kw);
            string kwTitle = GameHelper.GetKeywordTitle(kw);
            string kwDesc = GameHelper.CleanBbCode(GameHelper.GetKeywordDescription(kw)).Replace("\n", " ").Replace("\r", " ").Trim();

            var cardStyle = new StyleBoxFlat
            {
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 4,
                CornerRadiusTopRight = 4,
                CornerRadiusBottomLeft = 4,
                CornerRadiusBottomRight = 4,
                ContentMarginLeft = 8,
                ContentMarginRight = 8,
                ContentMarginTop = 7,
                ContentMarginBottom = 7
            };

            void UpdateCardStyle(bool active)
            {
                cardStyle.BgColor = active
                    ? new Color(kwColor.R * 0.16f, kwColor.G * 0.16f, kwColor.B * 0.16f, 0.95f)
                    : new Color(0.10f, 0.11f, 0.16f, 0.92f);
                cardStyle.BorderColor = active
                    ? new Color(kwColor.R, kwColor.G, kwColor.B, 0.95f)
                    : new Color(0.24f, 0.28f, 0.38f, 0.85f);
            }
            UpdateCardStyle(isActive);

            var cardPanel = new FormattedTooltipPanel
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                TooltipText = fullTooltip,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            cardPanel.AddThemeStyleboxOverride("panel", cardStyle);

            var hbox = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            hbox.AddThemeConstantOverride("separation", 8);

            var cb = new FormattedTooltipCheckBox
            {
                Text = "",
                ButtonPressed = isActive,
                TooltipText = fullTooltip,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
            };
            cb.Toggled += active => UpdateCardStyle(active);
            hbox.AddChild(cb);

            hbox.AddChild(new TextureRect
            {
                Texture = GameHelper.GetKeywordIcon(kw),
                CustomMinimumSize = new Vector2(20, 20),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore
            });

            var textVBox = new VBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            textVBox.AddThemeConstantOverride("separation", 1);
            textVBox.AddChild(new Label
            {
                Text = kwTitle,
                Modulate = kwColor,
                ClipText = true,
                MouseFilter = Control.MouseFilterEnum.Ignore
            });
            textVBox.AddChild(new Label
            {
                Text = kwDesc,
                Modulate = new Color(0.65f, 0.70f, 0.80f, 0.85f),
                ClipText = true,
                MouseFilter = Control.MouseFilterEnum.Ignore
            });
            hbox.AddChild(textVBox);

            cardPanel.AddChild(hbox);
            cardPanel.GuiInput += @event =>
            {
                if (@event is InputEventMouseButton mouse && mouse.Pressed && mouse.ButtonIndex == MouseButton.Left)
                {
                    cb.ButtonPressed = !cb.ButtonPressed;
                }
            };

            checkBoxes[kw] = cb;
            grid.AddChild(cardPanel);
        }

        body.AddChild(new Label
        {
            Text = "Changes apply immediately across deck and combat piles.",
            Modulate = new Color(0.68f, 0.74f, 0.84f, 0.85f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });

        var clearAllBtn = new Button
        {
            Text = " Clear All ",
            CustomMinimumSize = new Vector2(92, 30),
            TooltipText = "Uncheck all keywords"
        };
        clearAllBtn.Pressed += () =>
        {
            foreach (var cb in checkBoxes.Values)
            {
                cb.ButtonPressed = false;
            }
        };

        OpenThemedModal(
            $"Attributes: {cardTitle}",
            new Color(0.4f, 0.9f, 1f),
            new Vector2(580, 495),
            body,
            "Apply",
            () =>
            {
                foreach (var kvp in checkBoxes)
                {
                    var kw = kvp.Key;
                    bool shouldBeActive = kvp.Value.ButtonPressed;
                    bool isCurrentlyActive = GameHelper.HasCardKeyword(card, kw);

                    if (shouldBeActive && !isCurrentlyActive)
                    {
                        CardDirector.AddKeyword(card, kw);
                    }
                    else if (!shouldBeActive && isCurrentlyActive)
                    {
                        CardDirector.RemoveKeyword(card, kw);
                    }
                }
                if (resetCost)
                {
                    CardDirector.ResetCardCost(card);
                }
                else if (costEdited && costSpin != null)
                {
                    CardDirector.SetCardBaseCost(card, (int)costSpin.Value);
                }
                CloseActiveModal();
            },
            confirmIsDestructive: false,
            footerLeftExtra: clearAllBtn);
    }

    private void ShowDeckConfirmation(string title, string dialogText, Action onConfirmed, string confirmText = "Confirm", bool isDestructive = false)
    {
        ShowConfirmModal(
            title,
            dialogText,
            () => onConfirmed(),
            confirmText: confirmText,
            isDestructive: isDestructive);
    }

    private void AddExtraCardRowActions(GridContainer actionGrid, MegaCrit.Sts2.Core.Models.CardModel targetCard, bool duplicateToHand)
    {
        var cost0Btn = new Button { Text = "Cost 0", TooltipText = "Set cost to 0 for this combat" };
        cost0Btn.Pressed += () => CardDirector.SetCardCombatCost(targetCard, 0);

        var dupBtn = new Button
        {
            Text = "Dup",
            TooltipText = duplicateToHand ? "Duplicate to hand" : "Duplicate to deck"
        };
        dupBtn.Pressed += () => CardDirector.DuplicateCard(targetCard, duplicateToHand);

        var transformBtn = new Button { Text = "Transform", TooltipText = "Transform randomly" };
        transformBtn.Pressed += () => CardDirector.TransformCardRandom(targetCard);

        actionGrid.AddChild(cost0Btn);
        actionGrid.AddChild(dupBtn);
        actionGrid.AddChild(transformBtn);
    }

}
