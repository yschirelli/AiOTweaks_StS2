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
    private Button? _addSelectedRelicsBtn;
    private Button? _removeSelectedRelicsBtn;
    private readonly HashSet<MegaCrit.Sts2.Core.Models.RelicModel> _selectedEquippedRelics = new();
    private readonly List<MegaCrit.Sts2.Core.Models.RelicModel> _currentEquippedRelics = new();
    private readonly Dictionary<MegaCrit.Sts2.Core.Models.RelicModel, (CheckBox Check, StyleBoxFlat Style, Color DefaultBorder)> _equippedRelicWidgets = new();

    private Control BuildRelicsTab()
    {
        var relicsRoot = new VBoxContainer { Name = "Relics", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        
        var subTabs = new TabContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        relicsRoot.AddChild(subTabs);

        subTabs.AddChild(BuildAvailableRelicsSubTab());
        subTabs.AddChild(BuildActiveRelicsSubTab());

        subTabs.SetTabIcon(0, ModIcons.Get("catalog", new Color(0.85f, 0.55f, 1f)));
        subTabs.SetTabIcon(1, ModIcons.Get("equipped", new Color(0.85f, 0.55f, 1f)));

        AttachTabAnimations(subTabs, new Color(0.85f, 0.55f, 1f, 0.95f));

        subTabs.TabChanged += (subTabIdx) => RefreshRealTimeRelicTabs();

        return relicsRoot;
    }

    private Control BuildAvailableRelicsSubTab()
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
        titleBox.AddChild(new Label { Text = "Relics:", Modulate = new Color(0.85f, 0.55f, 1f), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });

        static void ApplyCatalogRelicBorder(StyleBoxFlat style, bool selected)
        {
            style.BorderColor = selected
                ? new Color(0.85f, 0.55f, 1f, 1f)
                : new Color(0.25f, 0.25f, 0.38f, 0.7f);
            style.BgColor = selected
                ? new Color(0.18f, 0.14f, 0.28f, 0.98f)
                : new Color(0.12f, 0.12f, 0.18f, 0.95f);
        }

        void UpdateCatalogRelicButtons()
        {
            int count = _availableRelicEntries.Count(e => e.SelectCheckBox?.ButtonPressed == true);
            if (_addSelectedRelicsBtn != null && GodotObject.IsInstanceValid(_addSelectedRelicsBtn))
            {
                _addSelectedRelicsBtn.Text = $"Add Selected ({count})";
                _addSelectedRelicsBtn.Disabled = count == 0;
            }
        }

        void SetCatalogRelicsChecked(bool checkOnlyVisible)
        {
            foreach (var entry in _availableRelicEntries)
            {
                bool target = checkOnlyVisible ? (entry.Container.Visible ? true : entry.SelectCheckBox?.ButtonPressed == true) : false;
                if (entry.SelectCheckBox != null && entry.SelectCheckBox.ButtonPressed != target)
                {
                    entry.SelectCheckBox.SetPressedNoSignal(target);
                }
                if (entry.CardStyle != null)
                {
                    ApplyCatalogRelicBorder(entry.CardStyle, target);
                }
            }
            UpdateCatalogRelicButtons();
        }

        var selectAllBtn = new Button { Text = "Select All", TooltipText = "Select all currently filtered relics" };
        selectAllBtn.Pressed += () => SetCatalogRelicsChecked(checkOnlyVisible: true);
        titleBox.AddChild(selectAllBtn);

        var unselectAllBtn = new Button { Text = "Unselect All", TooltipText = "Clear relic selection" };
        unselectAllBtn.Pressed += () => SetCatalogRelicsChecked(checkOnlyVisible: false);
        titleBox.AddChild(unselectAllBtn);

        _addSelectedRelicsBtn = new Button
        {
            Text = "Add Selected (0)",
            Icon = ModIcons.Get("add", new Color(0.45f, 0.95f, 0.65f)),
            Disabled = true,
            TooltipText = "Add all selected relics to your inventory"
        };
        _addSelectedRelicsBtn.Pressed += () =>
        {
            var selectedIds = _availableRelicEntries
                .Where(e => e.SelectCheckBox?.ButtonPressed == true)
                .Select(e => e.Id)
                .ToList();
            if (selectedIds.Count == 0) return;

            void DoAdd()
            {
                RelicDirector.AddRelics(selectedIds);
                SetCatalogRelicsChecked(checkOnlyVisible: false);
            }

            if (selectedIds.Count > 15)
            {
                ShowConfirmModal(
                    "Add Selected Relics",
                    $"Add {selectedIds.Count} selected relics to your inventory?",
                    DoAdd,
                    confirmText: $"Add {selectedIds.Count}",
                    isDestructive: false);
            }
            else
            {
                DoAdd();
            }
        };
        titleBox.AddChild(_addSelectedRelicsBtn);
        root.AddChild(titleBox);

        var searchRow = new HBoxContainer();
        var searchInput = new LineEdit
        {
            PlaceholderText = "Search relics...",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClearButtonEnabled = true
        };
        searchRow.AddChild(searchInput);
        root.AddChild(searchRow);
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
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 10);
        scroll.AddChild(grid);

        var allRelics = AIOTweaks.Core.GameHelper.GetAllRelicIds();
        _availableRelicEntries.Clear();

        foreach (var r in allRelics)
        {
            var canonical = GameHelper.FindCanonicalRelicModel(r);
            string fullTooltip = canonical != null ? GameHelper.GetRelicFullTooltip(canonical) : r;
            string relicTitle = !string.IsNullOrWhiteSpace(canonical?.Title.GetFormattedText()) ? canonical.Title.GetFormattedText() : r;
            Color rarityColor = GameHelper.GetRelicRarityColor(canonical);

            var panel = new FormattedTooltipPanel 
            { 
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                TooltipText = fullTooltip
            };
            var style = new StyleBoxFlat
            {
                BgColor = new Color(0.12f, 0.12f, 0.18f, 0.95f),
                BorderWidthBottom = 1,
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderColor = new Color(0.25f, 0.25f, 0.38f, 0.7f),
                CornerRadiusTopLeft = 6,
                CornerRadiusTopRight = 6,
                CornerRadiusBottomLeft = 6,
                CornerRadiusBottomRight = 6
            };
            panel.AddThemeStyleboxOverride("panel", style);

            var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Pass };
            margin.AddThemeConstantOverride("margin_top", 6);
            margin.AddThemeConstantOverride("margin_bottom", 6);
            margin.AddThemeConstantOverride("margin_left", 8);
            margin.AddThemeConstantOverride("margin_right", 8);
            panel.AddChild(margin);

            var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Pass };
            row.AddThemeConstantOverride("separation", 6);
            margin.AddChild(row);

            var selectCb = new CheckBox
            {
                Text = "",
                TooltipText = "Select relic for batch add"
            };
            selectCb.Toggled += active =>
            {
                ApplyCatalogRelicBorder(style, active);
                UpdateCatalogRelicButtons();
            };
            row.AddChild(selectCb);

            var tex = GameHelper.GetRelicIcon(canonical);
            if (tex != null)
            {
                var iconRect = new TextureRect
                {
                    Texture = tex,
                    CustomMinimumSize = new Vector2(44, 44),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    TextureFilter = CanvasItem.TextureFilterEnum.Linear,
                    MouseFilter = Control.MouseFilterEnum.Pass
                };
                row.AddChild(iconRect);
            }

            var textVBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Pass };
            var lbl = new FormattedTooltipLabel 
            { 
                Text = relicTitle, 
                CustomMinimumSize = new Vector2(110, 0), 
                ClipText = true, 
                Modulate = rarityColor,
                TooltipText = fullTooltip
            };
            textVBox.AddChild(lbl);

            var rarityLabel = new Label
            {
                Text = canonical != null ? canonical.Rarity.ToString() : "",
                Modulate = new Color(0.6f, 0.6f, 0.7f, 0.8f),
                MouseFilter = Control.MouseFilterEnum.Pass
            };
            textVBox.AddChild(rarityLabel);
            row.AddChild(textVBox);

            var btnVBox = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            btnVBox.AddThemeConstantOverride("separation", 2);

            var addBtn = new Button { Text = "+", TooltipText = "Add", CustomMinimumSize = new Vector2(28, 22) };
            addBtn.Pressed += () => RelicDirector.AddRelic(r);
            var rmBtn = new Button { Text = "-", TooltipText = "Remove", CustomMinimumSize = new Vector2(28, 22) };
            rmBtn.Pressed += () => RelicDirector.RemoveRelic(r);

            btnVBox.AddChild(addBtn);
            btnVBox.AddChild(rmBtn);
            row.AddChild(btnVBox);

            grid.AddChild(panel);
            _availableRelicEntries.Add(new ItemEntry(r, panel, lbl)
            {
                SelectCheckBox = selectCb,
                CardStyle = style
            });
        }

        searchInput.TextChanged += query =>
        {
            string q = query.Trim();
            foreach (var entry in _availableRelicEntries)
            {
                bool matches = string.IsNullOrEmpty(q) ||
                               entry.SearchText.Contains(q, StringComparison.OrdinalIgnoreCase);
                entry.Container.Visible = matches;
            }
        };

        return root;
    }

    private Control BuildActiveRelicsSubTab()
    {
        var root = new VBoxContainer
        {
            Name = "Equipped",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        root.AddThemeConstantOverride("separation", 8);

        var titleBox = new HBoxContainer();
        titleBox.AddThemeConstantOverride("separation", 6);
        titleBox.AddChild(new Label { Text = "Equipped Relics:", Modulate = new Color(0.85f, 0.55f, 1f), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });

        var selectAllBtn = new Button { Text = "Select All", TooltipText = "Select all equipped relics" };
        selectAllBtn.Pressed += () => SetEquippedRelicsChecked(true);
        titleBox.AddChild(selectAllBtn);

        var unselectAllBtn = new Button { Text = "Unselect All", TooltipText = "Clear equipped relic selection" };
        unselectAllBtn.Pressed += () => SetEquippedRelicsChecked(false);
        titleBox.AddChild(unselectAllBtn);

        _removeSelectedRelicsBtn = new Button
        {
            Text = "Remove Selected (0)",
            Icon = ModIcons.Get("delete", new Color(1f, 0.45f, 0.45f)),
            Disabled = true,
            TooltipText = "Remove all selected relics from your player"
        };
        _removeSelectedRelicsBtn.Pressed += () =>
        {
            var toRemove = _selectedEquippedRelics.ToList();
            if (toRemove.Count == 0) return;
            ShowConfirmModal(
                "Remove Selected Relics",
                $"Remove {toRemove.Count} selected relic(s)?",
                () =>
                {
                    RelicDirector.RemoveRelics(toRemove);
                    _selectedEquippedRelics.Clear();
                    UpdateEquippedRelicsButton();
                },
                confirmText: $"Remove {toRemove.Count}",
                isDestructive: true);
        };
        titleBox.AddChild(_removeSelectedRelicsBtn);

        var refreshBtn = new Button
        {
            Text = "Refresh",
            Icon = ModIcons.Get("refresh", new Color(0.55f, 0.85f, 1f))
        };
        refreshBtn.Pressed += () => RefreshRealTimeRelicTabs();
        titleBox.AddChild(refreshBtn);
        root.AddChild(titleBox);
        root.AddChild(new HSeparator());

        var scroll = new ScrollContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        root.AddChild(scroll);

        _activeRelicsGrid = new GridContainer { Columns = 4, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        scroll.AddChild(_activeRelicsGrid);
        return root;
    }

    private void RefreshRealTimeRelicTabs()
    {
        _relicsRefreshPending = false;
        if (_dialogPanel == null || !_dialogPanel.Visible) return;

        var player = GameHelper.GetActivePlayer();
        var playerRelics = GameHelper.GetPlayerRelics();

        if (_activeRelicsGrid != null)
        {
            _activeRelicsGrid.Columns = 4;
            _activeRelicsGrid.AddThemeConstantOverride("h_separation", 10);
            _activeRelicsGrid.AddThemeConstantOverride("v_separation", 10);

            foreach (Node child in _activeRelicsGrid.GetChildren())
            {
                _activeRelicsGrid.RemoveChild(child);
                child.QueueFree();
            }

            _currentEquippedRelics.Clear();
            _equippedRelicWidgets.Clear();
            if (playerRelics != null)
            {
                foreach (var r in playerRelics)
                {
                    if (r != null) _currentEquippedRelics.Add(r);
                }
            }
            _selectedEquippedRelics.IntersectWith(_currentEquippedRelics);

            if (player == null)
            {
                UpdateEquippedRelicsButton();
                var notice = new Label
                {
                    Text = "Start a run to view equipped relics.",
                    Modulate = new Color(0.8f, 0.8f, 0.8f, 0.7f),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    CustomMinimumSize = new Vector2(400, 60),
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
                };
                _activeRelicsGrid.AddChild(notice);
            }
            else if (playerRelics == null || playerRelics.Count == 0)
            {
                UpdateEquippedRelicsButton();
                var emptyLabel = new Label
                {
                    Text = "No relics equipped.",
                    Modulate = new Color(0.7f, 0.7f, 0.7f, 0.7f),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    CustomMinimumSize = new Vector2(400, 60),
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
                };
                _activeRelicsGrid.AddChild(emptyLabel);
            }
            else
            {
                foreach (var relic in playerRelics)
                {
                    if (relic == null) continue;

                    string relicName = !string.IsNullOrWhiteSpace(relic.Title.GetFormattedText()) ? relic.Title.GetFormattedText() : relic.GetType().Name;
                    string fullTooltip = GameHelper.GetRelicFullTooltip(relic);
                    Color rarityColor = GameHelper.GetRelicRarityColor(relic);
                    Color defaultBorder = rarityColor * 0.7f;
                    bool isChecked = _selectedEquippedRelics.Contains(relic);

                    var panel = new FormattedTooltipPanel 
                    { 
                        SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                        TooltipText = fullTooltip
                    };
                    var style = new StyleBoxFlat
                    {
                        BgColor = isChecked ? new Color(0.18f, 0.14f, 0.28f, 0.98f) : new Color(0.14f, 0.13f, 0.22f, 0.95f),
                        BorderWidthBottom = 1,
                        BorderWidthLeft = 1,
                        BorderWidthRight = 1,
                        BorderWidthTop = 1,
                        BorderColor = isChecked ? new Color(0.85f, 0.55f, 1f, 1f) : defaultBorder,
                        CornerRadiusTopLeft = 6,
                        CornerRadiusTopRight = 6,
                        CornerRadiusBottomLeft = 6,
                        CornerRadiusBottomRight = 6
                    };
                    panel.AddThemeStyleboxOverride("panel", style);

                    var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Pass };
                    margin.AddThemeConstantOverride("margin_top", 6);
                    margin.AddThemeConstantOverride("margin_bottom", 6);
                    margin.AddThemeConstantOverride("margin_left", 8);
                    margin.AddThemeConstantOverride("margin_right", 8);
                    panel.AddChild(margin);

                    var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Pass };
                    row.AddThemeConstantOverride("separation", 6);
                    margin.AddChild(row);

                    var selectCb = new CheckBox
                    {
                        Text = "",
                        ButtonPressed = isChecked,
                        TooltipText = "Select relic for batch remove"
                    };
                    var capturedRelic = relic;
                    selectCb.Toggled += active =>
                    {
                        if (active) _selectedEquippedRelics.Add(capturedRelic);
                        else _selectedEquippedRelics.Remove(capturedRelic);
                        style.BorderColor = active ? new Color(0.85f, 0.55f, 1f, 1f) : defaultBorder;
                        style.BgColor = active ? new Color(0.18f, 0.14f, 0.28f, 0.98f) : new Color(0.14f, 0.13f, 0.22f, 0.95f);
                        UpdateEquippedRelicsButton();
                    };
                    row.AddChild(selectCb);
                    _equippedRelicWidgets[relic] = (selectCb, style, defaultBorder);

                    var tex = GameHelper.GetRelicIcon(relic);
                    if (tex != null)
                    {
                        var iconRect = new TextureRect
                        {
                            Texture = tex,
                            CustomMinimumSize = new Vector2(46, 46),
                            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                            TextureFilter = CanvasItem.TextureFilterEnum.Linear,
                            MouseFilter = Control.MouseFilterEnum.Pass
                        };
                        row.AddChild(iconRect);
                    }

                    var textVBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Pass };
                    var nameLabel = new FormattedTooltipLabel
                    {
                        Text = relicName,
                        CustomMinimumSize = new Vector2(110, 0),
                        ClipText = true,
                        SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                        Modulate = rarityColor,
                        TooltipText = fullTooltip
                    };
                    textVBox.AddChild(nameLabel);

                    string statusText = relic.ShowCounter ? $"Counter: {relic.DisplayAmount}" : (relic.StackCount > 1 ? $"x{relic.StackCount}" : relic.Rarity.ToString());
                    var subLabel = new Label
                    {
                        Text = statusText,
                        Modulate = new Color(0.7f, 0.75f, 0.85f, 0.85f),
                        MouseFilter = Control.MouseFilterEnum.Pass
                    };
                    textVBox.AddChild(subLabel);
                    row.AddChild(textVBox);

                    var rmBtn = new Button { Text = " Remove ", TooltipText = $"Remove {relicName}" };
                    string relTypeName = relic.GetType().Name;
                    rmBtn.Pressed += () => 
                    {
                        ModLogger.Verbose("ModSettingsDialog", $"Remove relic clicked for '{relTypeName}'");
                        RelicDirector.RemoveRelic(relTypeName);
                    };
                    row.AddChild(rmBtn);

                    _activeRelicsGrid.AddChild(panel);
                }
                UpdateEquippedRelicsButton();
            }
            ModLogger.Verbose("ModSettingsDialog", $"RefreshRealTimeRelicTabs: Rendered {playerRelics?.Count ?? 0} active player relics.");
        }

        Dictionary<string, int>? relicCountMap = null;
        if (playerRelics != null)
        {
            relicCountMap = new System.Collections.Generic.Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in playerRelics)
            {
                if (r != null)
                {
                    string tName = r.GetType().Name;
                    relicCountMap[tName] = relicCountMap.TryGetValue(tName, out int c) ? c + 1 : 1;
                }
            }
        }

        foreach (var entry in _availableRelicEntries)
        {
            if (entry.Label != null)
            {
                string baseTitle = !string.IsNullOrWhiteSpace(entry.DisplayName) ? entry.DisplayName : entry.Id;
                string newText;
                Color newModulate;
                if (relicCountMap != null && relicCountMap.TryGetValue(entry.Id, out int count) && count > 0)
                {
                    newText = $"{baseTitle} (x{count})";
                    newModulate = new Color(0.8f, 1f, 0.6f);
                }
                else
                {
                    newText = baseTitle;
                    newModulate = entry.DefaultColor;
                }
                if (entry.Label.Text != newText) entry.Label.Text = newText;
                if (entry.Label.Modulate != newModulate) entry.Label.Modulate = newModulate;
            }
        }
    }

    private void UpdateEquippedRelicsButton()
    {
        if (_removeSelectedRelicsBtn == null || !GodotObject.IsInstanceValid(_removeSelectedRelicsBtn)) return;
        int count = _selectedEquippedRelics.Count;
        _removeSelectedRelicsBtn.Text = $"Remove Selected ({count})";
        _removeSelectedRelicsBtn.Disabled = count == 0;
    }

    private void SetEquippedRelicsChecked(bool checkAll)
    {
        _selectedEquippedRelics.Clear();
        if (checkAll)
        {
            foreach (var r in _currentEquippedRelics)
            {
                if (r != null) _selectedEquippedRelics.Add(r);
            }
        }

        foreach (var kvp in _equippedRelicWidgets)
        {
            bool active = _selectedEquippedRelics.Contains(kvp.Key);
            if (kvp.Value.Check != null && GodotObject.IsInstanceValid(kvp.Value.Check))
            {
                kvp.Value.Check.SetPressedNoSignal(active);
            }
            kvp.Value.Style.BorderColor = active ? new Color(0.85f, 0.55f, 1f, 1f) : kvp.Value.DefaultBorder;
            kvp.Value.Style.BgColor = active ? new Color(0.18f, 0.14f, 0.28f, 0.98f) : new Color(0.14f, 0.13f, 0.22f, 0.95f);
        }
        UpdateEquippedRelicsButton();
    }

}
