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
    private Control BuildCardsTab()
    {
        var cardsRoot = new VBoxContainer { Name = "Cards", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        
        var subTabs = new TabContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        cardsRoot.AddChild(subTabs);

        subTabs.AddChild(BuildAvailableCardsSubTab());
        subTabs.AddChild(BuildDeckSubTab());
        subTabs.AddChild(BuildHandSubTab());
        subTabs.AddChild(BuildDrawPileSubTab());
        subTabs.AddChild(BuildDiscardPileSubTab());
        subTabs.AddChild(BuildExhaustPileSubTab());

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
        titleBox.AddChild(new Label { Text = "Cards:", Modulate = new Color(0.4f, 0.8f, 1f), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        
        var addAllBtn = new Button { Text = " Add All " };
        addAllBtn.Pressed += () => ShowConfirmModal(
            "Add All Cards",
            "Add one of every card to your deck?",
            () => { CardDirector.AddCardToDeck("all"); RefreshRealTimeCardTabs(); },
            confirmText: "Add All",
            isDestructive: false);
        titleBox.AddChild(addAllBtn);
        root.AddChild(titleBox);

        var filterRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var searchInput = new LineEdit
        {
            PlaceholderText = "Search cards...",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClearButtonEnabled = true
        };
        filterRow.AddChild(searchInput);

        var poolFilterButton = new MenuButton 
        { 
            Text = "All Pools", 
            CustomMinimumSize = new Vector2(160, 0),
            Flat = false 
        };
        var poolPopup = poolFilterButton.GetPopup();
        poolPopup.HideOnCheckableItemSelection = false;

        var charPools = GameHelper.GetAvailableCharacterCardPools();
        var selectedPools = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);

        poolPopup.AddItem("Select All", 0);
        poolPopup.AddItem("Clear", 1);
        poolPopup.AddSeparator();

        int poolItemOffset = 3;
        int pIdx = 0;
        foreach (var (poolId, displayName) in charPools)
        {
            poolPopup.AddCheckItem(displayName, poolItemOffset + pIdx);
            poolPopup.SetItemMetadata(poolItemOffset + pIdx, poolId);
            pIdx++;
        }

        string? activePoolId = GameHelper.GetCurrentPlayerCharacterPoolId();
        if (!string.IsNullOrEmpty(activePoolId))
        {
            for (int i = poolItemOffset; i < poolPopup.ItemCount; i++)
            {
                if (poolPopup.GetItemMetadata(i).AsString() == activePoolId)
                {
                    poolPopup.SetItemChecked(i, true);
                    selectedPools.Add(activePoolId);
                    break;
                }
            }
        }

        void UpdatePoolButtonText()
        {
            if (selectedPools.Count == 0)
            {
                poolFilterButton.Text = "All Pools";
            }
            else if (selectedPools.Count == 1)
            {
                string cur = selectedPools.First();
                string name = cur;
                for (int i = poolItemOffset; i < poolPopup.ItemCount; i++)
                {
                    if (poolPopup.GetItemMetadata(i).AsString() == cur)
                    {
                        name = poolPopup.GetItemText(i);
                        break;
                    }
                }
                poolFilterButton.Text = name;
            }
            else
            {
                poolFilterButton.Text = $"{selectedPools.Count} Pools";
            }
        }

        var typeFilterButton = new MenuButton
        {
            Text = "All Types",
            CustomMinimumSize = new Vector2(140, 0),
            Flat = false
        };
        var typePopup = typeFilterButton.GetPopup();
        typePopup.HideOnCheckableItemSelection = false;

        var selectedTypes = new System.Collections.Generic.HashSet<MegaCrit.Sts2.Core.Entities.Cards.CardType>();
        typePopup.AddItem("Select All", 0);
        typePopup.AddItem("Clear", 1);
        typePopup.AddSeparator();

        var cardTypes = new[] 
        { 
            MegaCrit.Sts2.Core.Entities.Cards.CardType.Attack,
            MegaCrit.Sts2.Core.Entities.Cards.CardType.Skill,
            MegaCrit.Sts2.Core.Entities.Cards.CardType.Power,
            MegaCrit.Sts2.Core.Entities.Cards.CardType.Status,
            MegaCrit.Sts2.Core.Entities.Cards.CardType.Curse
        };

        int typeItemOffset = 3;
        for (int i = 0; i < cardTypes.Length; i++)
        {
            typePopup.AddCheckItem(cardTypes[i].ToString(), typeItemOffset + i);
            typePopup.SetItemMetadata(typeItemOffset + i, (int)cardTypes[i]);
        }

        void UpdateTypeButtonText()
        {
            if (selectedTypes.Count == 0)
            {
                typeFilterButton.Text = "All Types";
            }
            else if (selectedTypes.Count == 1)
            {
                typeFilterButton.Text = selectedTypes.First().ToString();
            }
            else
            {
                typeFilterButton.Text = $"{selectedTypes.Count} Types";
            }
        }

        var rarityFilterButton = new MenuButton
        {
            Text = "All Rarities",
            CustomMinimumSize = new Vector2(140, 0),
            Flat = false
        };
        var rarityPopup = rarityFilterButton.GetPopup();
        rarityPopup.HideOnCheckableItemSelection = false;

        var selectedRarities = new System.Collections.Generic.HashSet<MegaCrit.Sts2.Core.Entities.Cards.CardRarity>();
        rarityPopup.AddItem("Select All", 0);
        rarityPopup.AddItem("Clear", 1);
        rarityPopup.AddSeparator();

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

        int rarityItemOffset = 3;
        for (int i = 0; i < cardRarities.Length; i++)
        {
            rarityPopup.AddCheckItem(cardRarities[i].ToString(), rarityItemOffset + i);
            rarityPopup.SetItemMetadata(rarityItemOffset + i, (int)cardRarities[i]);
        }

        void UpdateRarityButtonText()
        {
            if (selectedRarities.Count == 0)
            {
                rarityFilterButton.Text = "All Rarities";
            }
            else if (selectedRarities.Count == 1)
            {
                rarityFilterButton.Text = selectedRarities.First().ToString();
            }
            else
            {
                rarityFilterButton.Text = $"{selectedRarities.Count} Rarities";
            }
        }

        UpdatePoolButtonText();
        UpdateTypeButtonText();
        UpdateRarityButtonText();

        filterRow.AddChild(poolFilterButton);
        filterRow.AddChild(typeFilterButton);
        filterRow.AddChild(rarityFilterButton);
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
            addBtn.Pressed += () => { CardDirector.AddCardToDeck(cardId); RefreshRealTimeCardTabs(); };
            var addUpBtn = new Button { Text = "+Deck(Up)", TooltipText = "Add upgraded to deck" };
            addUpBtn.Pressed += () => { CardDirector.AddCardToDeck(cardId, true); RefreshRealTimeCardTabs(); };
            var handBtn = new Button { Text = "+Hand", TooltipText = "Add to hand" };
            handBtn.Pressed += () => { CardDirector.SpawnCardInHand(cardId); RefreshRealTimeCardTabs(); };
            var enchBtn = new Button { Text = "Enchant", TooltipText = "Enchant card" };
            enchBtn.Pressed += () => 
            {
                var inst = canonical != null ? GameHelper.CreateCardForPlayer(canonical) : null;
                if (inst != null) ShowEnchantmentPicker(inst);
            };

            actionGrid.AddChild(addBtn);
            actionGrid.AddChild(addUpBtn);
            actionGrid.AddChild(handBtn);
            actionGrid.AddChild(enchBtn);
            cardVbox.AddChild(actionGrid);

            grid.AddChild(panel);
            string poolId = cardToPool.TryGetValue(c, out var pId) ? pId : "";
            var cardType = canonical?.Type ?? MegaCrit.Sts2.Core.Entities.Cards.CardType.Attack;
            var cardRarity = canonical?.Rarity ?? MegaCrit.Sts2.Core.Entities.Cards.CardRarity.Common;
            var entry = new ItemEntry(c, panel, lbl, poolId, cardType, cardRarity);
            _availableCardEntries.Add(entry);
        }

        Action applyFilter = () =>
        {
            string q = searchInput.Text.Trim();

            foreach (var entry in _availableCardEntries)
            {
                bool matchesSearch = string.IsNullOrEmpty(q) || 
                                     entry.Id.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                                     (entry.Label != null && entry.Label.TooltipText.Contains(q, StringComparison.OrdinalIgnoreCase));
                bool matchesPool = selectedPools.Count == 0 || (!string.IsNullOrEmpty(entry.PoolId) && selectedPools.Contains(entry.PoolId));
                bool matchesType = selectedTypes.Count == 0 || selectedTypes.Contains(entry.CardType);
                bool matchesRarity = selectedRarities.Count == 0 || selectedRarities.Contains(entry.CardRarity);

                entry.Container.Visible = matchesSearch && matchesPool && matchesType && matchesRarity;
            }
        };

        poolPopup.IndexPressed += (long index) =>
        {
            int idx = (int)index;
            if (idx == 0)
            {
                for (int i = poolItemOffset; i < poolPopup.ItemCount; i++)
                {
                    poolPopup.SetItemChecked(i, true);
                    selectedPools.Add(poolPopup.GetItemMetadata(i).AsString());
                }
            }
            else if (idx == 1)
            {
                for (int i = poolItemOffset; i < poolPopup.ItemCount; i++)
                {
                    poolPopup.SetItemChecked(i, false);
                }
                selectedPools.Clear();
            }
            else if (idx >= poolItemOffset)
            {
                bool isChecked = !poolPopup.IsItemChecked(idx);
                poolPopup.SetItemChecked(idx, isChecked);
                string poolId = poolPopup.GetItemMetadata(idx).AsString();
                if (isChecked) selectedPools.Add(poolId);
                else selectedPools.Remove(poolId);
            }
            UpdatePoolButtonText();
            applyFilter();
        };

        typePopup.IndexPressed += (long index) =>
        {
            int idx = (int)index;
            if (idx == 0)
            {
                for (int i = typeItemOffset; i < typePopup.ItemCount; i++)
                {
                    typePopup.SetItemChecked(i, true);
                    selectedTypes.Add((MegaCrit.Sts2.Core.Entities.Cards.CardType)typePopup.GetItemMetadata(i).AsInt32());
                }
            }
            else if (idx == 1)
            {
                for (int i = typeItemOffset; i < typePopup.ItemCount; i++)
                {
                    typePopup.SetItemChecked(i, false);
                }
                selectedTypes.Clear();
            }
            else if (idx >= typeItemOffset)
            {
                bool isChecked = !typePopup.IsItemChecked(idx);
                typePopup.SetItemChecked(idx, isChecked);
                var cType = (MegaCrit.Sts2.Core.Entities.Cards.CardType)typePopup.GetItemMetadata(idx).AsInt32();
                if (isChecked) selectedTypes.Add(cType);
                else selectedTypes.Remove(cType);
            }
            UpdateTypeButtonText();
            applyFilter();
        };

        rarityPopup.IndexPressed += (long index) =>
        {
            int idx = (int)index;
            if (idx == 0)
            {
                for (int i = rarityItemOffset; i < rarityPopup.ItemCount; i++)
                {
                    rarityPopup.SetItemChecked(i, true);
                    selectedRarities.Add((MegaCrit.Sts2.Core.Entities.Cards.CardRarity)rarityPopup.GetItemMetadata(i).AsInt32());
                }
            }
            else if (idx == 1)
            {
                for (int i = rarityItemOffset; i < rarityPopup.ItemCount; i++)
                {
                    rarityPopup.SetItemChecked(i, false);
                }
                selectedRarities.Clear();
            }
            else if (idx >= rarityItemOffset)
            {
                bool isChecked = !rarityPopup.IsItemChecked(idx);
                rarityPopup.SetItemChecked(idx, isChecked);
                var cRarity = (MegaCrit.Sts2.Core.Entities.Cards.CardRarity)rarityPopup.GetItemMetadata(idx).AsInt32();
                if (isChecked) selectedRarities.Add(cRarity);
                else selectedRarities.Remove(cRarity);
            }
            UpdateRarityButtonText();
            applyFilter();
        };

        searchInput.TextChanged += _ => applyFilter();
        applyFilter();

        return root;
    }

    private Control BuildDeckSubTab()
    {
        var root = new VBoxContainer { Name = "Deck", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 8);

        var titleBox = new HBoxContainer();
        _deckTitleLabel = new Label { Text = "Current Deck:", Modulate = new Color(0.4f, 1f, 0.4f), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        titleBox.AddChild(_deckTitleLabel);
        
        var rmAllBtn = new Button { Text = " Remove All " };
        rmAllBtn.Pressed += () => ShowDeckConfirmation(
            "Remove All Cards",
            "Remove all cards from your deck?",
            () => CardDirector.RemoveCardFromDeck("all"),
            confirmText: "Remove All",
            isDestructive: true);
        titleBox.AddChild(rmAllBtn);

        var upgradeAllBtn = new Button { Text = " Upgrade All " };
        upgradeAllBtn.Pressed += () => ShowDeckConfirmation(
            "Upgrade All",
            "Upgrade all upgradable cards in your deck?",
            () => CardDirector.UpgradeAllCardsInDeck(),
            confirmText: "Upgrade All",
            isDestructive: false);
        titleBox.AddChild(upgradeAllBtn);

        var removeCursesBtn = new Button { Text = " Purge Curses " };
        removeCursesBtn.Pressed += () => ShowDeckConfirmation(
            "Purge Curses & Statuses",
            "Remove all Curses and Statuses?",
            () => CardDirector.RemoveAllCursesAndStatuses(),
            confirmText: "Purge Curses",
            isDestructive: true);
        titleBox.AddChild(removeCursesBtn);

        var refreshBtn = new Button { Text = " Refresh " };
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

    private Control BuildHandSubTab()
    {
        var root = new VBoxContainer { Name = "Hand", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 8);

        var titleBox = new HBoxContainer();
        _handTitleLabel = new Label { Text = "Combat Hand:", Modulate = new Color(0.4f, 0.9f, 1f), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        titleBox.AddChild(_handTitleLabel);
        var refreshBtn = new Button { Text = " Refresh " };
        refreshBtn.Pressed += () => RefreshRealTimeCardTabs();
        titleBox.AddChild(refreshBtn);
        root.AddChild(titleBox);
        root.AddChild(new HSeparator());

        var scroll = new ScrollContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        root.AddChild(scroll);

        _handGrid = new GridContainer { Columns = 4, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        scroll.AddChild(_handGrid);
        return root;
    }

    private Control BuildDrawPileSubTab()
    {
        var root = new VBoxContainer { Name = "Draw", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 8);

        var titleBox = new HBoxContainer();
        _drawTitleLabel = new Label { Text = "Draw Pile:", Modulate = new Color(1f, 0.9f, 0.4f), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        titleBox.AddChild(_drawTitleLabel);
        var refreshBtn = new Button { Text = " Refresh " };
        refreshBtn.Pressed += () => RefreshRealTimeCardTabs();
        titleBox.AddChild(refreshBtn);
        root.AddChild(titleBox);
        root.AddChild(new HSeparator());

        var scroll = new ScrollContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        root.AddChild(scroll);

        _drawGrid = new GridContainer { Columns = 4, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        scroll.AddChild(_drawGrid);
        return root;
    }

    private Control BuildDiscardPileSubTab()
    {
        var root = new VBoxContainer { Name = "Discard", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 8);

        var titleBox = new HBoxContainer();
        _discardTitleLabel = new Label { Text = "Discard Pile:", Modulate = new Color(1f, 0.4f, 0.4f), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        titleBox.AddChild(_discardTitleLabel);
        var refreshBtn = new Button { Text = " Refresh " };
        refreshBtn.Pressed += () => RefreshRealTimeCardTabs();
        titleBox.AddChild(refreshBtn);
        root.AddChild(titleBox);
        root.AddChild(new HSeparator());

        var scroll = new ScrollContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        root.AddChild(scroll);

        _discardGrid = new GridContainer { Columns = 4, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        scroll.AddChild(_discardGrid);
        return root;
    }

    private Control BuildExhaustPileSubTab()
    {
        var root = new VBoxContainer { Name = "Exhaust", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 8);

        var titleBox = new HBoxContainer();
        _exhaustTitleLabel = new Label { Text = "Exhaust Pile:", Modulate = new Color(0.85f, 0.5f, 1f), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        titleBox.AddChild(_exhaustTitleLabel);
        var refreshBtn = new Button { Text = " Refresh " };
        refreshBtn.Pressed += () => RefreshRealTimeCardTabs();
        titleBox.AddChild(refreshBtn);
        root.AddChild(titleBox);
        root.AddChild(new HSeparator());

        var scroll = new ScrollContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        root.AddChild(scroll);

        _exhaustGrid = new GridContainer { Columns = 4, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        scroll.AddChild(_exhaustGrid);
        return root;
    }

    private void RefreshRealTimeCardTabs()
    {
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

        RefreshGrid(_deckGrid, deckCards, true, "deck");
        RefreshGrid(_handGrid, handCards, false, "hand");
        RefreshGrid(_drawGrid, drawCards, false, "draw");
        RefreshGrid(_discardGrid, discardCards, false, "discard");
        RefreshGrid(_exhaustGrid, exhaustCards, false, "exhaust");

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

                entry.Label.Text = displayText;
                if (handCount > 0)
                {
                    entry.Label.Modulate = new Color(0.4f, 1f, 0.9f);
                }
                else if (deckCount > 0)
                {
                    entry.Label.Modulate = new Color(0.8f, 1f, 0.6f);
                }
                else
                {
                    entry.Label.Modulate = entry.DefaultColor;
                }
            }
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

        if (player == null)
        {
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

        if (cards == null || cards.Count == 0)
        {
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

        foreach (var c in cards)
        {
            if (c == null) continue;

            string fullTooltip = GameHelper.GetCardFullTooltip(c);

            var panel = new FormattedTooltipPanel 
            { 
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                TooltipText = fullTooltip
            };
            var style = new StyleBoxFlat { BgColor = new Color(0.15f, 0.15f, 0.2f, 0.9f), CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8, CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8 };
            panel.AddThemeStyleboxOverride("panel", style);
            
            var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Pass };
            margin.AddThemeConstantOverride("margin_top", 8);
            margin.AddThemeConstantOverride("margin_bottom", 8);
            margin.AddThemeConstantOverride("margin_left", 8);
            margin.AddThemeConstantOverride("margin_right", 8);
            panel.AddChild(margin);

            var vbox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Pass };
            margin.AddChild(vbox);
            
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
                        (h.GetType() == c.GetType() && h.IsUpgraded == c.IsUpgraded)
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
                    handBtn.Pressed += () => { CardDirector.SpawnCardInHand(targetCard.GetType().Name); RefreshRealTimeCardTabs(); };
                    var exhaustBtn = new Button { Text = "Exhaust", TooltipText = "Exhaust card" };
                    exhaustBtn.Pressed += () => { CardDirector.ExhaustCard(targetCard); RefreshRealTimeCardTabs(); };
                    actionGrid.AddChild(handBtn);
                    actionGrid.AddChild(exhaustBtn);
                }

                var upBtn = new Button { Text = targetCard.IsUpgraded ? "Downgrade" : "Upgrade", TooltipText = "Toggle upgrade" };
                upBtn.Pressed += () => { CardDirector.ToggleUpgradeCard(targetCard); RefreshRealTimeCardTabs(); };
                var rmBtn = new Button { Text = "Remove", TooltipText = "Remove card" };
                rmBtn.Pressed += () => { CardDirector.RemoveCard(targetCard); RefreshRealTimeCardTabs(); };
                actionGrid.AddChild(upBtn);
                actionGrid.AddChild(rmBtn);

                var attrBtn = new Button { Text = "Attrs", TooltipText = "Toggle keywords" };
                attrBtn.Pressed += () => ShowAttributePicker(targetCard);
                var enchBtn = new Button { Text = "Enchant", TooltipText = "Enchant card" };
                enchBtn.Pressed += () => ShowEnchantmentPicker(targetCard);
                actionGrid.AddChild(attrBtn);
                actionGrid.AddChild(enchBtn);

                AddExtraCardRowActions(actionGrid, targetCard, duplicateToHand: false);

                if (targetCard.Enchantment != null)
                {
                    var disBtn = new Button { Text = "Disenchant", TooltipText = "Remove enchantment" };
                    disBtn.Pressed += () => { CardDirector.ClearEnchantment(targetCard); RefreshRealTimeCardTabs(); };
                    actionGrid.AddChild(disBtn);
                }
            }
            else if (pileType == "hand")
            {
                var exhaustBtn = new Button { Text = "Exhaust", TooltipText = "Exhaust card" };
                exhaustBtn.Pressed += () => { CardDirector.ExhaustCard(targetCard); RefreshRealTimeCardTabs(); };
                var rmBtn = new Button { Text = "Remove", TooltipText = "Remove card" };
                rmBtn.Pressed += () => { CardDirector.RemoveCard(targetCard); RefreshRealTimeCardTabs(); };
                actionGrid.AddChild(exhaustBtn);
                actionGrid.AddChild(rmBtn);

                var upBtn = new Button { Text = targetCard.IsUpgraded ? "Downgrade" : "Upgrade", TooltipText = "Toggle upgrade" };
                upBtn.Pressed += () => { CardDirector.ToggleUpgradeCard(targetCard); RefreshRealTimeCardTabs(); };
                var attrBtn = new Button { Text = "Attrs", TooltipText = "Toggle keywords" };
                attrBtn.Pressed += () => ShowAttributePicker(targetCard);
                actionGrid.AddChild(upBtn);
                actionGrid.AddChild(attrBtn);

                var enchBtn = new Button { Text = "Enchant", TooltipText = "Enchant card" };
                enchBtn.Pressed += () => ShowEnchantmentPicker(targetCard);
                actionGrid.AddChild(enchBtn);

                AddExtraCardRowActions(actionGrid, targetCard, duplicateToHand: true);

                if (targetCard.Enchantment != null)
                {
                    var disBtn = new Button { Text = "Disenchant", TooltipText = "Remove enchantment" };
                    disBtn.Pressed += () => { CardDirector.ClearEnchantment(targetCard); RefreshRealTimeCardTabs(); };
                    actionGrid.AddChild(disBtn);
                }
            }
            else if (pileType == "draw" || pileType == "discard")
            {
                var handBtn = new Button { Text = "Draw", TooltipText = "Draw to hand" };
                handBtn.Pressed += () => { CardDirector.DrawCardToHand(targetCard); RefreshRealTimeCardTabs(); };
                var exhaustBtn = new Button { Text = "Exhaust", TooltipText = "Exhaust card" };
                exhaustBtn.Pressed += () => { CardDirector.ExhaustCard(targetCard); RefreshRealTimeCardTabs(); };
                actionGrid.AddChild(handBtn);
                actionGrid.AddChild(exhaustBtn);

                var upBtn = new Button { Text = targetCard.IsUpgraded ? "Downgrade" : "Upgrade", TooltipText = "Toggle upgrade" };
                upBtn.Pressed += () => { CardDirector.ToggleUpgradeCard(targetCard); RefreshRealTimeCardTabs(); };
                var rmBtn = new Button { Text = "Remove", TooltipText = "Remove card" };
                rmBtn.Pressed += () => { CardDirector.RemoveCard(targetCard); RefreshRealTimeCardTabs(); };
                actionGrid.AddChild(upBtn);
                actionGrid.AddChild(rmBtn);

                var attrBtn = new Button { Text = "Attrs", TooltipText = "Toggle keywords" };
                attrBtn.Pressed += () => ShowAttributePicker(targetCard);
                var enchBtn = new Button { Text = "Enchant", TooltipText = "Enchant card" };
                enchBtn.Pressed += () => ShowEnchantmentPicker(targetCard);
                actionGrid.AddChild(attrBtn);
                actionGrid.AddChild(enchBtn);

                AddExtraCardRowActions(actionGrid, targetCard, duplicateToHand: false);

                if (targetCard.Enchantment != null)
                {
                    var disBtn = new Button { Text = "Disenchant", TooltipText = "Remove enchantment" };
                    disBtn.Pressed += () => { CardDirector.ClearEnchantment(targetCard); RefreshRealTimeCardTabs(); };
                    actionGrid.AddChild(disBtn);
                }
            }
            else if (pileType == "exhaust")
            {
                var handBtn = new Button { Text = "Draw to Hand", TooltipText = "Recover to hand" };
                handBtn.Pressed += () => { CardDirector.DrawCardToHand(targetCard); RefreshRealTimeCardTabs(); };
                var rmBtn = new Button { Text = "Remove", TooltipText = "Remove card" };
                rmBtn.Pressed += () => { CardDirector.RemoveCard(targetCard); RefreshRealTimeCardTabs(); };
                actionGrid.AddChild(handBtn);
                actionGrid.AddChild(rmBtn);

                var upBtn = new Button { Text = targetCard.IsUpgraded ? "Downgrade" : "Upgrade", TooltipText = "Toggle upgrade" };
                upBtn.Pressed += () => { CardDirector.ToggleUpgradeCard(targetCard); RefreshRealTimeCardTabs(); };
                var attrBtn = new Button { Text = "Attrs", TooltipText = "Toggle keywords" };
                attrBtn.Pressed += () => ShowAttributePicker(targetCard);
                actionGrid.AddChild(upBtn);
                actionGrid.AddChild(attrBtn);

                var enchBtn = new Button { Text = "Enchant", TooltipText = "Enchant card" };
                enchBtn.Pressed += () => ShowEnchantmentPicker(targetCard);
                actionGrid.AddChild(enchBtn);

                AddExtraCardRowActions(actionGrid, targetCard, duplicateToHand: true);

                if (targetCard.Enchantment != null)
                {
                    var disBtn = new Button { Text = "Disenchant", TooltipText = "Remove enchantment" };
                    disBtn.Pressed += () => { CardDirector.ClearEnchantment(targetCard); RefreshRealTimeCardTabs(); };
                    actionGrid.AddChild(disBtn);
                }
            }

            vbox.AddChild(actionGrid);
            grid.AddChild(panel);
        }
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
            RefreshRealTimeCardTabs();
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
                RefreshRealTimeCardTabs();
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
            new Vector2(580, 440),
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
                RefreshRealTimeCardTabs();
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
            () =>
            {
                onConfirmed();
                RefreshRealTimeCardTabs();
            },
            confirmText: confirmText,
            isDestructive: isDestructive);
    }

    private void AddExtraCardRowActions(GridContainer actionGrid, MegaCrit.Sts2.Core.Models.CardModel targetCard, bool duplicateToHand)
    {
        var cost0Btn = new Button { Text = "Cost 0", TooltipText = "Set cost to 0 for this combat" };
        cost0Btn.Pressed += () => { CardDirector.SetCardCombatCost(targetCard, 0); RefreshRealTimeCardTabs(); };

        var dupBtn = new Button
        {
            Text = "Dup",
            TooltipText = duplicateToHand ? "Duplicate to hand" : "Duplicate to deck"
        };
        dupBtn.Pressed += () => { CardDirector.DuplicateCard(targetCard, duplicateToHand); RefreshRealTimeCardTabs(); };

        var transformBtn = new Button { Text = "Transform", TooltipText = "Transform randomly" };
        transformBtn.Pressed += () => { CardDirector.TransformCardRandom(targetCard); RefreshRealTimeCardTabs(); };

        actionGrid.AddChild(cost0Btn);
        actionGrid.AddChild(dupBtn);
        actionGrid.AddChild(transformBtn);
    }

}
