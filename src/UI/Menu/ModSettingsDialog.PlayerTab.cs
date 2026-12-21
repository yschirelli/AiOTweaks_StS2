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
    private Control BuildPlayerTab()
    {
        var scroll = new ScrollContainer 
        { 
            Name = "Player", 
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, 
            SizeFlagsVertical = Control.SizeFlags.ExpandFill 
        };
        var rootVbox = new VBoxContainer 
        { 
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, 
            SizeFlagsVertical = Control.SizeFlags.ExpandFill 
        };
        rootVbox.AddThemeConstantOverride("separation", 14);
        scroll.AddChild(rootVbox);

        var selectedChar = GameHelper.GetSelectedCharacterModel();
        var activePlayer = GameHelper.GetActivePlayer();

        int defaultGold = activePlayer != null ? activePlayer.Gold : (selectedChar != null ? selectedChar.StartingGold : 99);
        int defaultMaxHp = (activePlayer?.Creature != null) ? (int)activePlayer.Creature.MaxHp : (selectedChar != null ? selectedChar.StartingHp : 80);
        int defaultCurrentHp = (activePlayer?.Creature != null) ? (int)activePlayer.Creature.CurrentHp : defaultMaxHp;

        var vitalsBox = new VBoxContainer();
        vitalsBox.AddThemeConstantOverride("separation", 10);

        var goldRow = new HBoxContainer();
        goldRow.AddThemeConstantOverride("separation", 8);
        goldRow.AddChild(new Label { Text = "Gold: ", CustomMinimumSize = new Vector2(140, 0) });
        _goldAmountSpin = new SpinBox { MinValue = 0, MaxValue = 99999, Step = 50, Value = Math.Max(0, defaultGold), CustomMinimumSize = new Vector2(120, 0) }.MakeNumericOnly();
        var addGoldBtn = new Button { Text = " Add ", CustomMinimumSize = new Vector2(110, 32) };
        addGoldBtn.Pressed += () => InventoryDirector.AddGold((int)_goldAmountSpin.Value);
        var setGoldBtn = new Button { Text = " Set ", CustomMinimumSize = new Vector2(130, 32) };
        setGoldBtn.Pressed += () => InventoryDirector.SetGold((int)_goldAmountSpin.Value);
        goldRow.AddChild(_goldAmountSpin);
        goldRow.AddChild(addGoldBtn);
        goldRow.AddChild(setGoldBtn);
        vitalsBox.AddChild(goldRow);

        var healRow = new HBoxContainer();
        healRow.AddThemeConstantOverride("separation", 8);
        healRow.AddChild(new Label { Text = "Heal: ", CustomMinimumSize = new Vector2(140, 0) });
        _currentHpAmountSpin = new SpinBox { MinValue = 1, MaxValue = 999, Step = 10, Value = defaultCurrentHp, CustomMinimumSize = new Vector2(120, 0) }.MakeNumericOnly();
        var healBtn = new Button { Text = " Heal ", CustomMinimumSize = new Vector2(110, 32) };
        healBtn.Pressed += () => InventoryDirector.Heal((int)_currentHpAmountSpin.Value);
        healRow.AddChild(_currentHpAmountSpin);
        healRow.AddChild(healBtn);
        vitalsBox.AddChild(healRow);

        var damageRow = new HBoxContainer();
        damageRow.AddThemeConstantOverride("separation", 8);
        damageRow.AddChild(new Label { Text = "Damage: ", CustomMinimumSize = new Vector2(140, 0) });
        _damageAmountSpin = new SpinBox { MinValue = 1, MaxValue = 999, Step = 5, Value = 5, CustomMinimumSize = new Vector2(120, 0) }.MakeNumericOnly();
        var damageBtn = new Button { Text = " Damage ", CustomMinimumSize = new Vector2(110, 32) };
        damageBtn.Pressed += () => InventoryDirector.DamagePlayer((int)_damageAmountSpin.Value);
        damageRow.AddChild(_damageAmountSpin);
        damageRow.AddChild(damageBtn);
        vitalsBox.AddChild(damageRow);

        var maxHpRow = new HBoxContainer();
        maxHpRow.AddThemeConstantOverride("separation", 8);
        maxHpRow.AddChild(new Label { Text = "Max HP: ", CustomMinimumSize = new Vector2(140, 0) });
        _maxHpAmountSpin = new SpinBox { MinValue = 1, MaxValue = 999, Step = 10, Value = defaultMaxHp, CustomMinimumSize = new Vector2(120, 0) }.MakeNumericOnly();
        var maxHpBtn = new Button { Text = " Set ", CustomMinimumSize = new Vector2(110, 32) };
        maxHpBtn.Pressed += () => InventoryDirector.SetMaxHp((int)_maxHpAmountSpin.Value);
        maxHpRow.AddChild(_maxHpAmountSpin);
        maxHpRow.AddChild(maxHpBtn);
        vitalsBox.AddChild(maxHpRow);

        var potionSlotRow = new HBoxContainer();
        potionSlotRow.AddThemeConstantOverride("separation", 8);
        potionSlotRow.AddChild(new Label { Text = "Potion Slots: ", CustomMinimumSize = new Vector2(140, 0) });
        _playerPotionSlotSpin = new SpinBox { MinValue = 1, MaxValue = 10, Step = 1, Value = PotionDirector.GetMaxPotionSlots(), CustomMinimumSize = new Vector2(120, 0), TooltipText = "Max potion slots (1–10)." }.MakeNumericOnly();
        _playerPotionSlotSpin.ValueChanged += val =>
        {
            if (_isLoadingSettings) return;
            PotionDirector.SetMaxPotionSlots((int)val);
            RefreshRealTimePotionTabs();
        };
        var clearPotionsBtn = new Button { Text = " Discard All ", CustomMinimumSize = new Vector2(160, 32) };
        clearPotionsBtn.Pressed += () => { PotionDirector.ClearAllPotions(); RefreshRealTimePotionTabs(); };
        potionSlotRow.AddChild(_playerPotionSlotSpin);
        potionSlotRow.AddChild(clearPotionsBtn);
        vitalsBox.AddChild(potionSlotRow);

        rootVbox.AddChild(CreateSectionCard("Gold & Vitals", vitalsBox, new Color(0.4f, 0.95f, 0.65f)));

        rootVbox.AddChild(CreateSectionCard("Build Loadouts", BuildLoadoutsSection(scroll), new Color(0.45f, 0.80f, 1.0f)));

        var eventCardBox = new VBoxContainer();
        eventCardBox.AddThemeConstantOverride("separation", 10);

        var shopRow = new HBoxContainer();
        shopRow.AddThemeConstantOverride("separation", 10);
        var openShopBtn = new Button
        {
            Text = "Open Shop",
            Icon = ModIcons.Get("shop", new Color(1f, 0.82f, 0.35f)),
            CustomMinimumSize = new Vector2(260, 36),
            TooltipText = "Open a randomized shop room."
        };
        openShopBtn.Pressed += () =>
        {
            if (GameHelper.OpenShopMenu())
            {
                CloseDialog();
            }
        };
        shopRow.AddChild(openShopBtn);

        var openRestBtn = new Button
        {
            Text = "Rest Site",
            Icon = ModIcons.Get("camp", new Color(1f, 0.62f, 0.35f)),
            CustomMinimumSize = new Vector2(150, 36),
            TooltipText = "Open a Rest Site room."
        };
        openRestBtn.Pressed += () =>
        {
            if (GameHelper.OpenRestSite())
            {
                CloseDialog();
            }
        };
        shopRow.AddChild(openRestBtn);

        var openTreasureBtn = new Button
        {
            Text = "Treasure",
            Icon = ModIcons.Get("chest", new Color(1f, 0.88f, 0.40f)),
            CustomMinimumSize = new Vector2(170, 36),
            TooltipText = "Open a Treasure room."
        };
        openTreasureBtn.Pressed += () =>
        {
            if (GameHelper.OpenTreasureRoom())
            {
                CloseDialog();
            }
        };
        shopRow.AddChild(openTreasureBtn);
        eventCardBox.AddChild(shopRow);
        
        var indicatorRow = new HBoxContainer();
        indicatorRow.AddThemeConstantOverride("separation", 8);
        indicatorRow.AddChild(new Label { Text = "Next Event: " });
        _eventOverrideLabel = new Label { Text = "None", Modulate = new Color(1f, 0.5f, 0.5f) };
        indicatorRow.AddChild(_eventOverrideLabel);
        
        var clearEventBtn = new Button { Text = " Clear " };
        clearEventBtn.Pressed += EventDirector.ClearForcedEvent;
        indicatorRow.AddChild(clearEventBtn);
        eventCardBox.AddChild(indicatorRow);

        EventDirector.OnForcedEventChanged += OnForcedEventChanged;

        var searchRow = new HBoxContainer();
        var searchInput = new LineEdit
        {
            PlaceholderText = "Search events...",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClearButtonEnabled = true
        };
        searchRow.AddChild(searchInput);
        eventCardBox.AddChild(searchRow);

        var eventScroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, 280),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        eventCardBox.AddChild(eventScroll);

        var grid = new GridContainer 
        { 
            Columns = 3, 
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 10);
        eventScroll.AddChild(grid);

        var allEvents = GameHelper.GetAllEventInfos();
        var eventEntries = new System.Collections.Generic.List<(GameHelper.EventInfo Info, Control Container)>();

        foreach (var info in allEvents)
        {
            string fullTooltip = GameHelper.GetEventFullTooltip(info);

            var panel = new FormattedTooltipPanel 
            { 
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                TooltipText = fullTooltip
            };
            var borderCol = info.IsAncient ? new Color(1f, 0.75f, 0.3f, 0.8f) : new Color(0.3f, 0.55f, 0.85f, 0.6f);
            var style = new StyleBoxFlat
            {
                BgColor = new Color(0.12f, 0.12f, 0.18f, 0.95f),
                BorderWidthBottom = 1,
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderColor = borderCol,
                CornerRadiusTopLeft = 6,
                CornerRadiusTopRight = 6,
                CornerRadiusBottomLeft = 6,
                CornerRadiusBottomRight = 6
            };
            panel.AddThemeStyleboxOverride("panel", style);

            var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Pass };
            margin.AddThemeConstantOverride("margin_top", 8);
            margin.AddThemeConstantOverride("margin_bottom", 8);
            margin.AddThemeConstantOverride("margin_left", 10);
            margin.AddThemeConstantOverride("margin_right", 10);
            panel.AddChild(margin);

            var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Pass };
            margin.AddChild(row);

            var infoVBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Pass };
            
            var badgeRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Pass };
            var badge = new Label
            {
                Text = info.IsAncient ? "[Ancient]" : "[Event]",
                Modulate = info.IsAncient ? new Color(1f, 0.8f, 0.35f) : new Color(0.4f, 0.85f, 1f),
                MouseFilter = Control.MouseFilterEnum.Pass
            };
            badgeRow.AddChild(badge);
            infoVBox.AddChild(badgeRow);

            var titleLbl = new FormattedTooltipLabel
            {
                Text = info.DisplayName,
                CustomMinimumSize = new Vector2(160, 0),
                ClipText = true,
                Modulate = info.IsAncient ? new Color(1f, 0.95f, 0.7f) : new Color(1f, 1f, 1f),
                TooltipText = fullTooltip
            };
            infoVBox.AddChild(titleLbl);

            var idLbl = new Label
            {
                Text = $"ID: {info.Id}",
                Modulate = new Color(0.6f, 0.65f, 0.75f, 0.7f),
                MouseFilter = Control.MouseFilterEnum.Pass
            };
            infoVBox.AddChild(idLbl);
            row.AddChild(infoVBox);

            var btnCol = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Pass };
            btnCol.AddThemeConstantOverride("separation", 4);

            var forceBtn = new Button 
            { 
                Text = " Force ", 
                TooltipText = $"Start {info.DisplayName} now",
                CustomMinimumSize = new Vector2(64, 28)
            };
            forceBtn.Pressed += () => EventDirector.ForceImmediateEvent(info.Id);
            btnCol.AddChild(forceBtn);

            var queueBtn = new Button
            {
                Text = " Queue ",
                TooltipText = $"Queue {info.DisplayName} as next event",
                CustomMinimumSize = new Vector2(64, 28)
            };
            queueBtn.Pressed += () => EventDirector.ForceNextEvent(info.Id);
            btnCol.AddChild(queueBtn);

            row.AddChild(btnCol);

            grid.AddChild(panel);
            eventEntries.Add((info, panel));
        }

        searchInput.TextChanged += query =>
        {
            string q = query.Trim();
            foreach (var (info, container) in eventEntries)
            {
                bool matches = string.IsNullOrEmpty(q) || 
                               info.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                               info.Id.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                               info.TypeName.Contains(q, StringComparison.OrdinalIgnoreCase);
                container.Visible = matches;
            }
        };

        string? currentForced = EventDirector.GetForcedEvent();
        if (!string.IsNullOrEmpty(currentForced))
        {
            var curInfo = allEvents.FirstOrDefault(e => e.Id.Equals(currentForced, StringComparison.OrdinalIgnoreCase));
            _eventOverrideLabel.Text = curInfo != null ? $"{curInfo.DisplayName} [{curInfo.Id}]" : currentForced;
        }
        else
        {
            _eventOverrideLabel.Text = "None";
        }

        rootVbox.AddChild(CreateSectionCard("Rooms & Events", eventCardBox, new Color(1f, 0.88f, 0.4f)));

        rootVbox.AddChild(CreateSectionCard("Encounters & Bosses", BuildEncounterSpawnerSection(), new Color(1f, 0.5f, 0.4f)));

        return scroll;
    }

    private OptionButton? _loadoutOptionButton;
    private LineEdit? _loadoutNameInput;
    private Button? _loadLoadoutBtn;
    private Button? _copyLoadoutCodeBtn;
    private Button? _deleteLoadoutBtn;
    private Label? _loadoutStatusLabel;

    private Control BuildLoadoutsSection(Node ownerNode)
    {
        var box = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", 8);

        var savedRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        savedRow.AddThemeConstantOverride("separation", 8);
        savedRow.AddChild(new Label { Text = "Saved loadout:", CustomMinimumSize = new Vector2(120, 0) });

        _loadoutOptionButton = new OptionButton
        {
            CustomMinimumSize = new Vector2(200, 30),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            TooltipText = "Select a saved build loadout"
        };
        savedRow.AddChild(_loadoutOptionButton);

        _loadLoadoutBtn = new Button
        {
            Text = "Load",
            Icon = ModIcons.Get("load", new Color(0.40f, 0.88f, 1f)),
            CustomMinimumSize = new Vector2(92, 30),
            TooltipText = "Apply the selected loadout to your active run"
        };
        _loadLoadoutBtn.Pressed += () =>
        {
            string selected = GetSelectedLoadoutName();
            if (string.IsNullOrEmpty(selected)) return;
            var loadout = LoadoutStore.Get(ConfigManager.GetLoadoutsFilePath(), selected, ModLogger.Error);
            if (loadout == null)
            {
                SetLoadoutStatus($"Could not load '{selected}'.", new Color(1f, 0.45f, 0.45f));
                return;
            }
            ShowLoadLoadoutModal(loadout);
        };
        savedRow.AddChild(_loadLoadoutBtn);

        _copyLoadoutCodeBtn = new Button
        {
            Text = "Copy Code",
            Icon = ModIcons.Get("copy", new Color(0.55f, 0.85f, 1f)),
            CustomMinimumSize = new Vector2(118, 30),
            TooltipText = "Encode this loadout and copy its shareable AIOT1 code to the clipboard"
        };
        _copyLoadoutCodeBtn.Pressed += () =>
        {
            string selected = GetSelectedLoadoutName();
            if (string.IsNullOrEmpty(selected)) return;
            var loadout = LoadoutStore.Get(ConfigManager.GetLoadoutsFilePath(), selected, ModLogger.Error);
            if (loadout == null)
            {
                SetLoadoutStatus($"Could not load '{selected}'.", new Color(1f, 0.45f, 0.45f));
                return;
            }
            try
            {
                string code = LoadoutCodec.Encode(loadout);
                DisplayServer.ClipboardSet(code);
                SetLoadoutStatus($"Copied code for '{selected}' ({code.Length} chars).", new Color(0.45f, 0.95f, 0.65f));
            }
            catch (Exception ex)
            {
                ModLogger.Error($"Failed to encode loadout '{selected}'", ex);
                SetLoadoutStatus($"Failed to encode '{selected}'.", new Color(1f, 0.45f, 0.45f));
            }
        };
        savedRow.AddChild(_copyLoadoutCodeBtn);

        _deleteLoadoutBtn = new Button
        {
            Text = "Delete",
            Icon = ModIcons.Get("delete", new Color(1f, 0.45f, 0.45f)),
            CustomMinimumSize = new Vector2(92, 30),
            TooltipText = "Delete the currently selected build loadout"
        };
        _deleteLoadoutBtn.Pressed += () =>
        {
            string selected = GetSelectedLoadoutName();
            if (string.IsNullOrEmpty(selected)) return;
            ShowConfirmModal(
                "Delete Loadout",
                $"Permanently delete loadout '{selected}'?",
                () =>
                {
                    if (LoadoutStore.Delete(ConfigManager.GetLoadoutsFilePath(), selected, ModLogger.Error))
                    {
                        RefreshLoadoutsDropdown();
                        SetLoadoutStatus($"Deleted loadout '{selected}'.", new Color(1f, 0.80f, 0.35f));
                    }
                    else
                    {
                        SetLoadoutStatus($"Failed to delete '{selected}'.", new Color(1f, 0.45f, 0.45f));
                    }
                },
                confirmText: "Delete",
                isDestructive: true);
        };
        savedRow.AddChild(_deleteLoadoutBtn);
        box.AddChild(savedRow);

        var saveRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        saveRow.AddThemeConstantOverride("separation", 8);
        saveRow.AddChild(new Label { Text = "Save build as:", CustomMinimumSize = new Vector2(120, 0) });

        _loadoutNameInput = new LineEdit
        {
            PlaceholderText = "Loadout name...",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClearButtonEnabled = true
        };
        saveRow.AddChild(_loadoutNameInput);

        var saveBtn = new Button
        {
            Text = "Save",
            Icon = ModIcons.Get("save", new Color(0.45f, 0.95f, 0.65f)),
            CustomMinimumSize = new Vector2(92, 30),
            TooltipText = "Save your current active run's deck, relics, potions, gold, and vitals"
        };
        saveBtn.Pressed += () =>
        {
            string name = _loadoutNameInput?.Text?.Trim() ?? "";
            if (string.IsNullOrEmpty(name))
            {
                SetLoadoutStatus("Enter a loadout name first.", new Color(1f, 0.65f, 0.35f));
                return;
            }

            var captured = LoadoutDirector.CaptureCurrentBuild(name);
            if (captured == null)
            {
                SetLoadoutStatus("Start an active run before saving a loadout.", new Color(1f, 0.45f, 0.45f));
                return;
            }

            void CommitSave()
            {
                if (LoadoutStore.Save(ConfigManager.GetLoadoutsFilePath(), name, captured, ModLogger.Error))
                {
                    RefreshLoadoutsDropdown(name);
                    if (_loadoutNameInput != null && GodotObject.IsInstanceValid(_loadoutNameInput))
                    {
                        _loadoutNameInput.Text = "";
                    }
                    SetLoadoutStatus($"Saved '{name}' ({LoadoutDirector.FormatLoadoutSummary(captured)}).", new Color(0.45f, 0.95f, 0.65f));
                }
                else
                {
                    SetLoadoutStatus($"Failed to save '{name}'. Check logs.", new Color(1f, 0.45f, 0.45f));
                }
            }

            if (LoadoutStore.Exists(ConfigManager.GetLoadoutsFilePath(), name, ModLogger.Error))
            {
                ShowConfirmModal(
                    "Overwrite Loadout",
                    $"A loadout named '{name}' already exists. Overwrite it with your current build?",
                    CommitSave,
                    confirmText: "Overwrite",
                    isDestructive: true);
            }
            else
            {
                CommitSave();
            }
        };
        saveRow.AddChild(saveBtn);

        var importBtn = new Button
        {
            Text = "Import Code",
            Icon = ModIcons.Get("add", new Color(0.55f, 0.85f, 1f)),
            CustomMinimumSize = new Vector2(126, 30),
            TooltipText = "Paste an AIOT1 share code to preview, apply, or save"
        };
        importBtn.Pressed += ShowImportLoadoutModal;
        saveRow.AddChild(importBtn);
        box.AddChild(saveRow);

        _loadoutStatusLabel = new Label
        {
            Text = "",
            ClipText = true,
            Modulate = new Color(0.75f, 0.82f, 0.92f)
        };
        box.AddChild(_loadoutStatusLabel);

        LoadoutDirector.OnLoadoutApplied -= OnLoadoutAppliedRefresh;
        LoadoutDirector.OnLoadoutApplied += OnLoadoutAppliedRefresh;
        ownerNode.TreeExiting += () => LoadoutDirector.OnLoadoutApplied -= OnLoadoutAppliedRefresh;

        RefreshLoadoutsDropdown();
        return box;
    }

    private void OnLoadoutAppliedRefresh()
    {
        if (!GodotObject.IsInstanceValid(this)) return;
        Callable.From(() =>
        {
            if (!_isUiBuilt || !GodotObject.IsInstanceValid(this)) return;
            var player = GameHelper.GetActivePlayer();
            if (player != null)
            {
                if (_goldAmountSpin != null && GodotObject.IsInstanceValid(_goldAmountSpin))
                    _goldAmountSpin.SetValueNoSignal(Math.Max(0, player.Gold));
                if (player.Creature != null)
                {
                    if (_maxHpAmountSpin != null && GodotObject.IsInstanceValid(_maxHpAmountSpin))
                        _maxHpAmountSpin.SetValueNoSignal(player.Creature.MaxHp);
                    if (_currentHpAmountSpin != null && GodotObject.IsInstanceValid(_currentHpAmountSpin))
                        _currentHpAmountSpin.SetValueNoSignal(player.Creature.CurrentHp);
                }
                if (_playerPotionSlotSpin != null && GodotObject.IsInstanceValid(_playerPotionSlotSpin))
                    _playerPotionSlotSpin.SetValueNoSignal(PotionDirector.GetMaxPotionSlots());
            }

            try { RefreshRealTimeRelicTabs(); } catch { }
            try { RefreshRealTimeCardTabs(); } catch { }
            try { RefreshRealTimePotionTabs(); } catch { }
        }).CallDeferred();
    }

    private void SetLoadoutStatus(string text, Color color)
    {
        if (_loadoutStatusLabel != null && GodotObject.IsInstanceValid(_loadoutStatusLabel))
        {
            _loadoutStatusLabel.Text = text;
            _loadoutStatusLabel.Modulate = color;
        }
    }

    private string GetSelectedLoadoutName()
    {
        if (_loadoutOptionButton == null || !GodotObject.IsInstanceValid(_loadoutOptionButton)) return "";
        int idx = _loadoutOptionButton.Selected;
        if (idx < 0 || idx >= _loadoutOptionButton.ItemCount) return "";
        string? meta = _loadoutOptionButton.GetItemMetadata(idx).AsString();
        return meta ?? "";
    }

    private void RefreshLoadoutsDropdown(string? selectName = null)
    {
        if (_loadoutOptionButton == null || !GodotObject.IsInstanceValid(_loadoutOptionButton)) return;

        string prevSelection = string.IsNullOrWhiteSpace(selectName) ? GetSelectedLoadoutName() : selectName.Trim();
        _loadoutOptionButton.Clear();

        var names = LoadoutStore.List(ConfigManager.GetLoadoutsFilePath(), ModLogger.Error);
        if (names.Count == 0)
        {
            _loadoutOptionButton.AddItem("(No saved loadouts)", 0);
            _loadoutOptionButton.SetItemMetadata(0, "");
            _loadoutOptionButton.Select(0);
            _loadoutOptionButton.Disabled = true;
            if (_loadLoadoutBtn != null) _loadLoadoutBtn.Disabled = true;
            if (_copyLoadoutCodeBtn != null) _copyLoadoutCodeBtn.Disabled = true;
            if (_deleteLoadoutBtn != null) _deleteLoadoutBtn.Disabled = true;
            return;
        }

        _loadoutOptionButton.Disabled = false;
        if (_loadLoadoutBtn != null) _loadLoadoutBtn.Disabled = false;
        if (_copyLoadoutCodeBtn != null) _copyLoadoutCodeBtn.Disabled = false;
        if (_deleteLoadoutBtn != null) _deleteLoadoutBtn.Disabled = false;

        int selectedIdx = 0;
        for (int i = 0; i < names.Count; i++)
        {
            _loadoutOptionButton.AddItem(names[i], i);
            _loadoutOptionButton.SetItemMetadata(i, names[i]);
            if (!string.IsNullOrEmpty(prevSelection) && names[i].Equals(prevSelection, StringComparison.OrdinalIgnoreCase))
            {
                selectedIdx = i;
            }
        }
        _loadoutOptionButton.Select(selectedIdx);
    }

    private Control OpenCustomFooterModal(
        string title,
        Color accentColor,
        Vector2 panelSize,
        Control bodyContent,
        IReadOnlyList<(string Text, Color Bg, Color Hover, Color Border, Action OnClick, Button?[]? Capture)> buttons,
        Texture2D? headerIcon = null)
    {
        CloseActiveModal();

        var overlay = new ColorRect
        {
            Name = "ModalOverlay",
            Color = new Color(0f, 0f, 0f, 0.58f),
            Theme = _dialogPanel?.Theme ?? CreateModTheme(),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        overlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        overlay.GuiInput += @event =>
        {
            if (@event is InputEventMouseButton mouse && mouse.Pressed && mouse.ButtonIndex == MouseButton.Left)
            {
                CloseActiveModal();
            }
        };

        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Pass };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        overlay.AddChild(center);

        var panel = new PanelContainer
        {
            CustomMinimumSize = panelSize,
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.06f, 0.07f, 0.11f, 0.98f),
            BorderColor = new Color(accentColor.R, accentColor.G, accentColor.B, 0.85f),
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            BorderWidthTop = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            CornerRadiusBottomLeft = 8,
            CornerRadiusBottomRight = 8,
            ContentMarginLeft = 14,
            ContentMarginRight = 14,
            ContentMarginTop = 12,
            ContentMarginBottom = 12,
            ShadowColor = new Color(0f, 0f, 0f, 0.75f),
            ShadowSize = 14
        });
        center.AddChild(panel);

        var rootVbox = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        rootVbox.AddThemeConstantOverride("separation", 10);
        panel.AddChild(rootVbox);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 8);
        if (headerIcon != null)
        {
            header.AddChild(new TextureRect
            {
                Texture = headerIcon,
                CustomMinimumSize = new Vector2(20, 20),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
            });
        }
        header.AddChild(new Label
        {
            Text = title,
            Modulate = accentColor,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        });
        var closeBtn = new Button
        {
            Text = " X ",
            CustomMinimumSize = new Vector2(28, 24),
            TooltipText = "Close (Esc)"
        };
        closeBtn.Pressed += CloseActiveModal;
        header.AddChild(closeBtn);
        rootVbox.AddChild(header);
        rootVbox.AddChild(new HSeparator());

        bodyContent.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        bodyContent.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        rootVbox.AddChild(bodyContent);
        rootVbox.AddChild(new HSeparator());

        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", 8);
        footer.AddSpacer(false);

        static StyleBoxFlat MakeBtnBox(Color bg, Color border) => new()
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            BorderWidthTop = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomLeft = 4,
            CornerRadiusBottomRight = 4,
            ContentMarginLeft = 12,
            ContentMarginRight = 12,
            ContentMarginTop = 5,
            ContentMarginBottom = 5
        };

        var cancelBtn = new Button { Text = " Cancel ", CustomMinimumSize = new Vector2(84, 30) };
        cancelBtn.Pressed += CloseActiveModal;
        footer.AddChild(cancelBtn);

        foreach (var spec in buttons)
        {
            var btn = new Button
            {
                Text = $" {spec.Text} ",
                CustomMinimumSize = new Vector2(118, 30)
            };
            btn.AddThemeStyleboxOverride("normal", MakeBtnBox(spec.Bg, spec.Border));
            btn.AddThemeStyleboxOverride("hover", MakeBtnBox(spec.Hover, Colors.White));
            btn.AddThemeStyleboxOverride("pressed", MakeBtnBox(spec.Bg.Darkened(0.2f), spec.Border));
            btn.Pressed += spec.OnClick;
            if (spec.Capture != null && spec.Capture.Length > 0)
            {
                spec.Capture[0] = btn;
            }
            footer.AddChild(btn);
        }

        rootVbox.AddChild(footer);
        AddChild(overlay);
        _activeModalOverlay = overlay;

        if (Engine.TimeScale > 0.05)
        {
            panel.Modulate = new Color(1f, 1f, 1f, 0f);
            var tween = panel.CreateTween();
            tween.SetSpeedScale(1f / Math.Clamp((float)Engine.TimeScale, 0.1f, 10f));
            tween.TweenProperty(panel, "modulate:a", 1f, 0.10f)
                .SetTrans(Tween.TransitionType.Quad)
                .SetEase(Tween.EaseType.Out);
        }

        return overlay;
    }

    private static (Control Container, CheckBox DeckCheck, CheckBox RelicsCheck, CheckBox PotionsCheck, CheckBox VitalsCheck) BuildLoadoutApplyCheckboxes()
    {
        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 20);
        grid.AddThemeConstantOverride("v_separation", 6);

        var deckCheck = new CheckBox { Text = "Deck", ButtonPressed = true };
        var relicsCheck = new CheckBox { Text = "Relics", ButtonPressed = true };
        var potionsCheck = new CheckBox { Text = "Potions", ButtonPressed = true };
        var vitalsCheck = new CheckBox { Text = "Vitals & Gold", ButtonPressed = true };

        grid.AddChild(deckCheck);
        grid.AddChild(relicsCheck);
        grid.AddChild(potionsCheck);
        grid.AddChild(vitalsCheck);
        return (grid, deckCheck, relicsCheck, potionsCheck, vitalsCheck);
    }

    private void ShowLoadLoadoutModal(BuildLoadout loadout)
    {
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 10);

        body.AddChild(new Label
        {
            Text = LoadoutDirector.FormatLoadoutSummary(loadout),
            Modulate = new Color(0.75f, 0.90f, 1.0f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });

        var (checksGrid, deckCheck, relicsCheck, potionsCheck, vitalsCheck) = BuildLoadoutApplyCheckboxes();
        body.AddChild(checksGrid);

        void ApplyWith(bool replaceExisting)
        {
            if (GameHelper.GetActivePlayer() == null)
            {
                SetLoadoutStatus("Start an active run before applying a loadout.", new Color(1f, 0.45f, 0.45f));
                CloseActiveModal();
                return;
            }
            var options = new LoadoutApplyOptions
            {
                ReplaceExisting = replaceExisting,
                ApplyDeck = deckCheck.ButtonPressed,
                ApplyRelics = relicsCheck.ButtonPressed,
                ApplyPotions = potionsCheck.ButtonPressed,
                ApplyVitalsAndGold = vitalsCheck.ButtonPressed
            };
            LoadoutDirector.ApplyLoadout(loadout, options);
            SetLoadoutStatus($"Applying '{loadout.Name}' ({(replaceExisting ? "replace" : "append")})...", new Color(0.45f, 0.85f, 1f));
            CloseActiveModal();
        }

        OpenCustomFooterModal(
            $"Load Build: {loadout.Name}",
            new Color(0.45f, 0.80f, 1.0f),
            new Vector2(460, 225),
            body,
            new (string, Color, Color, Color, Action, Button?[]?)[]
            {
                ("Append to Build", new Color(0.14f, 0.24f, 0.34f, 0.98f), new Color(0.20f, 0.34f, 0.48f, 1f), new Color(0.45f, 0.80f, 1f, 0.9f), () => ApplyWith(false), null),
                ("Replace Build", new Color(0.32f, 0.14f, 0.14f, 0.98f), new Color(0.46f, 0.19f, 0.19f, 1f), new Color(1f, 0.50f, 0.45f, 0.9f), () => ApplyWith(true), null)
            },
            headerIcon: ModIcons.Get("load", new Color(0.45f, 0.80f, 1.0f)));
    }

    private void ShowImportLoadoutModal()
    {
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 10);

        body.AddChild(new Label
        {
            Text = "Paste a shareable AIOT1:... loadout code below:",
            Modulate = new Color(0.85f, 0.90f, 0.98f)
        });

        var codeEdit = new TextEdit
        {
            PlaceholderText = "AIOT1:...",
            WrapMode = TextEdit.LineWrappingMode.Boundary,
            CustomMinimumSize = new Vector2(490, 96),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        body.AddChild(codeEdit);

        var previewLabel = new Label
        {
            Text = "Waiting for loadout code...",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Modulate = new Color(0.65f, 0.72f, 0.82f)
        };
        body.AddChild(previewLabel);

        var (checksGrid, deckCheck, relicsCheck, potionsCheck, vitalsCheck) = BuildLoadoutApplyCheckboxes();
        body.AddChild(checksGrid);

        BuildLoadout? decoded = null;
        Button?[] replaceBtnRef = new Button?[1];
        Button?[] appendBtnRef = new Button?[1];
        Button?[] saveBtnRef = new Button?[1];

        void UpdatePreview()
        {
            string raw = codeEdit.Text ?? "";
            if (string.IsNullOrWhiteSpace(raw))
            {
                decoded = null;
                previewLabel.Text = "Waiting for loadout code...";
                previewLabel.Modulate = new Color(0.65f, 0.72f, 0.82f);
            }
            else if (LoadoutCodec.TryDecode(raw, out var parsed, out string err) && parsed != null)
            {
                decoded = parsed;
                string namePrefix = string.IsNullOrWhiteSpace(parsed.Name) ? "" : $"{parsed.Name} — ";
                previewLabel.Text = $"{namePrefix}{LoadoutDirector.FormatLoadoutSummary(parsed)}";
                previewLabel.Modulate = new Color(0.45f, 0.95f, 0.65f);
            }
            else
            {
                decoded = null;
                previewLabel.Text = err;
                previewLabel.Modulate = new Color(1f, 0.45f, 0.45f);
            }

            bool valid = decoded != null;
            if (replaceBtnRef[0] != null && GodotObject.IsInstanceValid(replaceBtnRef[0])) replaceBtnRef[0]!.Disabled = !valid;
            if (appendBtnRef[0] != null && GodotObject.IsInstanceValid(appendBtnRef[0])) appendBtnRef[0]!.Disabled = !valid;
            if (saveBtnRef[0] != null && GodotObject.IsInstanceValid(saveBtnRef[0])) saveBtnRef[0]!.Disabled = !valid;
        }

        codeEdit.TextChanged += UpdatePreview;

        void ApplyDecoded(bool replaceExisting)
        {
            if (decoded == null) return;
            if (GameHelper.GetActivePlayer() == null)
            {
                SetLoadoutStatus("Start an active run before applying a loadout.", new Color(1f, 0.45f, 0.45f));
                CloseActiveModal();
                return;
            }
            var options = new LoadoutApplyOptions
            {
                ReplaceExisting = replaceExisting,
                ApplyDeck = deckCheck.ButtonPressed,
                ApplyRelics = relicsCheck.ButtonPressed,
                ApplyPotions = potionsCheck.ButtonPressed,
                ApplyVitalsAndGold = vitalsCheck.ButtonPressed
            };
            LoadoutDirector.ApplyLoadout(decoded, options);
            SetLoadoutStatus($"Applying '{decoded.Name}' ({(replaceExisting ? "replace" : "append")})...", new Color(0.45f, 0.85f, 1f));
            CloseActiveModal();
        }

        void SaveDecoded()
        {
            if (decoded == null) return;
            string saveName = string.IsNullOrWhiteSpace(decoded.Name) ? "Imported Loadout" : decoded.Name.Trim();
            var toSave = decoded.Clone();
            toSave.Name = saveName;

            void DoSave()
            {
                if (LoadoutStore.Save(ConfigManager.GetLoadoutsFilePath(), saveName, toSave, ModLogger.Error))
                {
                    RefreshLoadoutsDropdown(saveName);
                    SetLoadoutStatus($"Saved imported loadout '{saveName}'.", new Color(0.45f, 0.95f, 0.65f));
                }
                else
                {
                    SetLoadoutStatus($"Failed to save '{saveName}'. Check logs.", new Color(1f, 0.45f, 0.45f));
                }
            }

            if (LoadoutStore.Exists(ConfigManager.GetLoadoutsFilePath(), saveName, ModLogger.Error))
            {
                ShowConfirmModal(
                    "Overwrite Loadout",
                    $"A loadout named '{saveName}' already exists. Overwrite it?",
                    DoSave,
                    confirmText: "Overwrite",
                    isDestructive: true);
            }
            else
            {
                DoSave();
                CloseActiveModal();
            }
        }

        OpenCustomFooterModal(
            "Import Loadout Code",
            new Color(0.55f, 0.85f, 1f),
            new Vector2(560, 320),
            body,
            new (string, Color, Color, Color, Action, Button?[]?)[]
            {
                ("Save to Loadouts", new Color(0.12f, 0.28f, 0.22f, 0.98f), new Color(0.17f, 0.40f, 0.30f, 1f), new Color(0.45f, 0.95f, 0.65f, 0.9f), SaveDecoded, saveBtnRef),
                ("Append to Build", new Color(0.14f, 0.24f, 0.34f, 0.98f), new Color(0.20f, 0.34f, 0.48f, 1f), new Color(0.45f, 0.80f, 1f, 0.9f), () => ApplyDecoded(false), appendBtnRef),
                ("Replace Build", new Color(0.32f, 0.14f, 0.14f, 0.98f), new Color(0.46f, 0.19f, 0.19f, 1f), new Color(1f, 0.50f, 0.45f, 0.9f), () => ApplyDecoded(true), replaceBtnRef)
            },
            headerIcon: ModIcons.Get("add", new Color(0.55f, 0.85f, 1f)));

        UpdatePreview();
    }

    private Control BuildEncounterSpawnerSection()
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);

        var filterRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        filterRow.AddThemeConstantOverride("separation", 8);

        var searchInput = new LineEdit
        {
            PlaceholderText = "Search encounters...",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClearButtonEnabled = true
        };
        filterRow.AddChild(searchInput);

        var roomTypeOption = new OptionButton { CustomMinimumSize = new Vector2(150, 0) };
        roomTypeOption.AddItem("All Types", 0);
        roomTypeOption.SetItemMetadata(0, "");

        var allEncounters = GameHelper.GetAllEncounterInfos();
        var distinctTypes = allEncounters
            .Select(e => e.RoomType)
            .Distinct()
            .OrderBy(t => t == MegaCrit.Sts2.Core.Rooms.RoomType.Monster ? 0 :
                         t == MegaCrit.Sts2.Core.Rooms.RoomType.Elite ? 1 :
                         t == MegaCrit.Sts2.Core.Rooms.RoomType.Boss ? 2 : 3)
            .ThenBy(t => t.ToString())
            .ToList();

        for (int i = 0; i < distinctTypes.Count; i++)
        {
            var rt = distinctTypes[i];
            roomTypeOption.AddItem(rt.ToString(), i + 1);
            roomTypeOption.SetItemMetadata(i + 1, rt.ToString());
        }
        filterRow.AddChild(roomTypeOption);
        box.AddChild(filterRow);

        var encounterScroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, 280),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        box.AddChild(encounterScroll);

        var grid = new GridContainer
        {
            Columns = 3,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 10);
        encounterScroll.AddChild(grid);

        var encounterEntries = new List<(GameHelper.EncounterInfo Info, Control Container)>();

        foreach (var info in allEncounters)
        {
            bool isBoss = info.RoomType == MegaCrit.Sts2.Core.Rooms.RoomType.Boss;
            bool isElite = info.RoomType == MegaCrit.Sts2.Core.Rooms.RoomType.Elite;

            Color accent = isBoss
                ? new Color(1f, 0.45f, 0.35f)
                : isElite
                    ? new Color(0.85f, 0.55f, 1f)
                    : new Color(0.45f, 0.85f, 1f);

            var panel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            var style = new StyleBoxFlat
            {
                BgColor = new Color(0.12f, 0.12f, 0.18f, 0.95f),
                BorderWidthBottom = 1,
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderColor = accent * 0.7f,
                CornerRadiusTopLeft = 6,
                CornerRadiusTopRight = 6,
                CornerRadiusBottomLeft = 6,
                CornerRadiusBottomRight = 6
            };
            panel.AddThemeStyleboxOverride("panel", style);

            var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Pass };
            margin.AddThemeConstantOverride("margin_top", 8);
            margin.AddThemeConstantOverride("margin_bottom", 8);
            margin.AddThemeConstantOverride("margin_left", 10);
            margin.AddThemeConstantOverride("margin_right", 10);
            panel.AddChild(margin);

            var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
            margin.AddChild(row);

            var infoVBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            string weakSuffix = info.IsWeak ? " (Weak)" : "";
            infoVBox.AddChild(new Label
            {
                Text = $"[{info.RoomType}{weakSuffix}]",
                Modulate = accent
            });

            infoVBox.AddChild(new Label
            {
                Text = info.DisplayName,
                CustomMinimumSize = new Vector2(150, 0),
                ClipText = true,
                TooltipText = $"{info.DisplayName} [{info.Id}]"
            });

            infoVBox.AddChild(new Label
            {
                Text = $"ID: {info.Id}",
                Modulate = new Color(0.6f, 0.65f, 0.75f, 0.75f),
                ClipText = true
            });
            row.AddChild(infoVBox);

            var btnCol = new VBoxContainer();
            btnCol.AddThemeConstantOverride("separation", 4);

            string capturedId = info.Id;
            var fightBtn = new Button
            {
                Text = " Fight ",
                TooltipText = $"Start {info.DisplayName}",
                CustomMinimumSize = new Vector2(96, 28)
            };
            fightBtn.Pressed += () =>
            {
                if (GameHelper.StartEncounter(capturedId))
                {
                    CloseDialog();
                }
            };
            btnCol.AddChild(fightBtn);

            if (isBoss)
            {
                var setBossBtn = new Button
                {
                    Text = " Set Boss ",
                    TooltipText = $"Set act boss to {info.DisplayName}",
                    CustomMinimumSize = new Vector2(96, 28)
                };
                setBossBtn.Pressed += () => GameHelper.SetActBoss(capturedId);
                btnCol.AddChild(setBossBtn);
            }

            row.AddChild(btnCol);
            grid.AddChild(panel);
            encounterEntries.Add((info, panel));
        }

        void ApplyFilter()
        {
            string q = searchInput.Text.Trim();
            string selectedType = roomTypeOption.Selected >= 0
                ? roomTypeOption.GetItemMetadata(roomTypeOption.Selected).AsString()
                : "";

            foreach (var (info, container) in encounterEntries)
            {
                bool matchesQuery = string.IsNullOrEmpty(q) ||
                    info.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    info.Id.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    info.TypeName.Contains(q, StringComparison.OrdinalIgnoreCase);

                bool matchesType = string.IsNullOrEmpty(selectedType) ||
                    info.RoomType.ToString().Equals(selectedType, StringComparison.OrdinalIgnoreCase);

                container.Visible = matchesQuery && matchesType;
            }
        }

        searchInput.TextChanged += _ => ApplyFilter();
        roomTypeOption.ItemSelected += _ => ApplyFilter();

        return box;
    }

}
