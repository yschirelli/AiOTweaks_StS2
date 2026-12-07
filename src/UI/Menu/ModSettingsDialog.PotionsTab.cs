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
    private Control BuildPotionsTab()
    {
        var potionsRoot = new VBoxContainer { Name = "Potions", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        
        var subTabs = new TabContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        potionsRoot.AddChild(subTabs);

        subTabs.AddChild(BuildAvailablePotionsSubTab());
        subTabs.AddChild(BuildActivePotionsSubTab());

        AttachTabAnimations(subTabs, new Color(0.4f, 0.8f, 1f, 0.95f));

        subTabs.TabChanged += (subTabIdx) => RefreshRealTimePotionTabs();

        return potionsRoot;
    }

    private Control BuildAvailablePotionsSubTab()
    {
        var root = new VBoxContainer
        {
            Name = "Available Potions",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        root.AddThemeConstantOverride("separation", 8);

        root.AddChild(new Label { Text = "Available Potions Catalog:", Modulate = new Color(0.4f, 0.8f, 1f), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });

        var filterRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var searchInput = new LineEdit
        {
            PlaceholderText = "Search potions by name, ID, or description (e.g. 'Fire', 'Block', 'Strength')...",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClearButtonEnabled = true
        };
        filterRow.AddChild(searchInput);

        var rarityOption = new OptionButton { CustomMinimumSize = new Vector2(160, 0) };
        rarityOption.AddItem("All Rarities", 0);
        rarityOption.AddItem("Common", 1);
        rarityOption.AddItem("Uncommon", 2);
        rarityOption.AddItem("Rare", 3);
        filterRow.AddChild(rarityOption);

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
            Columns = 3,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 10);
        scroll.AddChild(grid);

        _availablePotionEntries.Clear();
        var allPotions = GameHelper.GetAllPotionInfos();

        foreach (var potion in allPotions)
        {
            var card = new FormattedTooltipPanel { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            var cardStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.12f, 0.14f, 0.18f, 0.95f),
                BorderColor = GameHelper.GetPotionRarityColor(potion.Rarity) * 0.7f,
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
            card.AddThemeStyleboxOverride("panel", cardStyle);

            var hCardBox = new HBoxContainer();
            hCardBox.AddThemeConstantOverride("separation", 8);

            var iconTex = GameHelper.GetPotionIcon(potion.CanonicalInstance);
            if (iconTex != null)
            {
                var iconRect = new TextureRect
                {
                    Texture = iconTex,
                    CustomMinimumSize = new Vector2(32, 32),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    MouseFilter = Control.MouseFilterEnum.Pass
                };
                hCardBox.AddChild(iconRect);
            }

            var textVBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Pass };
            string fullTooltip = GameHelper.GetPotionFullTooltip(potion.CanonicalInstance);
            card.TooltipText = fullTooltip;

            var titleLbl = new FormattedTooltipLabel
            {
                Text = potion.Title,
                Modulate = GameHelper.GetPotionRarityColor(potion.Rarity),
                TooltipText = fullTooltip
            };
            textVBox.AddChild(titleLbl);

            var metaLbl = new Label
            {
                Text = $"{potion.Rarity} • {potion.Usage}",
                Modulate = new Color(0.6f, 0.65f, 0.75f, 0.8f),
                MouseFilter = Control.MouseFilterEnum.Pass
            };
            textVBox.AddChild(metaLbl);

            if (!string.IsNullOrWhiteSpace(potion.Description))
            {
                var descLbl = new RichTextLabel
                {
                    BbcodeEnabled = true,
                    Text = GameHelper.FormatBbCodeForGodot(potion.Description),
                    FitContent = true,
                    ScrollActive = false,
                    AutowrapMode = TextServer.AutowrapMode.WordSmart,
                    MouseFilter = Control.MouseFilterEnum.Pass
                };
                textVBox.AddChild(descLbl);
            }

            hCardBox.AddChild(textVBox);

            var addBtn = new Button
            {
                Text = " + ",
                TooltipText = $"Add '{potion.Title}' to player inventory",
                CustomMinimumSize = new Vector2(36, 32)
            };
            string capturedId = potion.TypeName;
            addBtn.Pressed += () =>
            {
                PotionDirector.AddPotion(capturedId);
                RefreshRealTimePotionTabs();
            };
            hCardBox.AddChild(addBtn);

            card.AddChild(hCardBox);
            grid.AddChild(card);

            _availablePotionEntries.Add(new ItemEntry(potion.TypeName, potion.Title, card, titleLbl, potion.Rarity.ToString(), potion.Description));
        }

        void ApplyFilter()
        {
            string query = searchInput.Text.Trim();
            int rarityIdx = rarityOption.Selected;

            foreach (var entry in _availablePotionEntries)
            {
                bool matchesQuery = string.IsNullOrEmpty(query) ||
                    entry.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    entry.Id.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(entry.Description) && entry.Description.Contains(query, StringComparison.OrdinalIgnoreCase));

                bool matchesRarity = rarityIdx == 0 ||
                    (rarityIdx == 1 && entry.Rarity.Equals("Common", StringComparison.OrdinalIgnoreCase)) ||
                    (rarityIdx == 2 && entry.Rarity.Equals("Uncommon", StringComparison.OrdinalIgnoreCase)) ||
                    (rarityIdx == 3 && entry.Rarity.Equals("Rare", StringComparison.OrdinalIgnoreCase));

                entry.Card.Visible = matchesQuery && matchesRarity;
            }
        }

        searchInput.TextChanged += _ => ApplyFilter();
        rarityOption.ItemSelected += _ => ApplyFilter();

        return root;
    }

    private Control BuildActivePotionsSubTab()
    {
        var root = new VBoxContainer
        {
            Name = "Current Potions",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        root.AddThemeConstantOverride("separation", 8);

        var topBarBox = new HBoxContainer();
        topBarBox.AddThemeConstantOverride("separation", 12);
        
        var titleLabel = new Label { Text = "Equipped Potion Slots & Inventory:", Modulate = new Color(0.4f, 0.95f, 0.6f), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        topBarBox.AddChild(titleLabel);

        var slotLabel = new Label { Text = "Max Potion Slots: " };
        topBarBox.AddChild(slotLabel);

        _potionSlotsSpin = new SpinBox 
        { 
            MinValue = 1, 
            MaxValue = 10, 
            Step = 1, 
            Value = PotionDirector.GetMaxPotionSlots(), 
            TooltipText = "Real-time maximum potion slots. Changes update dynamically in real time and shift top-bar room/floor/boss icons." 
        }.MakeNumericOnly();
        _potionSlotsSpin.ValueChanged += val =>
        {
            if (_isLoadingSettings) return;
            PotionDirector.SetMaxPotionSlots((int)val);
            RefreshRealTimePotionTabs();
        };
        topBarBox.AddChild(_potionSlotsSpin);

        var clearAllBtn = new Button { Text = " Discard All Potions " };
        clearAllBtn.Pressed += () =>
        {
            PotionDirector.ClearAllPotions();
            RefreshRealTimePotionTabs();
        };
        topBarBox.AddChild(clearAllBtn);

        var refreshBtn = new Button { Text = " Refresh " };
        refreshBtn.Pressed += RefreshRealTimePotionTabs;
        topBarBox.AddChild(refreshBtn);

        root.AddChild(topBarBox);
        root.AddChild(new HSeparator());

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        root.AddChild(scroll);

        _activePotionsGrid = new GridContainer
        {
            Columns = 2,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        _activePotionsGrid.AddThemeConstantOverride("h_separation", 14);
        _activePotionsGrid.AddThemeConstantOverride("v_separation", 12);
        scroll.AddChild(_activePotionsGrid);

        return root;
    }

    private void RefreshRealTimePotionTabs()
    {
        if (_dialogPanel == null || !_dialogPanel.Visible) return;

        if (_potionSlotsSpin != null)
        {
            int currentMaxSlots = PotionDirector.GetMaxPotionSlots();
            if ((int)_potionSlotsSpin.Value != currentMaxSlots)
            {
                _potionSlotsSpin.SetValueNoSignal(currentMaxSlots);
            }
        }

        if (_activePotionsGrid == null || !GodotObject.IsInstanceValid(_activePotionsGrid)) return;

        foreach (var child in _activePotionsGrid.GetChildren())
        {
            child.QueueFree();
        }

        var player = GameHelper.GetActivePlayer();
        if (player == null)
        {
            int configuredSlots = ConfigManager.Current.PreRunTweaks.PotionSlots;
            for (int i = 0; i < configuredSlots; i++)
            {
                var slotCard = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
                var cardStyle = new StyleBoxFlat
                {
                    BgColor = new Color(0.08f, 0.09f, 0.12f, 0.85f),
                    BorderColor = new Color(0.25f, 0.28f, 0.35f, 0.6f),
                    BorderWidthLeft = 2,
                    BorderWidthRight = 1,
                    BorderWidthTop = 1,
                    BorderWidthBottom = 1,
                    CornerRadiusTopLeft = 6,
                    CornerRadiusTopRight = 6,
                    CornerRadiusBottomLeft = 6,
                    CornerRadiusBottomRight = 6,
                    ContentMarginLeft = 10,
                    ContentMarginRight = 10,
                    ContentMarginTop = 8,
                    ContentMarginBottom = 8
                };
                slotCard.AddThemeStyleboxOverride("panel", cardStyle);

                var slotHBox = new HBoxContainer();
                slotHBox.AddThemeConstantOverride("separation", 10);

                var slotBadge = new Label
                {
                    Text = $"Slot #{i + 1}:",
                    Modulate = new Color(0.6f, 0.85f, 1f),
                    CustomMinimumSize = new Vector2(65, 0)
                };
                slotHBox.AddChild(slotBadge);

                var emptyLabel = new Label
                {
                    Text = "[ Ready for Run • Starting Potion Slot ]",
                    Modulate = new Color(0.5f, 0.55f, 0.65f, 0.75f),
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
                };
                slotHBox.AddChild(emptyLabel);

                slotCard.AddChild(slotHBox);
                _activePotionsGrid.AddChild(slotCard);
            }
            return;
        }

        int maxSlots = player.MaxPotionCount;
        var potionSlots = player.PotionSlots;

        for (int i = 0; i < maxSlots; i++)
        {
            int slotIndex = i;
            var potion = (potionSlots != null && i < potionSlots.Count) ? potionSlots[i] : null;

            var slotCard = new FormattedTooltipPanel { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            var cardStyle = new StyleBoxFlat
            {
                BgColor = potion != null ? new Color(0.12f, 0.15f, 0.20f, 0.95f) : new Color(0.08f, 0.09f, 0.12f, 0.85f),
                BorderColor = potion != null ? GameHelper.GetPotionRarityColor(potion.Rarity) * 0.8f : new Color(0.25f, 0.28f, 0.35f, 0.6f),
                BorderWidthLeft = 2,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 6,
                CornerRadiusTopRight = 6,
                CornerRadiusBottomLeft = 6,
                CornerRadiusBottomRight = 6,
                ContentMarginLeft = 10,
                ContentMarginRight = 10,
                ContentMarginTop = 8,
                ContentMarginBottom = 8
            };
            slotCard.AddThemeStyleboxOverride("panel", cardStyle);

            var slotHBox = new HBoxContainer();
            slotHBox.AddThemeConstantOverride("separation", 10);

            var slotBadge = new Label
            {
                Text = $"Slot #{i + 1}:",
                Modulate = new Color(0.6f, 0.85f, 1f),
                CustomMinimumSize = new Vector2(65, 0),
                MouseFilter = Control.MouseFilterEnum.Pass
            };
            slotHBox.AddChild(slotBadge);

            if (potion != null)
            {
                var iconTex = GameHelper.GetPotionIcon(potion);
                if (iconTex != null)
                {
                    var iconRect = new TextureRect
                    {
                        Texture = iconTex,
                        CustomMinimumSize = new Vector2(36, 36),
                        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                        MouseFilter = Control.MouseFilterEnum.Pass
                    };
                    slotHBox.AddChild(iconRect);
                }

                var textVBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Pass };
                string fullTooltip = GameHelper.GetPotionFullTooltip(potion);
                slotCard.TooltipText = fullTooltip;

                string rawTitle = potion.Title?.GetFormattedText() ?? "";
                string title = !string.IsNullOrWhiteSpace(rawTitle) ? GameHelper.CleanBbCode(rawTitle) : potion.GetType().Name;

                var titleLbl = new FormattedTooltipLabel
                {
                    Text = title,
                    Modulate = GameHelper.GetPotionRarityColor(potion.Rarity),
                    TooltipText = fullTooltip
                };
                textVBox.AddChild(titleLbl);

                var metaLbl = new Label
                {
                    Text = $"{potion.Rarity} • {potion.Usage}",
                    Modulate = new Color(0.65f, 0.7f, 0.8f, 0.85f),
                    MouseFilter = Control.MouseFilterEnum.Pass
                };
                textVBox.AddChild(metaLbl);

                string desc = GameHelper.GetPotionDescription(potion);
                if (!string.IsNullOrWhiteSpace(desc))
                {
                    var descLbl = new RichTextLabel
                    {
                        BbcodeEnabled = true,
                        Text = GameHelper.FormatBbCodeForGodot(desc),
                        FitContent = true,
                        ScrollActive = false,
                        AutowrapMode = TextServer.AutowrapMode.WordSmart,
                        MouseFilter = Control.MouseFilterEnum.Pass
                    };
                    textVBox.AddChild(descLbl);
                }

                slotHBox.AddChild(textVBox);

                var discardBtn = new Button
                {
                    Text = " Discard ",
                    TooltipText = $"Discard {title}",
                    CustomMinimumSize = new Vector2(80, 32)
                };
                var capturedPotion = potion;
                discardBtn.Pressed += () =>
                {
                    PotionDirector.RemovePotion(capturedPotion);
                    RefreshRealTimePotionTabs();
                };
                slotHBox.AddChild(discardBtn);
            }
            else
            {
                var emptyLabel = new Label
                {
                    Text = "[ Empty Slot ]",
                    Modulate = new Color(0.5f, 0.55f, 0.65f, 0.75f),
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
                };
                slotHBox.AddChild(emptyLabel);
            }

            slotCard.AddChild(slotHBox);
            _activePotionsGrid.AddChild(slotCard);
        }
    }

}
