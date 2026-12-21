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
    private Button? _potionFavoritesFilterBtn;
    private Action? _applyPotionCatalogFilter;
    private readonly List<(string Id, string DisplayName, Button StarBtn)> _potionFavoriteButtons = new();

    private Control BuildPotionsTab()
    {
        var potionsRoot = new VBoxContainer { Name = "Potions", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        
        var subTabs = new TabContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        potionsRoot.AddChild(subTabs);

        subTabs.AddChild(BuildAvailablePotionsSubTab());
        subTabs.AddChild(BuildActivePotionsSubTab());

        subTabs.SetTabIcon(0, ModIcons.Get("catalog", new Color(0.45f, 0.95f, 0.65f)));
        subTabs.SetTabIcon(1, ModIcons.Get("potion", new Color(0.45f, 0.95f, 0.65f)));

        AttachTabAnimations(subTabs, new Color(0.4f, 0.8f, 1f, 0.95f));

        subTabs.TabChanged += (subTabIdx) => RefreshRealTimePotionTabs();

        return potionsRoot;
    }

    private Control BuildAvailablePotionsSubTab()
    {
        var root = new VBoxContainer
        {
            Name = "Catalog",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        root.AddThemeConstantOverride("separation", 8);

        root.AddChild(new Label { Text = "Potions:", Modulate = new Color(0.4f, 0.8f, 1f), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });

        var filterRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        filterRow.AddThemeConstantOverride("separation", 6);
        var searchInput = new LineEdit
        {
            PlaceholderText = "Search potions...",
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

        _potionFavoritesFilterBtn = new Button
        {
            Text = "★ Favorites",
            ToggleMode = true,
            TooltipText = "Show only favorited potions"
        };
        UpdatePotionFavFilterVisual(_potionFavoritesFilterBtn, false);
        _potionFavoritesFilterBtn.Toggled += active =>
        {
            UpdatePotionFavFilterVisual(_potionFavoritesFilterBtn, active);
            _applyPotionCatalogFilter?.Invoke();
        };
        filterRow.AddChild(_potionFavoritesFilterBtn);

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
        _potionFavoriteButtons.Clear();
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
                Text = $"{potion.Rarity} • {GameHelper.FormatPascalOrSnakeToWords(potion.Usage.ToString())}",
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

            string capturedId = potion.TypeName;
            string capturedTitle = potion.Title;
            var favBtn = new Button
            {
                Flat = true,
                CustomMinimumSize = new Vector2(28, 28),
                FocusMode = Control.FocusModeEnum.None
            };
            UpdatePotionFavStarVisual(favBtn, ConfigManager.IsFavorite("potions", capturedId), capturedTitle);
            favBtn.Pressed += () =>
            {
                bool isFav = ConfigManager.ToggleFavorite("potions", capturedId);
                UpdatePotionFavStarVisual(favBtn, isFav, capturedTitle);
                if (_potionFavoritesFilterBtn != null && GodotObject.IsInstanceValid(_potionFavoritesFilterBtn) && _potionFavoritesFilterBtn.ButtonPressed)
                {
                    _applyPotionCatalogFilter?.Invoke();
                }
            };
            hCardBox.AddChild(favBtn);
            _potionFavoriteButtons.Add((capturedId, capturedTitle, favBtn));

            var addBtn = new Button
            {
                Text = " + ",
                TooltipText = $"Add {potion.Title}",
                CustomMinimumSize = new Vector2(36, 32)
            };
            addBtn.Pressed += () => PotionDirector.AddPotion(capturedId);
            hCardBox.AddChild(addBtn);

            card.AddChild(hCardBox);
            grid.AddChild(card);

            _availablePotionEntries.Add(new ItemEntry(potion.TypeName, potion.Title, card, titleLbl, potion.Rarity.ToString(), potion.Description));
        }

        _applyPotionCatalogFilter = () =>
        {
            if (!GodotObject.IsInstanceValid(searchInput) || !GodotObject.IsInstanceValid(rarityOption)) return;
            string query = searchInput.Text.Trim();
            int rarityIdx = rarityOption.Selected;
            bool favoritesOnly = _potionFavoritesFilterBtn != null &&
                                 GodotObject.IsInstanceValid(_potionFavoritesFilterBtn) &&
                                 _potionFavoritesFilterBtn.ButtonPressed;

            foreach (var entry in _availablePotionEntries)
            {
                if (!GodotObject.IsInstanceValid(entry.Card)) continue;

                bool matchesQuery = string.IsNullOrEmpty(query) ||
                    entry.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    entry.Id.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(entry.Description) && entry.Description.Contains(query, StringComparison.OrdinalIgnoreCase));

                bool matchesRarity = rarityIdx == 0 ||
                    (rarityIdx == 1 && entry.Rarity.Equals("Common", StringComparison.OrdinalIgnoreCase)) ||
                    (rarityIdx == 2 && entry.Rarity.Equals("Uncommon", StringComparison.OrdinalIgnoreCase)) ||
                    (rarityIdx == 3 && entry.Rarity.Equals("Rare", StringComparison.OrdinalIgnoreCase));

                bool matchesFavorite = !favoritesOnly || ConfigManager.IsFavorite("potions", entry.Id);

                entry.Card.Visible = matchesQuery && matchesRarity && matchesFavorite;
            }
        };

        searchInput.TextChanged += _ => _applyPotionCatalogFilter?.Invoke();
        rarityOption.ItemSelected += _ => _applyPotionCatalogFilter?.Invoke();

        return root;
    }

    private void RefreshPotionFavoritesVisuals()
    {
        foreach (var (id, displayName, starBtn) in _potionFavoriteButtons)
        {
            if (!GodotObject.IsInstanceValid(starBtn)) continue;
            UpdatePotionFavStarVisual(starBtn, ConfigManager.IsFavorite("potions", id), displayName);
        }

        if (_potionFavoritesFilterBtn != null && GodotObject.IsInstanceValid(_potionFavoritesFilterBtn))
        {
            UpdatePotionFavFilterVisual(_potionFavoritesFilterBtn, _potionFavoritesFilterBtn.ButtonPressed);
        }

        _applyPotionCatalogFilter?.Invoke();
    }

    private static void UpdatePotionFavStarVisual(Button? btn, bool isFavorite, string itemName)
    {
        if (btn == null || !GodotObject.IsInstanceValid(btn)) return;
        btn.Text = isFavorite ? "★" : "☆";
        btn.Modulate = isFavorite
            ? new Color(1f, 0.82f, 0.25f)
            : new Color(0.55f, 0.58f, 0.66f, 0.75f);
        btn.TooltipText = isFavorite
            ? $"Remove {itemName} from favorites"
            : $"Add {itemName} to favorites";
    }

    private static void UpdatePotionFavFilterVisual(Button? btn, bool active)
    {
        if (btn == null || !GodotObject.IsInstanceValid(btn)) return;
        btn.Modulate = active
            ? new Color(1f, 0.85f, 0.30f)
            : new Color(0.80f, 0.82f, 0.88f);
    }

    private Control BuildActivePotionsSubTab()
    {
        var root = new VBoxContainer
        {
            Name = "Current",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        root.AddThemeConstantOverride("separation", 8);

        var topBarBox = new HBoxContainer();
        topBarBox.AddThemeConstantOverride("separation", 12);
        
        var titleLabel = new Label { Text = "Equipped Potions:", Modulate = new Color(0.4f, 0.95f, 0.6f), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        topBarBox.AddChild(titleLabel);

        var slotLabel = new Label { Text = "Slots: " };
        topBarBox.AddChild(slotLabel);

        _potionSlotsSpin = new SpinBox 
        { 
            MinValue = 1, 
            MaxValue = 10, 
            Step = 1, 
            Value = PotionDirector.GetMaxPotionSlots(), 
            TooltipText = "Max potion slots (1–10)." 
        }.MakeNumericOnly();
        _potionSlotsSpin.ValueChanged += val =>
        {
            if (_isLoadingSettings) return;
            PotionDirector.SetMaxPotionSlots((int)val);
        };
        topBarBox.AddChild(_potionSlotsSpin);

        var clearAllBtn = new Button
        {
            Text = "Discard All",
            Icon = ModIcons.Get("delete", new Color(1f, 0.45f, 0.45f))
        };
        clearAllBtn.Pressed += () => PotionDirector.ClearAllPotions();
        topBarBox.AddChild(clearAllBtn);

        var refreshBtn = new Button
        {
            Text = "Refresh",
            Icon = ModIcons.Get("refresh", new Color(0.55f, 0.85f, 1f))
        };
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
        _potionsRefreshPending = false;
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
            _activePotionsGrid.RemoveChild(child);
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
                    Text = "Empty (Pre-Run)",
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
                    Text = $"{potion.Rarity} • {GameHelper.FormatPascalOrSnakeToWords(potion.Usage.ToString())}",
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
                discardBtn.Pressed += () => PotionDirector.RemovePotion(capturedPotion);
                slotHBox.AddChild(discardBtn);
            }
            else
            {
                var emptyLabel = new Label
                {
                    Text = "Empty",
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
