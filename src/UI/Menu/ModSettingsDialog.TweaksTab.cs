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
using AIOTweaks.UI.Overlay;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace AIOTweaks.UI.Menu;

public partial class ModSettingsDialog : CanvasLayer
{
    private Control BuildTweaksTab()
    {
        var scroll = new ScrollContainer 
        { 
            Name = "Tweaks",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        var rootVbox = new VBoxContainer 
        { 
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        rootVbox.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(rootVbox);

        _tweaksRunLockNoticeContainer = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Visible = false
        };
        var bannerStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.2f, 0.08f, 0.08f, 0.95f),
            BorderColor = new Color(0.9f, 0.35f, 0.25f, 0.9f),
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            BorderWidthTop = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            ContentMarginLeft = 14,
            ContentMarginRight = 14,
            ContentMarginTop = 10,
            ContentMarginBottom = 10
        };
        _tweaksRunLockNoticeContainer.AddThemeStyleboxOverride("panel", bannerStyle);

        _tweaksRunLockNoticeLabel = new Label
        {
            Text = "Pre-run settings are locked during an active run.",
            Modulate = new Color(1f, 0.7f, 0.6f)
        };
        _tweaksRunLockNoticeContainer.AddChild(_tweaksRunLockNoticeLabel);
        rootVbox.AddChild(_tweaksRunLockNoticeContainer);

        _customRunStatusPill = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        _customRunStatusStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.07f, 0.18f, 0.11f, 0.95f),
            BorderColor = new Color(0.30f, 0.82f, 0.48f, 0.90f),
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            BorderWidthTop = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            ContentMarginLeft = 14,
            ContentMarginRight = 14,
            ContentMarginTop = 8,
            ContentMarginBottom = 8
        };
        _customRunStatusPill.AddThemeStyleboxOverride("panel", _customRunStatusStyle);

        var statusRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        statusRow.AddThemeConstantOverride("separation", 10);

        _customRunStatusLabel = new Label
        {
            Text = "Standard Run — Achievements Enabled",
            Modulate = new Color(0.62f, 0.96f, 0.72f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Pass
        };
        statusRow.AddChild(_customRunStatusLabel);

        _revertToStandardBtn = new Button
        {
            Text = "Revert to Standard",
            Icon = ModIcons.Get("reset", new Color(1f, 0.75f, 0.30f)),
            CustomMinimumSize = new Vector2(150, 28),
            TooltipText = "Reset all custom-run tweaks back to standard defaults (preserves hotkeys, Mini-HUD, Favorites, and Game Speed).",
            Visible = false,
            Disabled = true
        };
        _revertToStandardBtn.Pressed += RevertToStandardTweaks;
        statusRow.AddChild(_revertToStandardBtn);

        _customRunStatusPill.AddChild(statusRow);
        rootVbox.AddChild(_customRunStatusPill);
        UpdateCustomRunStatusPill();

        var presetsVBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        presetsVBox.AddThemeConstantOverride("separation", 8);

        var savedRow = new HBoxContainer();
        savedRow.AddThemeConstantOverride("separation", 8);
        savedRow.AddChild(new Label { Text = "Selected preset:", CustomMinimumSize = new Vector2(120, 0) });

        _presetOptionButton = new OptionButton
        {
            CustomMinimumSize = new Vector2(220, 30),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            TooltipText = "Select a saved preset to load or delete"
        };
        savedRow.AddChild(_presetOptionButton);

        _loadPresetBtn = new Button
        {
            Text = "Load",
            Icon = ModIcons.Get("load", new Color(0.40f, 0.88f, 1f)),
            CustomMinimumSize = new Vector2(96, 30),
            TooltipText = "Load the selected preset into Tweaks & Combat Sandbox (hotkeys stay unchanged)"
        };
        _loadPresetBtn.Pressed += () =>
        {
            string selected = GetSelectedPresetName();
            if (string.IsNullOrEmpty(selected)) return;
            if (_activeAssignButton != null) CancelHotkeyAssignment();

            if (ConfigManager.LoadPreset(selected))
            {
                int prevEnergy = RunTweaksSaveManager.ActiveSnapshot?.PreRunTweaks?.MaxEnergy ?? 3;
                bool freeNav = ConfigManager.Current.PreRunTweaks.FreeMapNavigation;
                RunTweaksSaveManager.SetFreeMapNavigation(freeNav);
                FreeMapNavigationHooks.RefreshMapNavigationState(freeNav);

                // Sync ActiveSnapshot BEFORE LoadSettingsValues() so live sliders don't read stale snapshot state
                SyncLiveTweaksToActiveSnapshot(ConfigManager.Current.PreRunTweaks);
                LoadSettingsValues();
                RefreshPresetsDropdown(selected);
                UpdateCustomRunStatusPill();
                RefreshAllFavoritesVisuals();
                try
                {
                    int newEnergy = ConfigManager.Current.PreRunTweaks.MaxEnergy;
                    if (newEnergy != prevEnergy || newEnergy != 3)
                    {
                        GameHelper.SetPlayerMaxEnergy(newEnergy);
                    }
                    GameHelper.RescaleActiveMonstersHp();
                    GameHelper.RefreshCombatIntents();
                    GameHelper.RefreshAllVisibleCards();
                }
                catch { }
            }
        };
        savedRow.AddChild(_loadPresetBtn);

        _deletePresetBtn = new Button
        {
            Text = "Delete",
            Icon = ModIcons.Get("delete", new Color(1f, 0.45f, 0.45f)),
            CustomMinimumSize = new Vector2(96, 30),
            TooltipText = "Delete the currently selected saved preset"
        };
        _deletePresetBtn.Pressed += () =>
        {
            string selected = GetSelectedPresetName();
            if (string.IsNullOrEmpty(selected)) return;
            ShowConfirmModal(
                "Delete Preset",
                $"Are you sure you want to permanently delete preset '{selected}'?",
                () =>
                {
                    if (ConfigManager.DeletePreset(selected))
                    {
                        RefreshPresetsDropdown();
                        RefreshAllFavoritesVisuals();
                    }
                },
                confirmText: "Delete",
                isDestructive: true);
        };
        savedRow.AddChild(_deletePresetBtn);
        presetsVBox.AddChild(savedRow);

        var saveRow = new HBoxContainer();
        saveRow.AddThemeConstantOverride("separation", 8);
        saveRow.AddChild(new Label { Text = "Save as:", CustomMinimumSize = new Vector2(120, 0) });

        _presetNameInput = new LineEdit
        {
            PlaceholderText = "Enter new preset name (or existing name to overwrite)...",
            CustomMinimumSize = new Vector2(220, 30),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClearButtonEnabled = true
        };
        saveRow.AddChild(_presetNameInput);

        void CommitSavePreset(string presetName)
        {
            SaveSettingsValues();
            if (ConfigManager.SavePreset(presetName))
            {
                RefreshPresetsDropdown(presetName);
            }
        }

        void TrySavePresetFromInput()
        {
            string rawName = _presetNameInput?.Text?.Trim() ?? "";
            if (string.IsNullOrEmpty(rawName))
            {
                return;
            }

            if (ConfigManager.PresetExists(rawName))
            {
                ShowConfirmModal(
                    "Overwrite Preset",
                    $"Preset '{rawName}' already exists. Overwrite it with your current Tweaks & Combat Sandbox settings?\n(Your hotkeys will not be affected.)",
                    () => CommitSavePreset(rawName),
                    confirmText: "Overwrite",
                    isDestructive: false);
            }
            else
            {
                CommitSavePreset(rawName);
            }
        }

        _presetNameInput.TextSubmitted += _ => TrySavePresetFromInput();

        var savePresetBtn = new Button
        {
            Text = "Save",
            Icon = ModIcons.Get("save", new Color(0.45f, 0.95f, 0.60f)),
            CustomMinimumSize = new Vector2(96, 30),
            TooltipText = "Save current Tweaks & Combat Sandbox toggles under this name (never stores or overwrites hotkeys)"
        };
        savePresetBtn.Pressed += TrySavePresetFromInput;
        saveRow.AddChild(savePresetBtn);
        presetsVBox.AddChild(saveRow);

        RefreshPresetsDropdown();
        rootVbox.AddChild(CreateSectionCard(
            "Presets",
            presetsVBox,
            new Color(0.55f, 0.85f, 1f),
            subtitle: "Tweaks & Combat Sandbox only (hotkeys preserved)"));

        var grid = new GridContainer
        {
            Columns = 2,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        grid.AddThemeConstantOverride("h_separation", 16);
        grid.AddThemeConstantOverride("v_separation", 14);
        rootVbox.AddChild(grid);

        var leftCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        leftCol.AddThemeConstantOverride("separation", 14);
        var rightCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        rightCol.AddThemeConstantOverride("separation", 14);
        grid.AddChild(leftCol);
        grid.AddChild(rightCol);

        var hotkeysBox = new VBoxContainer();
        hotkeysBox.AddThemeConstantOverride("separation", 8);
        
        var hotkeyNote = new Label 
        { 
            Text = "Click to bind a key or Mouse 4/5. Esc/Right-Click cancels; Backspace clears (F1/F3 restore defaults).", 
            Modulate = new Color(0.65f, 0.7f, 0.78f, 0.8f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        hotkeysBox.AddChild(hotkeyNote);

        hotkeysBox.AddChild(CreateHotkeyRow("Console: ", out _consoleHotkeyBtn, () => _consoleHotkeyVal, val => _consoleHotkeyVal = val, GeneralConfig.DefaultConsoleHotkey));
        hotkeysBox.AddChild(CreateHotkeyRow("Menu Overlay: ", out _guiHotkeyBtn, () => _guiHotkeyVal, val => _guiHotkeyVal = val, GeneralConfig.DefaultGuiOverlayHotkey));
        hotkeysBox.AddChild(CreateHotkeyRow("God Mode: ", out _quickGodModeBtn, () => _quickGodModeVal, val => _quickGodModeVal = val));
        hotkeysBox.AddChild(CreateHotkeyRow("Kill All Enemies: ", out _quickKillEnemiesBtn, () => _quickKillEnemiesVal, val => _quickKillEnemiesVal = val));
        hotkeysBox.AddChild(CreateHotkeyRow("Open Shop: ", out _quickOpenShopBtn, () => _quickOpenShopVal, val => _quickOpenShopVal = val));
        hotkeysBox.AddChild(CreateHotkeyRow("Infinite Energy: ", out _quickInfEnergyBtn, () => _quickInfEnergyVal, val => _quickInfEnergyVal = val));
        hotkeysBox.AddChild(CreateHotkeyRow("1-Hit Kill: ", out _quickOneHitKillBtn, () => _quickOneHitKillVal, val => _quickOneHitKillVal = val));
        hotkeysBox.AddChild(CreateHotkeyRow("Free Map Nav: ", out _quickFreeMapNavBtn, () => _quickFreeMapNavVal, val => _quickFreeMapNavVal = val));
        hotkeysBox.AddChild(CreateHotkeyRow("End Turn: ", out _quickEndTurnBtn, () => _quickEndTurnVal, val => _quickEndTurnVal = val));
        hotkeysBox.AddChild(CreateHotkeyRow("Game Speed: ", out _quickGameSpeedBtn, () => _quickGameSpeedVal, val => _quickGameSpeedVal = val));

        _showConsoleOnStartCheck = new CheckBox
        {
            Text = " Open Console on Startup",
            TooltipText = "Show the Debug Console automatically when the game launches."
        };
        _showConsoleOnStartCheck.Toggled += _ => MarkTweaksModified();
        hotkeysBox.AddChild(_showConsoleOnStartCheck);

        leftCol.AddChild(CreateSectionCard("Hotkeys", hotkeysBox, new Color(0.4f, 0.85f, 1f)));

        leftCol.AddChild(BuildMiniHudSectionCard());

        var preRunBox = new VBoxContainer();
        preRunBox.AddThemeConstantOverride("separation", 8);

        var mapRoomRow = new HBoxContainer();
        mapRoomRow.AddChild(new Label { Text = "Map Floors: ", CustomMinimumSize = new Vector2(230, 0) });
        _mapRoomCountSpin = new SpinBox { MinValue = 15, MaxValue = 50, Value = 15, Step = 1, TooltipText = "Rooms per act (15–50)." }.MakeNumericOnly();
        _mapRoomWarningLabel = new Label
        {
            Text = "  Warning: >30 floors may be unstable",
            Modulate = new Color(1f, 0.45f, 0.3f),
            Visible = false
        };
        _mapRoomCountSpin.ValueChanged += val =>
        {
            MarkTweaksModified();
            if (_mapRoomWarningLabel != null)
            {
                _mapRoomWarningLabel.Visible = val > 30;
            }
        };
        mapRoomRow.AddChild(_mapRoomCountSpin);
        mapRoomRow.AddChild(_mapRoomWarningLabel);
        preRunBox.AddChild(mapRoomRow);

        _goldSlider = AddSliderControl(preRunBox, "Gold Drops:", 0.1, 5.0, 0.1, 1.0);
        _goldSlider.ValueChanged += _ => MarkTweaksModified(persistToDisk: false);
        _goldSlider.DragEnded += changed => { if (changed) SaveSettingsValues(persistToDisk: true); };
        _shopDiscountSlider = AddSliderControl(preRunBox, "Shop Discount:", 0.1, 2.0, 0.05, 1.0);
        _shopDiscountSlider.ValueChanged += _ => MarkTweaksModified(persistToDisk: false);
        _shopDiscountSlider.DragEnded += changed => { if (changed) SaveSettingsValues(persistToDisk: true); };

        var cardRewardRow = new HBoxContainer();
        cardRewardRow.AddChild(new Label { Text = "Card Choices: ", CustomMinimumSize = new Vector2(230, 0) });
        _cardRewardSpin = new SpinBox { MinValue = 1, MaxValue = 10, Value = 3 }.MakeNumericOnly();
        _cardRewardSpin.ValueChanged += _ => MarkTweaksModified();
        cardRewardRow.AddChild(_cardRewardSpin);
        preRunBox.AddChild(cardRewardRow);

        var startGoldRow = new HBoxContainer();
        startGoldRow.AddChild(new Label { Text = "Starting Gold: ", CustomMinimumSize = new Vector2(230, 0) });
        _bonusGoldSpin = new SpinBox { MinValue = 0, MaxValue = 9999, Step = 25, Value = 0 }.MakeNumericOnly();
        _bonusGoldSpin.ValueChanged += _ => MarkTweaksModified();
        startGoldRow.AddChild(_bonusGoldSpin);
        preRunBox.AddChild(startGoldRow);

        var startHpRow = new HBoxContainer();
        startHpRow.AddChild(new Label { Text = "Starting Max HP: ", CustomMinimumSize = new Vector2(230, 0) });
        _bonusHpSpin = new SpinBox { MinValue = 0, MaxValue = 500, Step = 5, Value = 0 }.MakeNumericOnly();
        _bonusHpSpin.ValueChanged += _ => MarkTweaksModified();
        startHpRow.AddChild(_bonusHpSpin);
        preRunBox.AddChild(startHpRow);

        var startPotionSlotsRow = new HBoxContainer();
        startPotionSlotsRow.AddChild(new Label { Text = "Starting Potion Slots: ", CustomMinimumSize = new Vector2(230, 0) });
        _potionSlotsPreRunSpin = new SpinBox { MinValue = 1, MaxValue = 10, Step = 1, Value = 3, TooltipText = "Default 3 (preserves Ascension slot penalties)." }.MakeNumericOnly();
        _potionSlotsPreRunSpin.ValueChanged += _ => MarkTweaksModified();
        startPotionSlotsRow.AddChild(_potionSlotsPreRunSpin);
        preRunBox.AddChild(startPotionSlotsRow);

        _allowMultipleRelicsCheck = new CheckBox 
        { 
            Text = " Allow Duplicate Relics", 
            TooltipText = "Owned relics can appear again in shops, chests, and rewards." 
        };
        _allowMultipleRelicsCheck.Toggled += _ => MarkTweaksModified();
        preRunBox.AddChild(_allowMultipleRelicsCheck);

        _forceNeowCheck = new CheckBox 
        { 
            Text = " Spawn Neow at Start", 
            TooltipText = "Uncheck to skip Neow and start directly on the map.",
            ButtonPressed = ConfigManager.Current.PreRunTweaks.ForceNeowBonus
        };
        _forceNeowCheck.Toggled += _ => MarkTweaksModified();
        preRunBox.AddChild(_forceNeowCheck);

        preRunBox.AddChild(new HSeparator());
        var seedHeaderRow = new HBoxContainer();
        seedHeaderRow.AddThemeConstantOverride("separation", 8);
        seedHeaderRow.AddChild(new Label { Text = "Run Seed", Modulate = new Color(0.3f, 0.85f, 1f) });
        seedHeaderRow.AddChild(new Label 
        { 
            Text = "[BETA]", 
            Modulate = new Color(1f, 0.75f, 0.25f),
            TooltipText = "Seed override is experimental." 
        });
        preRunBox.AddChild(seedHeaderRow);

        var seedRow = new HBoxContainer();
        seedRow.AddChild(new Label { Text = "Custom Seed: ", CustomMinimumSize = new Vector2(230, 0) });

        _customSeedInput = new LineEdit
        {
            PlaceholderText = "Random",
            CustomMinimumSize = new Vector2(220, 0),
            MaxLength = 16
        };
        _customSeedInput.TextChanged += newText =>
        {
            string upper = newText.ToUpperInvariant().Replace("O", "0").Replace("I", "1");
            if (_customSeedInput.Text != upper)
            {
                _customSeedInput.Text = upper;
                _customSeedInput.CaretColumn = upper.Length;
            }
            MarkTweaksModified(persistToDisk: false);
            UpdateSeedStatusLabel();
        };
        _customSeedInput.TextSubmitted += _ => SaveSettingsValues(persistToDisk: true);
        seedRow.AddChild(_customSeedInput);

        _randomSeedBtn = new Button { Text = " Randomize " };
        _randomSeedBtn.Pressed += () =>
        {
            string rand = MegaCrit.Sts2.Core.Helpers.SeedHelper.GetRandomSeed();
            if (_customSeedInput != null)
            {
                _customSeedInput.Text = rand;
            }
            MarkTweaksModified();
            UpdateSeedStatusLabel();
        };
        seedRow.AddChild(_randomSeedBtn);

        _clearSeedBtn = new Button { Text = " Clear " };
        _clearSeedBtn.Pressed += () =>
        {
            if (_customSeedInput != null)
            {
                _customSeedInput.Text = "";
            }
            MarkTweaksModified();
            UpdateSeedStatusLabel();
        };
        seedRow.AddChild(_clearSeedBtn);
        preRunBox.AddChild(seedRow);

        _seedStatusLabel = new Label
        {
            Text = "Random seed on run start.",
            Modulate = new Color(0.6f, 0.95f, 0.6f)
        };
        preRunBox.AddChild(_seedStatusLabel);

        var activeSeedRow = new HBoxContainer();
        _activeRunSeedLabel = new Label
        {
            Text = "Active Seed: None",
            CustomMinimumSize = new Vector2(320, 0),
            Modulate = new Color(0.7f, 0.7f, 0.7f)
        };
        activeSeedRow.AddChild(_activeRunSeedLabel);

        var copyActiveSeedBtn = new Button
        {
            Text = "Copy",
            Icon = ModIcons.Get("copy", new Color(0.55f, 0.85f, 1f)),
            TooltipText = "Copy active run seed to clipboard"
        };
        copyActiveSeedBtn.Pressed += () =>
        {
            string? s = RunTweaksSaveManager.GetActiveRunSeed();
            if (!string.IsNullOrEmpty(s))
            {
                DisplayServer.ClipboardSet(s);
                ModLogger.Info($"Copied active run seed '{s}' to clipboard.");
            }
        };
        activeSeedRow.AddChild(copyActiveSeedBtn);
        preRunBox.AddChild(activeSeedRow);

        _bypassTutorialCheck = new CheckBox
        {
            Text = " Skip Tutorial Locks",
            TooltipText = "Bypass fixed tutorial encounters, bosses, and rewards on new profiles.",
            ButtonPressed = ConfigManager.Current.PreRunTweaks.BypassTutorialAndDiscoveryLocks
        };
        _bypassTutorialCheck.Toggled += _ => MarkTweaksModified();
        preRunBox.AddChild(_bypassTutorialCheck);

        leftCol.AddChild(CreateSectionCard(
            "Pre-Run & Map",
            preRunBox,
            new Color(1f, 0.85f, 0.35f),
            onReset: () => ResetPreRunSection(),
            resetTooltip: "Reset pre-run and map settings",
            captureResetButton: btn => _preRunResetBtn = btn));

        var endlessBox = new VBoxContainer();
        endlessBox.AddThemeConstantOverride("separation", 8);

        _endlessModeCheck = new CheckBox { Text = " Endless Mode", TooltipText = "Loop back to Act 1 after victory with stronger enemies." };
        _endlessModeCheck.Toggled += val =>
        {
            if (_isLoadingSettings) return;
            MarkTweaksModified();
            if (ConfigManager.Current.PreRunTweaks.EndlessMode != null)
                ConfigManager.Current.PreRunTweaks.EndlessMode.Enabled = val;

            var snap = RunTweaksSaveManager.ActiveSnapshot;
            if (snap?.PreRunTweaks?.EndlessMode != null)
            {
                snap.PreRunTweaks.EndlessMode.Enabled = val;
                RunTweaksSaveManager.SaveActiveSnapshot();
            }
        };
        endlessBox.AddChild(_endlessModeCheck);

        var endlessMultRow = new HBoxContainer();
        endlessMultRow.AddChild(new Label { Text = "Loop Enemy Scaling: ", CustomMinimumSize = new Vector2(230, 0) });
        _endlessMultiplierSpin = new SpinBox { MinValue = 1.0, MaxValue = 10.0, Step = 0.1, Value = 2.0 }.MakeNumericOnly();
        _endlessMultiplierSpin.ValueChanged += val =>
        {
            if (_isLoadingSettings) return;
            MarkTweaksModified();
            if (ConfigManager.Current.PreRunTweaks.EndlessMode != null)
                ConfigManager.Current.PreRunTweaks.EndlessMode.EnemyScalingMultiplier = (float)val;

            var snap = RunTweaksSaveManager.ActiveSnapshot;
            if (snap?.PreRunTweaks?.EndlessMode != null)
            {
                snap.PreRunTweaks.EndlessMode.EnemyScalingMultiplier = (float)val;
                RunTweaksSaveManager.SaveActiveSnapshot();
            }
        };
        endlessMultRow.AddChild(_endlessMultiplierSpin);
        endlessBox.AddChild(endlessMultRow);

        _freeMapNavCheck = new CheckBox { Text = " Free Map Navigation", TooltipText = "Travel freely to any room on the map." };
        _freeMapNavCheck.Toggled += val =>
        {
            if (_isLoadingSettings) return;
            MarkTweaksModified();
            RunTweaksSaveManager.SetFreeMapNavigation(val);
            FreeMapNavigationHooks.RefreshMapNavigationState(val);
        };
        endlessBox.AddChild(_freeMapNavCheck);

        leftCol.AddChild(CreateSectionCard(
            "Endless & Map",
            endlessBox,
            new Color(0.8f, 0.55f, 1f),
            onReset: () => ResetEndlessSection(),
            resetTooltip: "Reset Endless and map navigation"));

        var weightsBox = new VBoxContainer();
        weightsBox.AddThemeConstantOverride("separation", 8);

        var fairNote = new Label
        {
            Text = "Non-default weights mark the run as Custom (disables achievements).",
            Modulate = new Color(1f, 0.8f, 0.4f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        weightsBox.AddChild(fairNote);

        _eliteSlider = AddSliderControl(weightsBox, "Elites:", 0.0, 5.0, 0.1, 1.0);
        _eliteSlider.ValueChanged += _ => MarkTweaksModified(persistToDisk: false);
        _eliteSlider.DragEnded += changed => { if (changed) SaveSettingsValues(persistToDisk: true); };
        _shopSlider = AddSliderControl(weightsBox, "Shops:", 0.0, 5.0, 0.1, 1.0);
        _shopSlider.ValueChanged += _ => MarkTweaksModified(persistToDisk: false);
        _shopSlider.DragEnded += changed => { if (changed) SaveSettingsValues(persistToDisk: true); };
        _eventSlider = AddSliderControl(weightsBox, "Events:", 0.0, 5.0, 0.1, 1.0);
        _eventSlider.ValueChanged += _ => MarkTweaksModified(persistToDisk: false);
        _eventSlider.DragEnded += changed => { if (changed) SaveSettingsValues(persistToDisk: true); };
        _restSlider = AddSliderControl(weightsBox, "Rest Sites:", 0.0, 5.0, 0.1, 1.0);
        _restSlider.ValueChanged += _ => MarkTweaksModified(persistToDisk: false);
        _restSlider.DragEnded += changed => { if (changed) SaveSettingsValues(persistToDisk: true); };
        _combatSlider = AddSliderControl(weightsBox, "Combats:", 0.0, 5.0, 0.1, 1.0);
        _combatSlider.ValueChanged += _ => MarkTweaksModified(persistToDisk: false);
        _combatSlider.DragEnded += changed => { if (changed) SaveSettingsValues(persistToDisk: true); };
        _treasureSlider = AddSliderControl(weightsBox, "Treasure:", 0.0, 5.0, 0.1, 1.0);
        _treasureSlider.ValueChanged += _ => MarkTweaksModified(persistToDisk: false);
        _treasureSlider.DragEnded += changed => { if (changed) SaveSettingsValues(persistToDisk: true); };

        rightCol.AddChild(CreateSectionCard(
            "Map Node Weights",
            weightsBox,
            new Color(0.45f, 0.95f, 0.65f),
            onReset: () => ResetMapWeightsSection(),
            resetTooltip: "Reset map weights to 1.0x",
            captureResetButton: btn => _weightsResetBtn = btn));

        var enemyBox = new VBoxContainer();
        enemyBox.AddThemeConstantOverride("separation", 8);

        _enemyHpSlider = AddSliderControl(enemyBox, "Enemy HP:", 0.1, 10.0, 0.1, 1.0);
        _enemyHpSlider.ValueChanged += val =>
        {
            if (_isLoadingSettings) return;
            MarkTweaksModified(persistToDisk: false);
            GameHelper.RescaleActiveMonstersHp();
        };
        _enemyHpSlider.DragEnded += changed => { if (changed) SaveSettingsValues(persistToDisk: true); };

        _enemyDmgSlider = AddSliderControl(enemyBox, "Enemy Damage:", 0.0, 10.0, 0.1, 1.0);
        _enemyDmgSlider.ValueChanged += val =>
        {
            if (_isLoadingSettings) return;
            MarkTweaksModified(persistToDisk: false);
            GameHelper.RefreshCombatIntents();
        };
        _enemyDmgSlider.DragEnded += changed => { if (changed) SaveSettingsValues(persistToDisk: true); };

        _enemyDefSlider = AddSliderControl(enemyBox, "Enemy Block:", 0.0, 10.0, 0.1, 1.0);
        _enemyDefSlider.ValueChanged += val =>
        {
            if (_isLoadingSettings) return;
            MarkTweaksModified(persistToDisk: false);
            GameHelper.RefreshCombatIntents();
        };
        _enemyDefSlider.DragEnded += changed => { if (changed) SaveSettingsValues(persistToDisk: true); };

        rightCol.AddChild(CreateSectionCard(
            "Enemy Scaling",
            enemyBox,
            new Color(1f, 0.45f, 0.45f),
            onReset: () => ResetEnemyScalingSection(),
            resetTooltip: "Reset enemy scaling to 1.0x"));

        var playerScalingBox = new VBoxContainer();
        playerScalingBox.AddThemeConstantOverride("separation", 8);

        _playerDmgSlider = AddSliderControl(playerScalingBox, "Player Damage:", 0.0, 10.0, 0.1, 1.0);
        _playerDmgSlider.ValueChanged += _ => MarkTweaksModified(persistToDisk: false);
        _playerDmgSlider.DragEnded += changed => { if (changed) SaveSettingsValues(persistToDisk: true); };

        _playerDefSlider = AddSliderControl(playerScalingBox, "Player Block:", 0.0, 10.0, 0.1, 1.0);
        _playerDefSlider.ValueChanged += _ => MarkTweaksModified(persistToDisk: false);
        _playerDefSlider.DragEnded += changed => { if (changed) SaveSettingsValues(persistToDisk: true); };

        var maxEnergyRow = new HBoxContainer();
        maxEnergyRow.AddChild(new Label { Text = "Max Energy: ", CustomMinimumSize = new Vector2(230, 0) });
        _maxEnergySpin = new SpinBox { MinValue = 1, MaxValue = 20, Step = 1, Value = GameHelper.GetPlayerMaxEnergy(), TooltipText = "Base max energy per turn." }.MakeNumericOnly();
        _maxEnergySpin.ValueChanged += val =>
        {
            if (_isLoadingSettings) return;
            MarkTweaksModified();
            ConfigManager.Current.PreRunTweaks.MaxEnergy = (int)val;
            GameHelper.SetPlayerMaxEnergy((int)val);
        };
        maxEnergyRow.AddChild(_maxEnergySpin);
        playerScalingBox.AddChild(maxEnergyRow);

        _gameSpeedSlider = AddSliderControl(playerScalingBox, "Game Speed:", 0.5, 4.0, 0.25, 1.0);
        _gameSpeedSlider.TooltipText = "Game speed scale (0.5x–4.0x).";
        _gameSpeedSlider.ValueChanged += val =>
        {
            if (_isLoadingSettings) return;
            RuntimeStateManager.SetGameSpeed((float)Math.Round(val, 4));
            MarkTweaksModified(persistToDisk: false);
        };
        _gameSpeedSlider.DragEnded += changed => { if (changed) SaveSettingsValues(persistToDisk: true); };

        _orbValueSlider = AddSliderControl(playerScalingBox, "Orb Value:", 0.0, 10.0, 0.1, 1.0);
        _orbValueSlider.ValueChanged += _ => MarkTweaksModified(persistToDisk: false);
        _orbValueSlider.DragEnded += changed => { if (changed) SaveSettingsValues(persistToDisk: true); };

        var bonusOrbRow = new HBoxContainer();
        bonusOrbRow.AddChild(new Label { Text = "Extra Orb Passives: ", CustomMinimumSize = new Vector2(230, 0) });
        _bonusOrbPassiveSpin = new SpinBox { MinValue = 0, MaxValue = 10, Step = 1, Value = 0 }.MakeNumericOnly();
        _bonusOrbPassiveSpin.ValueChanged += _ => MarkTweaksModified();
        bonusOrbRow.AddChild(_bonusOrbPassiveSpin);
        playerScalingBox.AddChild(bonusOrbRow);

        _summonAmountSlider = AddSliderControl(playerScalingBox, "Summon Amount:", 0.0, 10.0, 0.1, 1.0);
        _summonAmountSlider.ValueChanged += _ => MarkTweaksModified(persistToDisk: false);
        _summonAmountSlider.DragEnded += changed => { if (changed) SaveSettingsValues(persistToDisk: true); };

        var bonusCardPlayRow = new HBoxContainer();
        bonusCardPlayRow.AddChild(new Label { Text = "Extra Card Plays: ", CustomMinimumSize = new Vector2(230, 0) });
        _bonusCardPlaySpin = new SpinBox { MinValue = 0, MaxValue = 5, Step = 1, Value = 0 }.MakeNumericOnly();
        _bonusCardPlaySpin.ValueChanged += _ => MarkTweaksModified();
        bonusCardPlayRow.AddChild(_bonusCardPlaySpin);
        playerScalingBox.AddChild(bonusCardPlayRow);

        var bonusXRow = new HBoxContainer();
        bonusXRow.AddChild(new Label { Text = "Bonus X-Cost: ", CustomMinimumSize = new Vector2(230, 0) });
        _bonusXValueSpin = new SpinBox { MinValue = 0, MaxValue = 10, Step = 1, Value = 0 }.MakeNumericOnly();
        _bonusXValueSpin.ValueChanged += _ => MarkTweaksModified();
        bonusXRow.AddChild(_bonusXValueSpin);
        playerScalingBox.AddChild(bonusXRow);

        rightCol.AddChild(CreateSectionCard(
            "Player Scaling",
            playerScalingBox,
            new Color(0.35f, 0.85f, 1f),
            onReset: () => ResetPlayerScalingSection(),
            resetTooltip: "Reset player scaling to defaults"));

        var economyBox = new VBoxContainer();
        economyBox.AddThemeConstantOverride("separation", 8);

        _restHealSlider = AddSliderControl(economyBox, "Rest Heal:", 0.25, 5.0, 0.25, 1.0);
        _restHealSlider.ValueChanged += _ => MarkTweaksModified(persistToDisk: false);
        _restHealSlider.DragEnded += changed => { if (changed) SaveSettingsValues(persistToDisk: true); };

        _cardUpgradeChanceSlider = AddSliderControl(economyBox, "Card Upgrade Odds:", 0.0, 10.0, 0.1, 1.0);
        _cardUpgradeChanceSlider.ValueChanged += _ => MarkTweaksModified(persistToDisk: false);
        _cardUpgradeChanceSlider.DragEnded += changed => { if (changed) SaveSettingsValues(persistToDisk: true); };

        var rewardPickRow = new HBoxContainer();
        rewardPickRow.AddChild(new Label { Text = "Card Reward Picks: ", CustomMinimumSize = new Vector2(230, 0) });
        _cardRewardPickSpin = new SpinBox { MinValue = 1, MaxValue = 5, Step = 1, Value = 1 }.MakeNumericOnly();
        _cardRewardPickSpin.ValueChanged += _ => MarkTweaksModified();
        rewardPickRow.AddChild(_cardRewardPickSpin);
        economyBox.AddChild(rewardPickRow);

        _guaranteedPotionsCheck = new CheckBox { Text = " Guaranteed Potion Drops" };
        _guaranteedPotionsCheck.Toggled += _ => MarkTweaksModified();
        economyBox.AddChild(_guaranteedPotionsCheck);

        _unlimitedShopRemovalCheck = new CheckBox { Text = " Unlimited Shop Removal" };
        _unlimitedShopRemovalCheck.Toggled += _ => MarkTweaksModified();
        economyBox.AddChild(_unlimitedShopRemovalCheck);

        _autoRefillShopCheck = new CheckBox { Text = " Auto-Refill Shop" };
        _autoRefillShopCheck.Toggled += _ => MarkTweaksModified();
        economyBox.AddChild(_autoRefillShopCheck);

        _unlimitedCardUpgradesCheck = new CheckBox
        {
            Text = " Unlimited Card Upgrades",
            TooltipText = "Allows all upgradable cards to be upgraded past +1 like Dingy Dagger (Rest Sites, relics, events, combat). When off, only the mod menu/console can upgrade past +1."
        };
        _unlimitedCardUpgradesCheck.Toggled += _ => MarkTweaksModified();
        economyBox.AddChild(_unlimitedCardUpgradesCheck);

        rightCol.AddChild(CreateSectionCard(
            "Rest, Rewards & Shop",
            economyBox,
            new Color(1f, 0.75f, 0.35f),
            onReset: () => ResetRestRewardsShopSection(),
            resetTooltip: "Reset rest, reward, and shop tweaks"));

        return scroll;
    }

    private void FinalizeSectionReset(bool syncSnapshot, string logMessage)
    {
        if (syncSnapshot)
        {
            SyncLiveTweaksToActiveSnapshot(ConfigManager.Current.PreRunTweaks);
        }
        LoadSettingsValues();
        ConfigManager.SaveConfig();
        ModLogger.Info(logMessage);
    }

    private void ResetPreRunSection(bool finalize = true)
    {
        var tweaks = ConfigManager.Current.PreRunTweaks;
        tweaks.MapRoomCount = 15;
        tweaks.GoldRewardMultiplier = 1.0f;
        tweaks.ShopDiscountMultiplier = 1.0f;
        tweaks.CardRewardCount = 3;
        tweaks.StartingGoldBonus = 0;
        tweaks.StartingMaxHpBonus = 0;
        tweaks.PotionSlots = 3;
        tweaks.AllowMultipleRelics = false;
        tweaks.ForceNeowBonus = true;
        tweaks.CustomSeed = "";
        tweaks.BypassTutorialAndDiscoveryLocks = true;
        if (finalize) FinalizeSectionReset(syncSnapshot: false, "Reset Pre-Run Tweaks & Map Generation to defaults.");
    }

    private void ResetEndlessSection(bool finalize = true)
    {
        var tweaks = ConfigManager.Current.PreRunTweaks;
        tweaks.EndlessMode ??= new EndlessModeConfig();
        tweaks.EndlessMode.Enabled = false;
        tweaks.EndlessMode.EnemyScalingMultiplier = 2.0f;
        tweaks.FreeMapNavigation = false;
        RunTweaksSaveManager.SetFreeMapNavigation(false);
        FreeMapNavigationHooks.RefreshMapNavigationState(false);
        if (finalize) FinalizeSectionReset(syncSnapshot: true, "Reset Endless Mode & Map Navigation to defaults.");
    }

    private void ResetMapWeightsSection(bool finalize = true)
    {
        var dist = ConfigManager.Current.PreRunTweaks.MapNodeDistribution ??= new MapNodeDistributionConfig();
        dist.EliteWeightMultiplier = 1.0f;
        dist.ShopWeightMultiplier = 1.0f;
        dist.EventWeightMultiplier = 1.0f;
        dist.RestSiteWeightMultiplier = 1.0f;
        dist.CombatWeightMultiplier = 1.0f;
        dist.TreasureRoomMultiplier = 1.0f;
        if (finalize) FinalizeSectionReset(syncSnapshot: false, "Reset Map Node Generation Weights to 1.0x defaults.");
    }

    private void ResetEnemyScalingSection(bool finalize = true)
    {
        var tweaks = ConfigManager.Current.PreRunTweaks;
        tweaks.EnemyHealthMultiplier = 1.0f;
        tweaks.EnemyDamageMultiplier = 1.0f;
        tweaks.EnemyDefendMultiplier = 1.0f;
        if (finalize)
        {
            SyncLiveTweaksToActiveSnapshot(tweaks);
            GameHelper.RescaleActiveMonstersHp();
            GameHelper.RefreshCombatIntents();
            LoadSettingsValues();
            ConfigManager.SaveConfig();
            ModLogger.Info("Reset Enemy Multipliers & Scaling to 1.0x defaults.");
        }
    }

    private void ResetPlayerScalingSection(bool finalize = true, bool resetGameSpeed = true)
    {
        var tweaks = ConfigManager.Current.PreRunTweaks;
        int prevEnergy = RunTweaksSaveManager.ActiveSnapshot?.PreRunTweaks?.MaxEnergy ?? tweaks.MaxEnergy;
        tweaks.PlayerDamageMultiplier = 1.0f;
        tweaks.PlayerDefendMultiplier = 1.0f;
        tweaks.MaxEnergy = 3;
        if (resetGameSpeed)
        {
            tweaks.GameSpeedMultiplier = 1.0f;
        }
        tweaks.OrbValueMultiplier = 1.0f;
        tweaks.BonusOrbPassiveTriggers = 0;
        tweaks.SummonAmountMultiplier = 1.0f;
        tweaks.BonusCardPlayCount = 0;
        tweaks.BonusXValue = 0;
        if (resetGameSpeed)
        {
            RuntimeStateManager.SetGameSpeed(1.0f);
        }
        if (finalize)
        {
            SyncLiveTweaksToActiveSnapshot(tweaks);
            if (prevEnergy != 3) GameHelper.SetPlayerMaxEnergy(3);
            GameHelper.RefreshAllVisibleCards();
            LoadSettingsValues();
            ConfigManager.SaveConfig();
            ModLogger.Info("Reset Player & Combat Scaling to defaults.");
        }
    }

    private void ResetRestRewardsShopSection(bool finalize = true)
    {
        var tweaks = ConfigManager.Current.PreRunTweaks;
        tweaks.RestSiteHealMultiplier = 1.0f;
        tweaks.CardUpgradeChanceMultiplier = 1.0f;
        tweaks.CardRewardPickCount = 1;
        tweaks.GuaranteedPotionDrops = false;
        tweaks.UnlimitedShopCardRemoval = false;
        tweaks.AutoRefillShop = false;
        tweaks.UnlimitedCardUpgrades = false;
        if (finalize) FinalizeSectionReset(syncSnapshot: true, "Reset Rest, Rewards & Shop Tweaks to defaults.");
    }

    private void UpdateTweaksRunLockState(bool inRun)
    {
        if (_tweaksRunLockNoticeContainer != null)
        {
            _tweaksRunLockNoticeContainer.Visible = inRun;
        }
        else if (_tweaksRunLockNoticeLabel != null)
        {
            _tweaksRunLockNoticeLabel.Visible = inRun;
        }

        bool allowPreRunEdits = !inRun;

        if (_mapRoomCountSpin != null) _mapRoomCountSpin.Editable = allowPreRunEdits;
        if (_goldSlider != null) _goldSlider.Editable = allowPreRunEdits;
        if (_shopDiscountSlider != null) _shopDiscountSlider.Editable = allowPreRunEdits;
        if (_cardRewardSpin != null) _cardRewardSpin.Editable = allowPreRunEdits;
        if (_bonusGoldSpin != null) _bonusGoldSpin.Editable = allowPreRunEdits;
        if (_bonusHpSpin != null) _bonusHpSpin.Editable = allowPreRunEdits;
        if (_potionSlotsPreRunSpin != null) _potionSlotsPreRunSpin.Editable = allowPreRunEdits;
        if (_allowMultipleRelicsCheck != null) _allowMultipleRelicsCheck.Disabled = !allowPreRunEdits;
        if (_forceNeowCheck != null) _forceNeowCheck.Disabled = !allowPreRunEdits;
        if (_customSeedInput != null) _customSeedInput.Editable = allowPreRunEdits;
        if (_randomSeedBtn != null) _randomSeedBtn.Disabled = !allowPreRunEdits;
        if (_clearSeedBtn != null) _clearSeedBtn.Disabled = !allowPreRunEdits;
        if (_bypassTutorialCheck != null) _bypassTutorialCheck.Disabled = !allowPreRunEdits;
        if (_eliteSlider != null) _eliteSlider.Editable = allowPreRunEdits;
        if (_shopSlider != null) _shopSlider.Editable = allowPreRunEdits;
        if (_eventSlider != null) _eventSlider.Editable = allowPreRunEdits;
        if (_restSlider != null) _restSlider.Editable = allowPreRunEdits;
        if (_combatSlider != null) _combatSlider.Editable = allowPreRunEdits;
        if (_treasureSlider != null) _treasureSlider.Editable = allowPreRunEdits;
        if (_preRunResetBtn != null) _preRunResetBtn.Disabled = !allowPreRunEdits;
        if (_weightsResetBtn != null) _weightsResetBtn.Disabled = !allowPreRunEdits;
    }

    private void UpdateSeedStatusLabel()
    {
        if (_seedStatusLabel == null) return;
        string text = _customSeedInput?.Text?.Trim() ?? "";
        if (string.IsNullOrEmpty(text))
        {
            _seedStatusLabel.Text = "Random seed on run start.";
            _seedStatusLabel.Modulate = new Color(0.6f, 0.95f, 0.6f);
        }
        else
        {
            string canonical = MegaCrit.Sts2.Core.Helpers.SeedHelper.CanonicalizeSeed(text);
            _seedStatusLabel.Text = $"Custom seed: '{canonical}' (starts in Custom Mode)";
            _seedStatusLabel.Modulate = new Color(1f, 0.85f, 0.3f);
        }
    }

    private void UpdateActiveRunSeedDisplay()
    {
        if (_activeRunSeedLabel == null) return;
        string? activeSeed = RunTweaksSaveManager.GetActiveRunSeed();

        if (!string.IsNullOrEmpty(activeSeed))
        {
            _activeRunSeedLabel.Text = $"Active Seed: {activeSeed}";
            _activeRunSeedLabel.Modulate = new Color(0.4f, 0.9f, 1f);
        }
        else
        {
            _activeRunSeedLabel.Text = "Active Seed: None";
            _activeRunSeedLabel.Modulate = new Color(0.6f, 0.6f, 0.6f);
        }
    }

    private string GetSelectedPresetName()
    {
        if (_presetOptionButton != null && GodotObject.IsInstanceValid(_presetOptionButton) && _presetOptionButton.Selected >= 0)
        {
            return _presetOptionButton.GetItemMetadata(_presetOptionButton.Selected).AsString() ?? "";
        }
        return "";
    }

    private void RefreshPresetsDropdown(string? selectName = null)
    {
        if (_presetOptionButton == null || !GodotObject.IsInstanceValid(_presetOptionButton)) return;

        var presets = ConfigManager.ListPresets();
        _presetOptionButton.Clear();

        bool hasPresets = presets.Count > 0;
        if (_loadPresetBtn != null && GodotObject.IsInstanceValid(_loadPresetBtn)) _loadPresetBtn.Disabled = !hasPresets;
        if (_deletePresetBtn != null && GodotObject.IsInstanceValid(_deletePresetBtn)) _deletePresetBtn.Disabled = !hasPresets;

        if (!hasPresets)
        {
            _presetOptionButton.AddItem("(No saved presets)", 0);
            _presetOptionButton.SetItemMetadata(0, "");
            _presetOptionButton.SetItemDisabled(0, true);
            _presetOptionButton.Select(0);
            return;
        }

        int selectIdx = 0;
        string? targetName = !string.IsNullOrWhiteSpace(selectName)
            ? selectName
            : ConfigManager.Current.UI.ActivePresetName;

        for (int i = 0; i < presets.Count; i++)
        {
            string name = presets[i];
            _presetOptionButton.AddItem(name, i);
            _presetOptionButton.SetItemMetadata(i, name);
            if (!string.IsNullOrEmpty(targetName) && name.Equals(targetName, StringComparison.OrdinalIgnoreCase))
            {
                selectIdx = i;
            }
        }
        _presetOptionButton.Select(selectIdx);
    }

    private PanelContainer BuildMiniHudSectionCard()
    {
        var hudBox = new VBoxContainer();
        hudBox.AddThemeConstantOverride("separation", 8);

        CheckBox AddMiniHudToggle(string text, Action<MiniHudConfig, bool> setter, string? tooltip = null)
        {
            var check = new CheckBox
            {
                Text = text,
                TooltipText = tooltip ?? ""
            };
            check.Toggled += val =>
            {
                if (_isLoadingSettings) return;
                var hud = ConfigManager.Current.UI.MiniHud ??= new MiniHudConfig();
                setter(hud, val);
                ConfigManager.SaveConfig();
                MiniHudOverlay.Instance?.Refresh();
            };
            return check;
        }

        _miniHudEnabledCheck = AddMiniHudToggle(
            " Enable Mini-HUD",
            (h, v) => h.Enabled = v,
            "Show a draggable translucent pill listing active cheats and modifiers during gameplay.");
        hudBox.AddChild(_miniHudEnabledCheck);

        _miniHudHideWhenIdleCheck = AddMiniHudToggle(
            " Hide When Nothing Active",
            (h, v) => h.HideWhenIdle = v,
            "Automatically hide the Mini-HUD when no enabled indicators are currently active.");
        hudBox.AddChild(_miniHudHideWhenIdleCheck);

        var opacityRow = new HBoxContainer();
        opacityRow.AddChild(new Label { Text = "Opacity: ", CustomMinimumSize = new Vector2(120, 0) });
        _miniHudOpacitySlider = new HSlider
        {
            MinValue = 0.3,
            MaxValue = 1.0,
            Step = 0.05,
            Value = 0.85,
            Scrollable = false,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(140, 0),
            TooltipText = "Adjust Mini-HUD transparency (30%–100%)."
        };
        _miniHudOpacityLabel = new Label
        {
            Text = " 85%",
            CustomMinimumSize = new Vector2(52, 0),
            HorizontalAlignment = HorizontalAlignment.Right
        };
        _miniHudOpacitySlider.ValueChanged += val =>
        {
            if (_miniHudOpacityLabel != null)
            {
                _miniHudOpacityLabel.Text = $" {Math.Round(val * 100)}%";
            }
            if (_isLoadingSettings) return;
            var hud = ConfigManager.Current.UI.MiniHud ??= new MiniHudConfig();
            hud.Opacity = (float)Math.Round(val, 2);
            MiniHudOverlay.Instance?.Refresh();
        };
        _miniHudOpacitySlider.DragEnded += changed =>
        {
            if (!changed || _isLoadingSettings) return;
            ConfigManager.SaveConfig();
        };
        opacityRow.AddChild(_miniHudOpacitySlider);
        opacityRow.AddChild(_miniHudOpacityLabel);
        hudBox.AddChild(opacityRow);

        var resetPosRow = new HBoxContainer();
        var resetPosBtn = new Button
        {
            Text = "Reset Position",
            Icon = ModIcons.Get("reset", new Color(0.95f, 0.72f, 0.38f)),
            TooltipText = "Reset the Mini-HUD pill back to the default top-left screen corner."
        };
        resetPosBtn.Pressed += () => MiniHudOverlay.ResetPosition();
        resetPosRow.AddChild(resetPosBtn);
        hudBox.AddChild(resetPosRow);

        hudBox.AddChild(new HSeparator());
        hudBox.AddChild(new Label
        {
            Text = "Visible Indicators",
            Modulate = new Color(0.75f, 0.82f, 0.92f)
        });

        var indicatorGrid = new GridContainer
        {
            Columns = 2,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        indicatorGrid.AddThemeConstantOverride("h_separation", 12);
        indicatorGrid.AddThemeConstantOverride("v_separation", 4);

        _miniHudShowGodModeCheck = AddMiniHudToggle(" God Mode", (h, v) => h.ShowGodMode = v);
        _miniHudShowInfEnergyCheck = AddMiniHudToggle(" Infinite Energy", (h, v) => h.ShowInfiniteEnergy = v);
        _miniHudShowOneHitKillCheck = AddMiniHudToggle(" 1-Hit Kill", (h, v) => h.ShowOneHitKill = v);
        _miniHudShowInfPotionsCheck = AddMiniHudToggle(" Infinite Potions", (h, v) => h.ShowInfinitePotions = v);
        _miniHudShowNoExhaustCheck = AddMiniHudToggle(" No Exhaust", (h, v) => h.ShowNoExhaust = v);
        _miniHudShowInfStarsCheck = AddMiniHudToggle(" Infinite Stars", (h, v) => h.ShowInfiniteStars = v);
        _miniHudShowKeepBlockCheck = AddMiniHudToggle(" Keep Block", (h, v) => h.ShowKeepBlock = v);
        _miniHudShowKeepEtherealCheck = AddMiniHudToggle(" Keep Ethereal", (h, v) => h.ShowKeepEthereal = v);
        _miniHudShowNoAfflictionsCheck = AddMiniHudToggle(" No Afflictions", (h, v) => h.ShowNoAfflictions = v);
        _miniHudShowFreeMapNavCheck = AddMiniHudToggle(" Free Map Nav", (h, v) => h.ShowFreeMapNav = v);
        _miniHudShowGameSpeedCheck = AddMiniHudToggle(" Game Speed", (h, v) => h.ShowGameSpeed = v);
        _miniHudShowEndlessLoopCheck = AddMiniHudToggle(" Endless Loop", (h, v) => h.ShowEndlessLoop = v);

        indicatorGrid.AddChild(_miniHudShowGodModeCheck);
        indicatorGrid.AddChild(_miniHudShowInfEnergyCheck);
        indicatorGrid.AddChild(_miniHudShowOneHitKillCheck);
        indicatorGrid.AddChild(_miniHudShowInfPotionsCheck);
        indicatorGrid.AddChild(_miniHudShowNoExhaustCheck);
        indicatorGrid.AddChild(_miniHudShowInfStarsCheck);
        indicatorGrid.AddChild(_miniHudShowKeepBlockCheck);
        indicatorGrid.AddChild(_miniHudShowKeepEtherealCheck);
        indicatorGrid.AddChild(_miniHudShowNoAfflictionsCheck);
        indicatorGrid.AddChild(_miniHudShowFreeMapNavCheck);
        indicatorGrid.AddChild(_miniHudShowGameSpeedCheck);
        indicatorGrid.AddChild(_miniHudShowEndlessLoopCheck);
        hudBox.AddChild(indicatorGrid);

        return CreateSectionCard(
            "Mini-HUD",
            hudBox,
            new Color(0.45f, 0.92f, 0.78f),
            subtitle: "Draggable on-screen active cheat indicator");
    }

    private void LoadMiniHudControls()
    {
        var hud = ConfigManager.Current.UI.MiniHud ??= new MiniHudConfig();
        if (_miniHudEnabledCheck != null) _miniHudEnabledCheck.ButtonPressed = hud.Enabled;
        if (_miniHudHideWhenIdleCheck != null) _miniHudHideWhenIdleCheck.ButtonPressed = hud.HideWhenIdle;
        if (_miniHudOpacitySlider != null) _miniHudOpacitySlider.Value = CleanSliderValue(hud.Opacity);
        if (_miniHudOpacityLabel != null) _miniHudOpacityLabel.Text = $" {Math.Round(hud.Opacity * 100)}%";
        if (_miniHudShowGodModeCheck != null) _miniHudShowGodModeCheck.ButtonPressed = hud.ShowGodMode;
        if (_miniHudShowInfEnergyCheck != null) _miniHudShowInfEnergyCheck.ButtonPressed = hud.ShowInfiniteEnergy;
        if (_miniHudShowOneHitKillCheck != null) _miniHudShowOneHitKillCheck.ButtonPressed = hud.ShowOneHitKill;
        if (_miniHudShowInfPotionsCheck != null) _miniHudShowInfPotionsCheck.ButtonPressed = hud.ShowInfinitePotions;
        if (_miniHudShowNoExhaustCheck != null) _miniHudShowNoExhaustCheck.ButtonPressed = hud.ShowNoExhaust;
        if (_miniHudShowInfStarsCheck != null) _miniHudShowInfStarsCheck.ButtonPressed = hud.ShowInfiniteStars;
        if (_miniHudShowKeepBlockCheck != null) _miniHudShowKeepBlockCheck.ButtonPressed = hud.ShowKeepBlock;
        if (_miniHudShowKeepEtherealCheck != null) _miniHudShowKeepEtherealCheck.ButtonPressed = hud.ShowKeepEthereal;
        if (_miniHudShowNoAfflictionsCheck != null) _miniHudShowNoAfflictionsCheck.ButtonPressed = hud.ShowNoAfflictions;
        if (_miniHudShowFreeMapNavCheck != null) _miniHudShowFreeMapNavCheck.ButtonPressed = hud.ShowFreeMapNav;
        if (_miniHudShowGameSpeedCheck != null) _miniHudShowGameSpeedCheck.ButtonPressed = hud.ShowGameSpeed;
        if (_miniHudShowEndlessLoopCheck != null) _miniHudShowEndlessLoopCheck.ButtonPressed = hud.ShowEndlessLoop;
    }

    private void UpdateCustomRunStatusPill()
    {
        if (_customRunStatusPill == null || !GodotObject.IsInstanceValid(_customRunStatusPill)
            || _customRunStatusLabel == null || !GodotObject.IsInstanceValid(_customRunStatusLabel))
        {
            return;
        }

        var modified = ConfigManager.Current.PreRunTweaks.GetModifiedCustomTweaks();
        bool isCustom = modified.Count > 0;

        var activeSnap = RunTweaksSaveManager.HasActiveRunSnapshot ? RunTweaksSaveManager.ActiveSnapshot : null;
        string activeSuffix = "";
        string activeTooltipSection = "";
        if (activeSnap?.PreRunTweaks != null)
        {
            var activeModified = activeSnap.PreRunTweaks.GetModifiedCustomTweaks();
            bool activeIsCustom = activeSnap.IsCustom || activeModified.Count > 0;
            activeSuffix = activeIsCustom
                ? $"  |  Active run: Custom{(activeModified.Count > 0 ? $" ({activeModified.Count})" : "")}"
                : "  |  Active run: Standard";

            if (activeModified.Count > 0)
            {
                activeTooltipSection = "\n\nActive run snapshot:\n• " + string.Join("\n• ", activeModified);
            }
            else if (activeSnap.IsCustom)
            {
                activeTooltipSection = "\n\nActive run snapshot: Custom (marked earlier in this run).";
            }
            else
            {
                activeTooltipSection = "\n\nActive run snapshot: Standard.";
            }
        }

        if (!isCustom)
        {
            if (_customRunStatusStyle != null)
            {
                _customRunStatusStyle.BgColor = new Color(0.07f, 0.18f, 0.11f, 0.95f);
                _customRunStatusStyle.BorderColor = new Color(0.30f, 0.82f, 0.48f, 0.90f);
            }
            _customRunStatusLabel.Text = "Standard Run — Achievements Enabled" + activeSuffix;
            _customRunStatusLabel.Modulate = new Color(0.62f, 0.96f, 0.72f);

            string tip = "All pre-run tweaks are at standard defaults.\nAchievements remain enabled." + activeTooltipSection;
            _customRunStatusPill.TooltipText = tip;
            _customRunStatusLabel.TooltipText = tip;

            if (_revertToStandardBtn != null && GodotObject.IsInstanceValid(_revertToStandardBtn))
            {
                _revertToStandardBtn.Visible = false;
                _revertToStandardBtn.Disabled = true;
            }
        }
        else
        {
            if (_customRunStatusStyle != null)
            {
                _customRunStatusStyle.BgColor = new Color(0.22f, 0.15f, 0.06f, 0.95f);
                _customRunStatusStyle.BorderColor = new Color(0.95f, 0.68f, 0.22f, 0.90f);
            }
            string noun = modified.Count == 1 ? "tweak" : "tweaks";
            _customRunStatusLabel.Text = $"Custom Run — {modified.Count} {noun} active" + activeSuffix;
            _customRunStatusLabel.Modulate = new Color(1.0f, 0.84f, 0.45f);

            string tip = "Modified tweaks marking runs as Custom:\n• " + string.Join("\n• ", modified) + activeTooltipSection;
            _customRunStatusPill.TooltipText = tip;
            _customRunStatusLabel.TooltipText = tip;

            if (_revertToStandardBtn != null && GodotObject.IsInstanceValid(_revertToStandardBtn))
            {
                _revertToStandardBtn.Visible = true;
                _revertToStandardBtn.Disabled = false;
            }
        }
    }

    private void RevertToStandardTweaks()
    {
        var tweaks = ConfigManager.Current.PreRunTweaks;
        var preResetSnap = RunTweaksSaveManager.ActiveSnapshot?.PreRunTweaks ?? tweaks;
        bool hadCustomEnergy = preResetSnap.MaxEnergy != 3 || tweaks.MaxEnergy != 3;
        float savedGameSpeed = tweaks.GameSpeedMultiplier;
        bool savedBypassTutorial = tweaks.BypassTutorialAndDiscoveryLocks;
        bool savedForceNeow = tweaks.ForceNeowBonus;

        ResetPreRunSection(finalize: false);
        ResetEndlessSection(finalize: false);
        ResetMapWeightsSection(finalize: false);
        ResetEnemyScalingSection(finalize: false);
        ResetPlayerScalingSection(finalize: false, resetGameSpeed: false);
        ResetRestRewardsShopSection(finalize: false);

        // Preserve non-custom QoL preferences (hotkeys, Mini-HUD, and Favorites are untouched).
        tweaks.GameSpeedMultiplier = savedGameSpeed;
        tweaks.BypassTutorialAndDiscoveryLocks = savedBypassTutorial;
        tweaks.ForceNeowBonus = savedForceNeow;

        SyncLiveTweaksToActiveSnapshot(tweaks);
        ConfigManager.SaveConfig();

        try
        {
            if (hadCustomEnergy)
            {
                GameHelper.SetPlayerMaxEnergy(3);
            }
            GameHelper.RescaleActiveMonstersHp();
            GameHelper.RefreshCombatIntents();
            GameHelper.RefreshAllVisibleCards();
        }
        catch { }

        LoadSettingsValues();
        UpdateCustomRunStatusPill();
        ModLogger.Info("Reverted custom-run tweaks to Standard defaults (hotkeys, Mini-HUD, Favorites, and Game Speed preserved).");
    }

    private static void SyncLiveTweaksToActiveSnapshot(PreRunTweaksConfig tweaks, bool persistToDisk = true)
    {
        var snap = RunTweaksSaveManager.ActiveSnapshot;
        if (snap?.PreRunTweaks == null) return;

        snap.PreRunTweaks.FreeMapNavigation = tweaks.FreeMapNavigation;
        snap.PreRunTweaks.EnemyHealthMultiplier = tweaks.EnemyHealthMultiplier;
        snap.PreRunTweaks.EnemyDamageMultiplier = tweaks.EnemyDamageMultiplier;
        snap.PreRunTweaks.EnemyDefendMultiplier = tweaks.EnemyDefendMultiplier;
        snap.PreRunTweaks.PlayerDamageMultiplier = tweaks.PlayerDamageMultiplier;
        snap.PreRunTweaks.PlayerDefendMultiplier = tweaks.PlayerDefendMultiplier;
        snap.PreRunTweaks.MaxEnergy = tweaks.MaxEnergy;
        snap.PreRunTweaks.OrbValueMultiplier = tweaks.OrbValueMultiplier;
        snap.PreRunTweaks.BonusOrbPassiveTriggers = tweaks.BonusOrbPassiveTriggers;
        snap.PreRunTweaks.SummonAmountMultiplier = tweaks.SummonAmountMultiplier;
        snap.PreRunTweaks.BonusCardPlayCount = tweaks.BonusCardPlayCount;
        snap.PreRunTweaks.BonusXValue = tweaks.BonusXValue;
        snap.PreRunTweaks.RestSiteHealMultiplier = tweaks.RestSiteHealMultiplier;
        snap.PreRunTweaks.CardUpgradeChanceMultiplier = tweaks.CardUpgradeChanceMultiplier;
        snap.PreRunTweaks.GuaranteedPotionDrops = tweaks.GuaranteedPotionDrops;
        snap.PreRunTweaks.CardRewardPickCount = tweaks.CardRewardPickCount;
        snap.PreRunTweaks.UnlimitedShopCardRemoval = tweaks.UnlimitedShopCardRemoval;
        snap.PreRunTweaks.AutoRefillShop = tweaks.AutoRefillShop;
        snap.PreRunTweaks.UnlimitedCardUpgrades = tweaks.UnlimitedCardUpgrades;
        snap.PreRunTweaks.GameSpeedMultiplier = tweaks.GameSpeedMultiplier;
        if (snap.PreRunTweaks.EndlessMode != null && tweaks.EndlessMode != null)
        {
            snap.PreRunTweaks.EndlessMode.Enabled = tweaks.EndlessMode.Enabled;
            snap.PreRunTweaks.EndlessMode.EnemyScalingMultiplier = tweaks.EndlessMode.EnemyScalingMultiplier;
        }
        if (RunTweaksSaveManager.IsCustomRun(snap.PreRunTweaks))
        {
            RunTweaksSaveManager.EnsureActiveRunMarkedCustomIfNeeded();
        }
        if (persistToDisk)
        {
            RunTweaksSaveManager.SaveActiveSnapshot();
        }
    }
}
