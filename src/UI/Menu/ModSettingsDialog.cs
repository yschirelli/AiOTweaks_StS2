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

/// <summary>
/// Tabbed Mod Settings & Sandbox Dialog invoked via F3 (or configured GUI overlay hotkey).
/// </summary>
public partial class ModSettingsDialog : CanvasLayer
{
    private static ModSettingsDialog? _instance;
    public static ModSettingsDialog? Instance => _instance;

    public static bool IsDialogOpen()
    {
        return _instance != null && GodotObject.IsInstanceValid(_instance._dialogPanel) && _instance._dialogPanel?.Visible == true;
    }

    public static bool IsAssigningHotkey()
    {
        return _instance != null && _instance._activeAssignButton != null;
    }

    public static Control? CreateFormattedTooltip(string forText)
    {
        if (string.IsNullOrWhiteSpace(forText))
            return null;

        var panel = new PanelContainer();
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.08f, 0.10f, 0.14f, 0.98f),
            BorderColor = new Color(0.35f, 0.42f, 0.55f, 0.9f),
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            BorderWidthTop = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5,
            CornerRadiusBottomLeft = 5,
            CornerRadiusBottomRight = 5,
            ContentMarginLeft = 12,
            ContentMarginRight = 12,
            ContentMarginTop = 10,
            ContentMarginBottom = 10
        };
        panel.AddThemeStyleboxOverride("panel", style);

        var rtl = new RichTextLabel
        {
            BbcodeEnabled = true,
            Text = GameHelper.FormatBbCodeForGodot(forText),
            FitContent = true,
            ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(340, 0),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        panel.AddChild(rtl);
        return panel;
    }

    private ColorRect? _backdrop;
    private PanelContainer? _dialogPanel;
    private Control? _activeModalOverlay;
    private TabContainer? _tabs;

    private static Texture2D? _confirmWarnIcon;
    private static Texture2D? _confirmInfoIcon;

    private bool _isDragging = false;
    private Vector2 _dragOffset;

    private bool _isResizing = false;
    private Vector2 _resizeStartMousePos;
    private Vector2 _resizeStartPanelSize;
    private bool _hasUserAdjustedLayout = false;

    private Button? _consoleHotkeyBtn;
    private Button? _guiHotkeyBtn;
    private Button? _quickGodModeBtn;
    private Button? _quickKillEnemiesBtn;
    private Button? _quickOpenShopBtn;
    private Button? _quickInfEnergyBtn;
    private Button? _quickOneHitKillBtn;
    private Button? _quickFreeMapNavBtn;
    private Button? _quickEndTurnBtn;
    private Button? _quickGameSpeedBtn;
    private CheckBox? _showConsoleOnStartCheck;

    private string _consoleHotkeyVal = GeneralConfig.DefaultConsoleHotkey;
    private string _guiHotkeyVal = GeneralConfig.DefaultGuiOverlayHotkey;
    private string _quickGodModeVal = "";
    private string _quickKillEnemiesVal = "";
    private string _quickOpenShopVal = "";
    private string _quickInfEnergyVal = "";
    private string _quickOneHitKillVal = "";
    private string _quickFreeMapNavVal = "";
    private string _quickEndTurnVal = "";
    private string _quickGameSpeedVal = "";

    private OptionButton? _presetOptionButton;
    private LineEdit? _presetNameInput;
    private Button? _loadPresetBtn;
    private Button? _deletePresetBtn;

    private Button? _activeAssignButton;
    private Action<string>? _activeAssignCallback;
    private string? _previousAssignVal;
    private string _activeFallbackDefault = "";

    private HSlider? _goldSlider;
    private HSlider? _shopDiscountSlider;
    private HSlider? _eliteSlider;
    private HSlider? _shopSlider;
    private HSlider? _eventSlider;
    private HSlider? _restSlider;
    private HSlider? _combatSlider;
    private HSlider? _treasureSlider;
    private SpinBox? _cardRewardSpin;
    private SpinBox? _bonusGoldSpin;
    private SpinBox? _bonusHpSpin;
    private SpinBox? _mapRoomCountSpin;
    private Label? _mapRoomWarningLabel;
    private Button? _preRunResetBtn;
    private Button? _weightsResetBtn;
    private Button? _randomSeedBtn;
    private Button? _clearSeedBtn;
    private CheckBox? _forceNeowCheck;
    private bool _isLoadingSettings = false;
    private Label? _tweaksRunLockNoticeLabel;
    private PanelContainer? _tweaksRunLockNoticeContainer;

    private HSlider? _playerDmgSlider;
    private HSlider? _playerDefSlider;
    private SpinBox? _maxEnergySpin;
    private HSlider? _gameSpeedSlider;
    private HSlider? _orbValueSlider;
    private SpinBox? _bonusOrbPassiveSpin;
    private HSlider? _summonAmountSlider;
    private SpinBox? _bonusCardPlaySpin;
    private SpinBox? _bonusXValueSpin;

    private HSlider? _restHealSlider;
    private HSlider? _cardUpgradeChanceSlider;
    private CheckBox? _guaranteedPotionsCheck;
    private SpinBox? _cardRewardPickSpin;
    private CheckBox? _unlimitedShopRemovalCheck;
    private CheckBox? _autoRefillShopCheck;
    private CheckBox? _unlimitedCardUpgradesCheck;

    private HSlider? _enemyHpSlider;
    private HSlider? _enemyDmgSlider;
    private HSlider? _enemyDefSlider;
    private CheckBox? _endlessModeCheck;
    private SpinBox? _endlessMultiplierSpin;
    private CheckBox? _freeMapNavCheck;
    private CheckBox? _allowMultipleRelicsCheck;
    private SpinBox? _potionSlotsPreRunSpin;
    private LineEdit? _customSeedInput;
    private Label? _seedStatusLabel;
    private Label? _activeRunSeedLabel;
    private CheckBox? _bypassTutorialCheck;

    private CheckBox? _godModeCheck;
    private CheckBox? _infEnergyCheck;
    private CheckBox? _oneHitKillCheck;
    private CheckBox? _infPotionsCheck;
    private CheckBox? _noExhaustCheck;
    private CheckBox? _infStarsCheck;
    private CheckBox? _keepBlockCheck;
    private CheckBox? _noEtherealExhaustCheck;
    private CheckBox? _noCardAfflictionsCheck;
    private SpinBox? _bonusDrawSpin;

    private GridContainer? _deckGrid;
    private GridContainer? _handGrid;
    private GridContainer? _drawGrid;
    private GridContainer? _discardGrid;
    private GridContainer? _exhaustGrid;
    private Label? _deckTitleLabel;
    private Label? _handTitleLabel;
    private Label? _drawTitleLabel;
    private Label? _discardTitleLabel;
    private Label? _exhaustTitleLabel;
    private System.Collections.Generic.List<ItemEntry> _availableCardEntries = new();

    private GridContainer? _activeRelicsGrid;
    private System.Collections.Generic.List<ItemEntry> _availableRelicEntries = new();

    private GridContainer? _activePotionsGrid;
    private System.Collections.Generic.List<ItemEntry> _availablePotionEntries = new();
    private SpinBox? _potionSlotsSpin;
    private SpinBox? _playerPotionSlotSpin;

    private GridContainer? _playerActiveStatusesGrid;
    private System.Collections.Generic.List<ItemEntry> _availablePlayerStatusEntries = new();
    private SpinBox? _playerStatusAmountSpin;

    private OptionButton? _enemyOptionButton;
    private GridContainer? _enemyActiveStatusesGrid;
    private System.Collections.Generic.List<ItemEntry> _availableEnemyStatusEntries = new();
    private SpinBox? _enemyStatusAmountSpin;
    private Label? _enemyStatusNoticeLabel;

    private SpinBox? _goldAmountSpin;
    private SpinBox? _currentHpAmountSpin;
    private SpinBox? _damageAmountSpin;
    private SpinBox? _maxHpAmountSpin;
    private Label? _eventOverrideLabel;
    private bool _isUiBuilt = false;
    private bool _deckRefreshPending = false;
    private bool _relicsRefreshPending = false;
    private bool _potionsRefreshPending = false;
    private bool _statusesRefreshPending = false;

    public override void _Ready()
    {
        _instance = this;
        ProcessMode = ProcessModeEnum.Always;
        Layer = 130;

        CardDirector.OnDeckChanged += OnDeckModified;
        RelicDirector.OnRelicsChanged += OnRelicsModified;
        PotionDirector.OnPotionsChanged += OnPotionsModified;
        PotionDirector.OnPotionSlotsChanged += OnPotionSlotsModified;
        StatusDirector.OnStatusesChanged += OnStatusesModified;
        if (ConfigManager.Current.UI.MenuPosX.HasValue || ConfigManager.Current.UI.MenuPosY.HasValue ||
            ConfigManager.Current.UI.MenuWidth.HasValue || ConfigManager.Current.UI.MenuHeight.HasValue)
        {
            _hasUserAdjustedLayout = true;
        }
    }

    private void EnsureDialogBuilt()
    {
        if (_isUiBuilt) return;
        SetupDialogUI();
        LoadSettingsValues();
        HideDialog();
        _isUiBuilt = true;
    }

    public void RefreshTab(long tabIdx)
    {
        if (_dialogPanel == null || !_dialogPanel.Visible) return;
        if (tabIdx == 0) RefreshRealTimeRelicTabs();
        else if (tabIdx == 1) RefreshRealTimeCardTabs();
        else if (tabIdx == 2) RefreshRealTimePotionTabs();
        else if (tabIdx == 4) RefreshRealTimeStatusTabs();
    }

    private void OnDeckModified()
    {
        if (!_deckRefreshPending && _dialogPanel != null && _dialogPanel.Visible && _tabs?.CurrentTab == 1)
        {
            _deckRefreshPending = true;
            CallDeferred(nameof(RefreshRealTimeCardTabs));
        }
    }

    private void OnRelicsModified()
    {
        if (!_relicsRefreshPending && _dialogPanel != null && _dialogPanel.Visible && _tabs?.CurrentTab == 0)
        {
            _relicsRefreshPending = true;
            CallDeferred(nameof(RefreshRealTimeRelicTabs));
        }
    }

    private void OnPotionsModified()
    {
        if (!_potionsRefreshPending && _dialogPanel != null && _dialogPanel.Visible && _tabs?.CurrentTab == 2)
        {
            _potionsRefreshPending = true;
            CallDeferred(nameof(RefreshRealTimePotionTabs));
        }
    }

    private void OnPotionSlotsModified(int slots)
    {
        if (!_isUiBuilt) return;
        if (_potionSlotsSpin != null && (int)_potionSlotsSpin.Value != slots)
        {
            _potionSlotsSpin.SetValueNoSignal(slots);
        }
        if (_playerPotionSlotSpin != null && (int)_playerPotionSlotSpin.Value != slots)
        {
            _playerPotionSlotSpin.SetValueNoSignal(slots);
        }
        if (!RunTweaksSaveManager.HasActiveRunSnapshot && _potionSlotsPreRunSpin != null && (int)_potionSlotsPreRunSpin.Value != slots)
        {
            _potionSlotsPreRunSpin.SetValueNoSignal(slots);
        }
        if (!_potionsRefreshPending && _dialogPanel != null && _dialogPanel.Visible && _tabs?.CurrentTab == 2)
        {
            _potionsRefreshPending = true;
            CallDeferred(nameof(RefreshRealTimePotionTabs));
        }
    }

    private void OnStatusesModified()
    {
        if (!_statusesRefreshPending && _dialogPanel != null && _dialogPanel.Visible && _tabs?.CurrentTab == 4)
        {
            _statusesRefreshPending = true;
            CallDeferred(nameof(RefreshRealTimeStatusTabs));
        }
    }

    private void OnForcedEventChanged(string? eventId)
    {
        if (!_isUiBuilt) return;
        if (_eventOverrideLabel != null && GodotObject.IsInstanceValid(_eventOverrideLabel))
        {
            if (string.IsNullOrEmpty(eventId))
            {
                _eventOverrideLabel.Text = "None";
            }
            else
            {
                var info = GameHelper.GetAllEventInfos().FirstOrDefault(e => e.Id.Equals(eventId, StringComparison.OrdinalIgnoreCase));
                _eventOverrideLabel.Text = info != null ? $"{info.DisplayName} [{info.Id}]" : eventId;
            }
        }
    }

    public override void _ExitTree()
    {
        UpdateBlockingState(false);
        CardDirector.OnDeckChanged -= OnDeckModified;
        RelicDirector.OnRelicsChanged -= OnRelicsModified;
        PotionDirector.OnPotionsChanged -= OnPotionsModified;
        PotionDirector.OnPotionSlotsChanged -= OnPotionSlotsModified;
        StatusDirector.OnStatusesChanged -= OnStatusesModified;
        EventDirector.OnForcedEventChanged -= OnForcedEventChanged;
        if (_instance == this) _instance = null;
    }

    public override void _Input(InputEvent @event)
    {
        bool isDialogOpen = _dialogPanel != null && _dialogPanel.Visible;

        if (isDialogOpen && _activeAssignButton != null)
        {
            if (@event is InputEventMouseButton mouseEv && mouseEv.Pressed)
            {
                if (mouseEv.ButtonIndex is MouseButton.Xbutton1 or MouseButton.Xbutton2 or MouseButton.Middle)
                {
                    string? mouseName = GameHelper.GetMouseButtonCanonicalName(mouseEv.ButtonIndex);
                    if (!string.IsNullOrEmpty(mouseName))
                    {
                        CompleteHotkeyAssignment(mouseName);
                        GetViewport().SetInputAsHandled();
                        return;
                    }
                }
                else if (mouseEv.ButtonIndex == MouseButton.Right)
                {
                    CancelHotkeyAssignment();
                    GetViewport().SetInputAsHandled();
                    return;
                }
            }
            else if (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo)
            {
                if (keyEvent.Keycode == Key.Escape)
                {
                    CancelHotkeyAssignment();
                    GetViewport().SetInputAsHandled();
                    return;
                }
                if (keyEvent.Keycode is Key.Backspace or Key.Delete)
                {
                    CompleteHotkeyAssignment("");
                    GetViewport().SetInputAsHandled();
                    return;
                }
                if (IsModifierKey(keyEvent.Keycode))
                {
                    GetViewport().SetInputAsHandled();
                    return;
                }

                Key key = keyEvent.Keycode != Key.None ? keyEvent.Keycode : keyEvent.PhysicalKeycode;
                string keyName = key.ToString();
                CompleteHotkeyAssignment(keyName);
                GetViewport().SetInputAsHandled();
                return;
            }
        }
        else if (isDialogOpen && _activeAssignButton == null)
        {
            if (@event is InputEventMouseButton mouseEv && mouseEv.Pressed)
            {
                string guiKey = !string.IsNullOrWhiteSpace(ConfigManager.Current.General.GuiOverlayHotkey) && !ConfigManager.Current.General.GuiOverlayHotkey.Equals("None", StringComparison.OrdinalIgnoreCase)
                    ? ConfigManager.Current.General.GuiOverlayHotkey
                    : GeneralConfig.DefaultGuiOverlayHotkey;
                if (GameHelper.IsMouseButtonMatch(mouseEv, guiKey))
                {
                    ToggleDialog();
                    GetViewport().SetInputAsHandled();
                    return;
                }
            }
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        bool isDialogOpen = _dialogPanel != null && _dialogPanel.Visible;

        if (@event is InputEventMouseButton mouseEv && !mouseEv.Pressed && mouseEv.ButtonIndex == MouseButton.Left)
        {
            _isDragging = false;
            _isResizing = false;
        }

        if (isDialogOpen && _activeAssignButton != null)
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo)
        {
            string guiKey = !string.IsNullOrWhiteSpace(ConfigManager.Current.General.GuiOverlayHotkey) && !ConfigManager.Current.General.GuiOverlayHotkey.Equals("None", StringComparison.OrdinalIgnoreCase)
                ? ConfigManager.Current.General.GuiOverlayHotkey
                : GeneralConfig.DefaultGuiOverlayHotkey;
            if (GameHelper.IsKeyMatch(keyEvent, guiKey))
            {
                if (!isDialogOpen && (!(ConfigManager.Current?.General?.Enabled ?? true) || Overlay.DebugConsole.IsConsoleVisible))
                {
                    return;
                }
                ToggleDialog();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (isDialogOpen && keyEvent.Keycode == Key.Escape)
            {
                if (_activeModalOverlay != null && GodotObject.IsInstanceValid(_activeModalOverlay))
                {
                    CloseActiveModal();
                }
                else
                {
                    CloseDialog();
                }
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        if (isDialogOpen)
        {
            GetViewport().SetInputAsHandled();
        }
    }

    public static void ShowDialog()
    {
        if (_instance != null && GodotObject.IsInstanceValid(_instance))
        {
            _instance.OpenDialog();
        }
    }

    public static void HideDialog()
    {
        if (_instance != null && GodotObject.IsInstanceValid(_instance))
        {
            _instance.CloseDialog();
        }
    }

    public static void ToggleDialog()
    {
        if (_instance != null && GodotObject.IsInstanceValid(_instance))
        {
            if (_instance._dialogPanel != null && GodotObject.IsInstanceValid(_instance._dialogPanel) && _instance._dialogPanel.Visible)
            {
                _instance.CloseDialog();
            }
            else
            {
                _instance.OpenDialog();
            }
        }
    }

    public static void ResetWindowLayout()
    {
        ConfigManager.Current.UI.MenuPosX = null;
        ConfigManager.Current.UI.MenuPosY = null;
        ConfigManager.Current.UI.MenuWidth = null;
        ConfigManager.Current.UI.MenuHeight = null;
        ConfigManager.SaveConfig();
        if (_instance != null && GodotObject.IsInstanceValid(_instance))
        {
            _instance._hasUserAdjustedLayout = false;
            if (_instance._isUiBuilt && _instance._dialogPanel != null && GodotObject.IsInstanceValid(_instance._dialogPanel))
            {
                _instance.ApplyOrRestoreWindowLayout();
            }
        }
        ModLogger.Info("ModSettingsDialog: GUI window position and size reset to defaults.");
    }

    public void OpenDialog()
    {
        try
        {
            ModLogger.Verbose("ModSettingsDialog", "OpenDialog called. Loading settings values and computing run status...");
            EnsureDialogBuilt();
            if (_dialogPanel != null && GodotObject.IsInstanceValid(_dialogPanel))
            {
                LoadSettingsValues();
                if (_backdrop != null && GodotObject.IsInstanceValid(_backdrop)) _backdrop.Visible = true;
                _dialogPanel.Visible = true;
                ApplyOrRestoreWindowLayout();
                
                bool inRun = GameHelper.GetActivePlayer() != null;
                ModLogger.Verbose("ModSettingsDialog", $"Player inRun status: {inRun}");
                if (_tabs != null && GodotObject.IsInstanceValid(_tabs))
                {
                    int tweaksIdx = 5;
                    _tabs.SetTabDisabled(tweaksIdx, false);
                }
                UpdateTweaksRunLockState(inRun);
                _syncDefaultCardPoolFilter?.Invoke();

                UpdateBlockingState(true);
                RefreshTab(_tabs?.CurrentTab ?? 0);
            }
        }
        catch (Exception ex)
        {
            ModLogger.Error("ModSettingsDialog: Error in OpenDialog", ex);
        }
    }

    public void CloseDialog()
    {
        if (!_isUiBuilt || _dialogPanel == null || !GodotObject.IsInstanceValid(_dialogPanel) || !_dialogPanel.Visible)
        {
            return;
        }

        ModLogger.Verbose("ModSettingsDialog", "CloseDialog called.");
        CloseActiveModal();
        _isDragging = false;
        _isResizing = false;

        try
        {
            CancelHotkeyAssignment();
        }
        catch (Exception ex)
        {
            ModLogger.Error("ModSettingsDialog: Error in CancelHotkeyAssignment during CloseDialog.", ex);
        }

        try
        {
            SaveSettingsValues();
        }
        catch (Exception ex)
        {
            ModLogger.Error("ModSettingsDialog: Error in SaveSettingsValues during CloseDialog.", ex);
        }
        finally
        {
            if (_dialogPanel != null && GodotObject.IsInstanceValid(_dialogPanel))
            {
                _dialogPanel.Visible = false;
            }
            if (_backdrop != null && GodotObject.IsInstanceValid(_backdrop))
            {
                _backdrop.Visible = false;
            }
            UpdateBlockingState(false);
        }
    }

    private void UpdateBlockingState(bool block)
    {
        try
        {
            var hotkeyManager = NGame.Instance?.HotkeyManager;
            if (hotkeyManager != null && GodotObject.IsInstanceValid(hotkeyManager))
            {
                var targetNode = (Node?)_dialogPanel ?? this;
                if (block)
                {
                    hotkeyManager.AddBlockingScreen(targetNode);
                    ModLogger.Debug("ModSettingsDialog: In-game hotkey input disabled while settings dialog is open.");
                }
                else
                {
                    hotkeyManager.RemoveBlockingScreen(targetNode);
                    ModLogger.Debug("ModSettingsDialog: In-game hotkey input restored.");
                }
            }
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"ModSettingsDialog UpdateBlockingState note: {ex.Message}");
        }
    }

    internal static Theme CreateModTheme()
    {
        var theme = new Theme();

        static StyleBoxFlat MakeBox(Color bg, Color border, int radius = 4, int padX = 10, int padY = 5, int borderW = 1) => new()
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthBottom = borderW,
            BorderWidthLeft = borderW,
            BorderWidthRight = borderW,
            BorderWidthTop = borderW,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            ContentMarginLeft = padX,
            ContentMarginRight = padX,
            ContentMarginTop = padY,
            ContentMarginBottom = padY
        };

        var panelStyle = MakeBox(new Color(0.06f, 0.07f, 0.10f, 0.96f), new Color(0.22f, 0.30f, 0.44f, 0.9f), radius: 8, padX: 12, padY: 10);
        panelStyle.ShadowColor = new Color(0, 0, 0, 0.65f);
        panelStyle.ShadowSize = 10;
        theme.SetStylebox("panel", "PanelContainer", panelStyle);

        var btnNormal = MakeBox(new Color(0.14f, 0.17f, 0.24f, 0.95f), new Color(0.28f, 0.36f, 0.50f, 0.85f), radius: 4, padX: 10, padY: 5);
        var btnHover = MakeBox(new Color(0.19f, 0.24f, 0.34f, 0.98f), new Color(0.35f, 0.78f, 1.0f, 0.95f), radius: 4, padX: 10, padY: 5);
        var btnPressed = MakeBox(new Color(0.10f, 0.13f, 0.19f, 1.0f), new Color(0.45f, 0.88f, 1.0f, 1.0f), radius: 4, padX: 10, padY: 5);
        var btnDisabled = MakeBox(new Color(0.10f, 0.11f, 0.15f, 0.65f), new Color(0.20f, 0.22f, 0.28f, 0.45f), radius: 4, padX: 10, padY: 5);
        var btnFocus = MakeBox(new Color(0, 0, 0, 0), new Color(0.35f, 0.85f, 1.0f, 0.7f), radius: 4, padX: 10, padY: 5);

        foreach (string controlType in new[] { "Button", "OptionButton", "MenuButton" })
        {
            theme.SetStylebox("normal", controlType, btnNormal);
            theme.SetStylebox("hover", controlType, btnHover);
            theme.SetStylebox("pressed", controlType, btnPressed);
            theme.SetStylebox("disabled", controlType, btnDisabled);
            theme.SetStylebox("focus", controlType, btnFocus);
            theme.SetColor("font_color", controlType, new Color(0.92f, 0.95f, 0.98f, 1f));
            theme.SetColor("font_hover_color", controlType, Colors.White);
            theme.SetColor("font_pressed_color", controlType, new Color(0.55f, 0.90f, 1.0f, 1f));
            theme.SetColor("font_focus_color", controlType, Colors.White);
            theme.SetColor("font_disabled_color", controlType, new Color(0.43f, 0.46f, 0.52f, 0.8f));
        }
        theme.SetConstant("h_separation", "Button", 6);

        var inputNormal = MakeBox(new Color(0.08f, 0.09f, 0.13f, 0.98f), new Color(0.25f, 0.32f, 0.45f, 0.9f), radius: 4, padX: 8, padY: 5);
        var inputFocus = MakeBox(new Color(0.09f, 0.11f, 0.16f, 1.0f), new Color(0.35f, 0.85f, 1.0f, 0.95f), radius: 4, padX: 8, padY: 5);
        var inputReadOnly = MakeBox(new Color(0.07f, 0.08f, 0.11f, 0.75f), new Color(0.18f, 0.21f, 0.28f, 0.6f), radius: 4, padX: 8, padY: 5);
        theme.SetStylebox("normal", "LineEdit", inputNormal);
        theme.SetStylebox("focus", "LineEdit", inputFocus);
        theme.SetStylebox("read_only", "LineEdit", inputReadOnly);
        theme.SetColor("font_color", "LineEdit", new Color(0.93f, 0.96f, 1.0f, 1f));
        theme.SetColor("font_placeholder_color", "LineEdit", new Color(0.50f, 0.55f, 0.65f, 0.8f));
        theme.SetColor("font_uneditable_color", "LineEdit", new Color(0.52f, 0.56f, 0.64f, 0.8f));
        theme.SetColor("caret_color", "LineEdit", new Color(0.40f, 0.88f, 1.0f, 1f));
        theme.SetColor("selection_color", "LineEdit", new Color(0.22f, 0.50f, 0.78f, 0.6f));

        var popupPanel = MakeBox(new Color(0.08f, 0.10f, 0.14f, 0.98f), new Color(0.30f, 0.45f, 0.68f, 0.95f), radius: 5, padX: 6, padY: 6);
        var popupHover = MakeBox(new Color(0.18f, 0.27f, 0.40f, 0.95f), new Color(0.35f, 0.78f, 1.0f, 0.75f), radius: 3, padX: 6, padY: 4);
        theme.SetStylebox("panel", "PopupMenu", popupPanel);
        theme.SetStylebox("hover", "PopupMenu", popupHover);
        theme.SetColor("font_color", "PopupMenu", new Color(0.92f, 0.95f, 0.98f, 1f));
        theme.SetColor("font_hover_color", "PopupMenu", Colors.White);
        theme.SetColor("font_disabled_color", "PopupMenu", new Color(0.45f, 0.48f, 0.55f, 0.75f));

        var tabPanel = MakeBox(new Color(0.07f, 0.08f, 0.12f, 0.90f), new Color(0.20f, 0.26f, 0.36f, 0.85f), radius: 6, padX: 10, padY: 10);
        var tabSelected = MakeBox(new Color(0.13f, 0.17f, 0.25f, 0.98f), new Color(0.30f, 0.50f, 0.75f, 0.9f), radius: 4, padX: 12, padY: 6);
        var tabUnselected = MakeBox(new Color(0.09f, 0.10f, 0.15f, 0.85f), new Color(0.18f, 0.22f, 0.30f, 0.65f), radius: 4, padX: 12, padY: 6);
        var tabHovered = MakeBox(new Color(0.13f, 0.16f, 0.23f, 0.95f), new Color(0.32f, 0.65f, 0.90f, 0.85f), radius: 4, padX: 12, padY: 6);
        var tabDisabled = MakeBox(new Color(0.07f, 0.08f, 0.11f, 0.6f), new Color(0.15f, 0.17f, 0.22f, 0.4f), radius: 4, padX: 12, padY: 6);
        theme.SetStylebox("panel", "TabContainer", tabPanel);
        foreach (string tabType in new[] { "TabContainer", "TabBar" })
        {
            theme.SetStylebox("tab_selected", tabType, tabSelected);
            theme.SetStylebox("tab_unselected", tabType, tabUnselected);
            theme.SetStylebox("tab_hovered", tabType, tabHovered);
            theme.SetStylebox("tab_disabled", tabType, tabDisabled);
            theme.SetStylebox("tab_focus", tabType, btnFocus);
            theme.SetColor("font_selected_color", tabType, Colors.White);
            theme.SetColor("font_unselected_color", tabType, new Color(0.68f, 0.74f, 0.84f, 0.9f));
            theme.SetColor("font_hovered_color", tabType, new Color(0.90f, 0.96f, 1.0f, 1f));
            theme.SetColor("font_disabled_color", tabType, new Color(0.42f, 0.45f, 0.50f, 0.7f));
            theme.SetConstant("icon_max_width", tabType, 16);
        }

        var checkNormal = MakeBox(new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), radius: 4, padX: 6, padY: 4, borderW: 0);
        var checkHover = MakeBox(new Color(0.14f, 0.18f, 0.26f, 0.55f), new Color(0.28f, 0.48f, 0.70f, 0.45f), radius: 4, padX: 6, padY: 4);
        theme.SetStylebox("normal", "CheckBox", checkNormal);
        theme.SetStylebox("hover", "CheckBox", checkHover);
        theme.SetStylebox("pressed", "CheckBox", checkNormal);
        theme.SetStylebox("hover_pressed", "CheckBox", checkHover);
        theme.SetStylebox("disabled", "CheckBox", checkNormal);
        theme.SetStylebox("focus", "CheckBox", checkHover);
        theme.SetColor("font_color", "CheckBox", new Color(0.90f, 0.94f, 0.98f, 1f));
        theme.SetColor("font_hover_color", "CheckBox", Colors.White);
        theme.SetColor("font_pressed_color", "CheckBox", new Color(0.65f, 0.94f, 1.0f, 1f));
        theme.SetColor("font_hover_pressed_color", "CheckBox", new Color(0.75f, 0.96f, 1.0f, 1f));
        theme.SetColor("font_disabled_color", "CheckBox", new Color(0.45f, 0.48f, 0.54f, 0.75f));

        static ImageTexture CreateCheckBoxIcon(bool isChecked, bool disabled)
        {
            const int size = 16;
            var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
            Color fill = isChecked
                ? (disabled ? new Color(0.14f, 0.30f, 0.40f, 0.65f) : new Color(0.13f, 0.48f, 0.66f, 1f))
                : (disabled ? new Color(0.08f, 0.10f, 0.14f, 0.65f) : new Color(0.09f, 0.11f, 0.15f, 1f));
            Color border = isChecked
                ? (disabled ? new Color(0.26f, 0.46f, 0.58f, 0.65f) : new Color(0.40f, 0.88f, 1.0f, 1f))
                : (disabled ? new Color(0.22f, 0.25f, 0.32f, 0.65f) : new Color(0.33f, 0.42f, 0.55f, 1f));

            img.Fill(fill);
            for (int i = 0; i < size; i++)
            {
                img.SetPixel(i, 0, border);
                img.SetPixel(i, size - 1, border);
                img.SetPixel(0, i, border);
                img.SetPixel(size - 1, i, border);
            }

            if (isChecked)
            {
                Color tick = disabled ? new Color(0.70f, 0.76f, 0.82f, 0.7f) : Colors.White;
                (int X, int Y)[] pts =
                [
                    (3, 8), (4, 9), (5, 10), (6, 11),
                    (7, 10), (8, 9), (9, 8), (10, 7), (11, 6), (12, 5)
                ];
                foreach (var (x, y) in pts)
                {
                    img.SetPixel(x, y, tick);
                    img.SetPixel(x, y - 1, tick);
                }
            }

            return ImageTexture.CreateFromImage(img);
        }

        theme.SetIcon("checked", "CheckBox", CreateCheckBoxIcon(true, false));
        theme.SetIcon("unchecked", "CheckBox", CreateCheckBoxIcon(false, false));
        theme.SetIcon("checked_disabled", "CheckBox", CreateCheckBoxIcon(true, true));
        theme.SetIcon("unchecked_disabled", "CheckBox", CreateCheckBoxIcon(false, true));
        theme.SetConstant("h_separation", "CheckBox", 8);

        var scrollTrack = MakeBox(new Color(0.06f, 0.07f, 0.10f, 0.85f), new Color(0.15f, 0.18f, 0.24f, 0.5f), radius: 4, padX: 2, padY: 2);
        var grabber = MakeBox(new Color(0.26f, 0.34f, 0.48f, 0.85f), new Color(0.35f, 0.46f, 0.64f, 0.9f), radius: 4, padX: 2, padY: 2);
        var grabberHover = MakeBox(new Color(0.34f, 0.58f, 0.82f, 0.95f), new Color(0.45f, 0.82f, 1.0f, 0.95f), radius: 4, padX: 2, padY: 2);
        var grabberPressed = MakeBox(new Color(0.38f, 0.75f, 0.98f, 1.0f), new Color(0.60f, 0.92f, 1.0f, 1.0f), radius: 4, padX: 2, padY: 2);
        foreach (string sbType in new[] { "VScrollBar", "HScrollBar" })
        {
            theme.SetStylebox("scroll", sbType, scrollTrack);
            theme.SetStylebox("grabber", sbType, grabber);
            theme.SetStylebox("grabber_highlight", sbType, grabberHover);
            theme.SetStylebox("grabber_pressed", sbType, grabberPressed);
        }

        var tooltipStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.06f, 0.07f, 0.10f, 0.98f),
            BorderColor = new Color(0.35f, 0.6f, 0.95f, 0.9f),
            BorderWidthBottom = 1,
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            BorderWidthTop = 1,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            ContentMarginBottom = 10,
            ContentMarginLeft = 12,
            ContentMarginRight = 12,
            ContentMarginTop = 10,
            ShadowColor = new Color(0, 0, 0, 0.85f),
            ShadowSize = 6
        };

        theme.SetStylebox("panel", "TooltipPanel", tooltipStyle);
        theme.SetColor("font_color", "TooltipLabel", new Color(0.95f, 0.95f, 0.98f, 1f));
        theme.SetColor("font_shadow_color", "TooltipLabel", new Color(0, 0, 0, 0.95f));
        theme.SetConstant("shadow_offset_x", "TooltipLabel", 1);
        theme.SetConstant("shadow_offset_y", "TooltipLabel", 1);
        theme.SetConstant("font_size", "TooltipLabel", 14);

        return theme;
    }

    private void ApplyOrRestoreWindowLayout()
    {
        if (_dialogPanel == null || !GodotObject.IsInstanceValid(_dialogPanel)) return;

        Vector2 viewportSize = GetViewport()?.GetVisibleRect().Size ?? new Vector2(1920, 1080);
        if (viewportSize.X <= 200 || viewportSize.Y <= 200)
        {
            try
            {
                var winSize = DisplayServer.WindowGetSize();
                if (winSize.X > 200 && winSize.Y > 200)
                {
                    viewportSize = new Vector2(winSize.X, winSize.Y);
                }
                else
                {
                    viewportSize = new Vector2(1920, 1080);
                }
            }
            catch
            {
                viewportSize = new Vector2(1920, 1080);
            }
        }

        // Proportional initial size: 85% width, 85% height of active game resolution
        float propWidth = Mathf.Clamp(viewportSize.X * 0.85f, 650f, Math.Max(650f, viewportSize.X - 40f));
        float propHeight = Mathf.Clamp(viewportSize.Y * 0.85f, 450f, Math.Max(450f, viewportSize.Y - 40f));
        float propX = Math.Max(0f, (viewportSize.X - propWidth) / 2f);
        float propY = Math.Max(0f, (viewportSize.Y - propHeight) / 2f);

        var uiCfg = ConfigManager.Current.UI;
        float width = (uiCfg.MenuWidth.HasValue && uiCfg.MenuWidth.Value >= 200f) ? uiCfg.MenuWidth.Value : propWidth;
        float height = (uiCfg.MenuHeight.HasValue && uiCfg.MenuHeight.Value >= 200f) ? uiCfg.MenuHeight.Value : propHeight;

        width = Mathf.Clamp(width, 650f, viewportSize.X);
        height = Mathf.Clamp(height, 450f, viewportSize.Y);

        float posX = uiCfg.MenuPosX.HasValue ? uiCfg.MenuPosX.Value : propX;
        float posY = uiCfg.MenuPosY.HasValue ? uiCfg.MenuPosY.Value : propY;

        posX = Mathf.Clamp(posX, 0f, Math.Max(0f, viewportSize.X - width));
        posY = Mathf.Clamp(posY, 0f, Math.Max(0f, viewportSize.Y - height));

        _dialogPanel.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        _dialogPanel.ResetSize();
        _dialogPanel.Position = new Vector2(posX, posY);
        _dialogPanel.Size = new Vector2(width, height);
    }

    private void SetupDialogUI()
    {
        _backdrop = new ColorRect
        {
            Name = "Backdrop",
            Color = new Color(0, 0, 0, 0.45f),
            Visible = false
        };
        _backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _backdrop.GuiInput += @event =>
        {
            if (@event is InputEventMouseButton mouse && mouse.Pressed && mouse.ButtonIndex == MouseButton.Left)
            {
                CloseDialog();
            }
        };
        AddChild(_backdrop);

        _dialogPanel = new PanelContainer
        {
            Name = "DialogPanel",
            Theme = CreateModTheme(),
            Visible = false,
            CustomMinimumSize = new Vector2(650, 450)
        };
        _dialogPanel.SetAnchorsPreset(Control.LayoutPreset.TopLeft);

        var contentVBox = new VBoxContainer 
        { 
            Name = "ContentBox",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        contentVBox.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _dialogPanel.AddChild(contentVBox);

        var header = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseDefaultCursorShape = Control.CursorShape.Move,
            TooltipText = "Drag to move"
        };
        header.GuiInput += @event =>
        {
            if (@event is InputEventMouseButton mouse)
            {
                if (mouse.ButtonIndex == MouseButton.Left)
                {
                    if (mouse.Pressed)
                    {
                        _isDragging = true;
                        _dragOffset = mouse.GlobalPosition - (_dialogPanel?.Position ?? Vector2.Zero);
                    }
                    else
                    {
                        _isDragging = false;
                    }
                }
            }
            else if (@event is InputEventMouseMotion motion && _isDragging && _dialogPanel != null)
            {
                _hasUserAdjustedLayout = true;
                Vector2 newPos = motion.GlobalPosition - _dragOffset;
                Vector2 viewportSize = GetViewport()?.GetVisibleRect().Size ?? new Vector2(1920, 1080);
                float maxX = Math.Max(0f, viewportSize.X - _dialogPanel.Size.X);
                float maxY = Math.Max(0f, viewportSize.Y - _dialogPanel.Size.Y);
                _dialogPanel.Position = new Vector2(Mathf.Clamp(newPos.X, 0f, maxX), Mathf.Clamp(newPos.Y, 0f, maxY));
            }
        };

#if DEBUG
        string titleText = $"  AIOTweaks v{ModEntry.GetVersionString()} (DEBUG)  ";
#else
        string titleText = $"  AIOTweaks v{ModEntry.GetVersionString()}  ";
#endif
        var title = new Label
        {
            Text = titleText,
            Modulate = new Color(0.35f, 0.85f, 1f),
            MouseFilter = Control.MouseFilterEnum.Pass
        };
        var closeBtn = new Button { Text = " X ", MouseDefaultCursorShape = Control.CursorShape.Arrow };
        closeBtn.Pressed += CloseDialog;

        header.AddChild(title);
        header.AddSpacer(false);
        header.AddChild(closeBtn);
        contentVBox.AddChild(header);
        contentVBox.AddChild(new HSeparator());

        _tabs = new TabContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        contentVBox.AddChild(_tabs);

        _tabs.AddChild(BuildRelicsTab());
        _tabs.AddChild(BuildCardsTab());
        _tabs.AddChild(BuildPotionsTab());
        _tabs.AddChild(BuildPlayerTab());
        _tabs.AddChild(BuildCombatSandboxTab());
        _tabs.AddChild(BuildTweaksTab());

        _tabs.SetTabIcon(0, ModIcons.Get("relic", new Color(0.85f, 0.55f, 1f)));
        _tabs.SetTabIcon(1, ModIcons.Get("card", new Color(0.40f, 0.80f, 1f)));
        _tabs.SetTabIcon(2, ModIcons.Get("potion", new Color(0.45f, 0.95f, 0.65f)));
        _tabs.SetTabIcon(3, ModIcons.Get("player", new Color(1f, 0.82f, 0.35f)));
        _tabs.SetTabIcon(4, ModIcons.Get("combat", new Color(1f, 0.45f, 0.45f)));
        _tabs.SetTabIcon(5, ModIcons.Get("tweaks", new Color(0.40f, 0.88f, 1f)));

        AttachTabAnimations(_tabs);

        _tabs.TabChanged += (tabIdx) =>
        {
            RefreshTab(tabIdx);
        };

        var footer = new HBoxContainer();

        var defaultBtn = new Button 
        { 
            Text = "Reset Defaults",
            Icon = ModIcons.Get("reset", new Color(1f, 0.70f, 0.35f)),
            TooltipText = "Reset tweaks and cheats to defaults. Keeps hotkeys."
        };
        defaultBtn.Pressed += () =>
        {
            if (_activeAssignButton != null)
            {
                CancelHotkeyAssignment();
            }

            var preResetSnap = RunTweaksSaveManager.ActiveSnapshot?.PreRunTweaks ?? ConfigManager.Current.PreRunTweaks;
            bool hadCustomEnergy = preResetSnap.MaxEnergy != 3;
            bool hadCustomPotions = preResetSnap.PotionSlots != 3;

            ResetPreRunSection(finalize: false);
            ResetMapWeightsSection(finalize: false);
            ResetEnemyScalingSection(finalize: false);
            ResetEndlessSection(finalize: false);
            ResetPlayerScalingSection(finalize: false);
            ResetRestRewardsShopSection(finalize: false);

            var snap = RunTweaksSaveManager.ActiveSnapshot;
            if (snap?.PreRunTweaks != null)
            {
                snap.PreRunTweaks.PotionSlots = 3;
            }

            ConfigManager.Current.CombatSandbox.GodMode = false;
            ConfigManager.Current.CombatSandbox.InfiniteEnergy = false;
            ConfigManager.Current.CombatSandbox.OneHitKill = false;
            ConfigManager.Current.CombatSandbox.InfinitePotions = false;
            ConfigManager.Current.CombatSandbox.NoCardExhaust = false;
            ConfigManager.Current.CombatSandbox.InfiniteStars = false;
            ConfigManager.Current.CombatSandbox.KeepBlockBetweenTurns = false;
            ConfigManager.Current.CombatSandbox.NoEtherealExhaust = false;
            ConfigManager.Current.CombatSandbox.NoCardAfflictions = false;
            ConfigManager.Current.CombatSandbox.BonusDrawPerTurn = 0;

            RuntimeStateManager.ResetSessionState();
            SyncLiveTweaksToActiveSnapshot(ConfigManager.Current.PreRunTweaks);

            if (hadCustomPotions) GameHelper.SetPlayerMaxPotionSlots(3);
            if (hadCustomEnergy) GameHelper.SetPlayerMaxEnergy(3);
            GameHelper.RescaleActiveMonstersHp();
            GameHelper.RefreshCombatIntents();
            GameHelper.RefreshAllVisibleCards();

            LoadSettingsValues();
            ConfigManager.SaveConfig();
            ModLogger.Info("Reset all tweaks and settings to game defaults (hotkeys preserved).");
        };

        var doneBtn = new Button
        {
            Text = "Close",
            Icon = ModIcons.Get("play", new Color(0.45f, 0.92f, 0.65f))
        };
        doneBtn.Pressed += CloseDialog;

        var resizeGrip = new Control
        {
            Name = "ResizeGrip",
            CustomMinimumSize = new Vector2(26, 26),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseDefaultCursorShape = Control.CursorShape.Fdiagsize,
            TooltipText = "Drag to resize"
        };
        resizeGrip.Draw += () =>
        {
            var col = new Color(0.45f, 0.75f, 1.0f, 0.75f);
            var sz = resizeGrip.Size;
            resizeGrip.DrawLine(new Vector2(sz.X - 4, sz.Y - 14), new Vector2(sz.X - 14, sz.Y - 4), col, 2f);
            resizeGrip.DrawLine(new Vector2(sz.X - 4, sz.Y - 9), new Vector2(sz.X - 9, sz.Y - 4), col, 2f);
            resizeGrip.DrawLine(new Vector2(sz.X - 4, sz.Y - 4), new Vector2(sz.X - 4, sz.Y - 4), col, 2f);
        };

        resizeGrip.GuiInput += @event =>
        {
            if (@event is InputEventMouseButton mouse)
            {
                if (mouse.ButtonIndex == MouseButton.Left)
                {
                    if (mouse.Pressed)
                    {
                        _isResizing = true;
                        _resizeStartMousePos = mouse.GlobalPosition;
                        _resizeStartPanelSize = _dialogPanel?.Size ?? Vector2.Zero;
                    }
                    else
                    {
                        _isResizing = false;
                    }
                }
            }
            else if (@event is InputEventMouseMotion motion && _isResizing && _dialogPanel != null)
            {
                _hasUserAdjustedLayout = true;
                Vector2 delta = motion.GlobalPosition - _resizeStartMousePos;
                Vector2 newSize = _resizeStartPanelSize + delta;
                Vector2 viewportSize = GetViewport()?.GetVisibleRect().Size ?? new Vector2(1920, 1080);
                float maxWidth = viewportSize.X - _dialogPanel.Position.X;
                float maxHeight = viewportSize.Y - _dialogPanel.Position.Y;
                float clampedW = Mathf.Clamp(newSize.X, 650f, Math.Max(650f, maxWidth));
                float clampedH = Mathf.Clamp(newSize.Y, 450f, Math.Max(450f, maxHeight));
                _dialogPanel.Size = new Vector2(clampedW, clampedH);
            }
        };

        footer.AddChild(defaultBtn);
        footer.AddSpacer(false);
        footer.AddChild(doneBtn);
        footer.AddChild(resizeGrip);
        contentVBox.AddChild(new HSeparator());
        contentVBox.AddChild(footer);

        AddChild(_dialogPanel);
    }

    private static void AttachTabAnimations(TabContainer tabContainer, Color? accentColor = null)
    {
        var tabBar = tabContainer.GetTabBar();
        if (tabBar == null) return;

        var underline = new ColorRect
        {
            Name = "ActiveTabUnderline",
            Color = accentColor ?? new Color(0.35f, 0.85f, 1f, 0.95f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false,
            Size = new Vector2(0, 2f)
        };
        tabBar.AddChild(underline);

        Tween? activeTween = null;
        Control? lastAnimatedTab = null;

        void CancelActiveAnimation()
        {
            if (activeTween != null && GodotObject.IsInstanceValid(activeTween))
            {
                activeTween.Kill();
                activeTween = null;
            }
            if (lastAnimatedTab != null && GodotObject.IsInstanceValid(lastAnimatedTab))
            {
                lastAnimatedTab.Modulate = Colors.White;
            }
        }

        void SnapUnderline(int idx)
        {
            CancelActiveAnimation();
            if (!GodotObject.IsInstanceValid(tabBar) || !GodotObject.IsInstanceValid(underline)) return;
            if (idx < 0 || idx >= tabBar.TabCount) return;

            Rect2 rect = tabBar.GetTabRect(idx);
            if (rect.Size.X <= 0f) return;

            underline.Position = new Vector2(rect.Position.X, Math.Max(0f, rect.End.Y - 2f));
            underline.Size = new Vector2(rect.Size.X, 2f);
            underline.Visible = true;
        }

        tabContainer.TabChanged += idx =>
        {
            CancelActiveAnimation();

            int tabIdx = (int)idx;
            var currentControl = tabContainer.GetTabControl(tabIdx);
            if (Engine.TimeScale <= 0.05 || !tabContainer.IsVisibleInTree())
            {
                if (currentControl != null && GodotObject.IsInstanceValid(currentControl))
                {
                    currentControl.Modulate = Colors.White;
                }
                SnapUnderline(tabIdx);
                return;
            }

            float speedScale = 1f / Math.Clamp((float)Engine.TimeScale, 0.1f, 10f);
            var tween = tabContainer.CreateTween()
                .SetParallel(true)
                .SetSpeedScale(speedScale)
                .SetTrans(Tween.TransitionType.Cubic)
                .SetEase(Tween.EaseType.Out);
            activeTween = tween;

            if (currentControl != null && GodotObject.IsInstanceValid(currentControl))
            {
                currentControl.Modulate = new Color(1f, 1f, 1f, 0f);
                tween.TweenProperty(currentControl, "modulate:a", 1f, 0.14f);
                lastAnimatedTab = currentControl;
            }

            if (tabIdx >= 0 && tabIdx < tabBar.TabCount)
            {
                Rect2 target = tabBar.GetTabRect(tabIdx);
                if (target.Size.X > 0f)
                {
                    float targetY = Math.Max(0f, target.End.Y - 2f);
                    if (!underline.Visible)
                    {
                        underline.Position = new Vector2(target.Position.X, targetY);
                        underline.Size = new Vector2(target.Size.X, 2f);
                        underline.Visible = true;
                    }
                    else
                    {
                        tween.TweenProperty(underline, "position:x", target.Position.X, 0.16f);
                        tween.TweenProperty(underline, "position:y", targetY, 0.16f);
                        tween.TweenProperty(underline, "size:x", target.Size.X, 0.16f);
                    }
                }
            }
        };

        tabBar.Resized += () => SnapUnderline(tabContainer.CurrentTab);
        tabContainer.VisibilityChanged += () =>
        {
            if (tabContainer.IsVisibleInTree())
            {
                Callable.From(() => SnapUnderline(tabContainer.CurrentTab)).CallDeferred();
            }
        };
        Callable.From(() => SnapUnderline(tabContainer.CurrentTab)).CallDeferred();
    }

    private void MarkTweaksModified(bool persistToDisk = true)
    {
        if (_isLoadingSettings) return;
        SaveSettingsValues(persistToDisk);
    }

    private static PanelContainer CreateSectionCard(
        string title,
        Control content,
        Color? accentColor = null,
        string? subtitle = null,
        Action? onReset = null,
        string? resetTooltip = null,
        Action<Button>? captureResetButton = null)
    {
        var card = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin
        };
        
        var cardStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.09f, 0.10f, 0.14f, 0.95f),
            BorderColor = new Color(0.20f, 0.25f, 0.35f, 0.85f),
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
            ContentMarginTop = 12,
            ContentMarginBottom = 12,
            ShadowColor = new Color(0, 0, 0, 0.35f),
            ShadowSize = 4
        };
        card.AddThemeStyleboxOverride("panel", cardStyle);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);

        var headerHBox = new HBoxContainer();
        var titleColor = accentColor ?? new Color(0.45f, 0.78f, 1.0f);
        var titleLabel = new Label
        {
            Text = title,
            Modulate = titleColor
        };
        headerHBox.AddChild(titleLabel);

        if (!string.IsNullOrEmpty(subtitle))
        {
            var subLabel = new Label
            {
                Text = $" — {subtitle}",
                Modulate = new Color(0.6f, 0.65f, 0.72f, 0.85f)
            };
            headerHBox.AddChild(subLabel);
        }

        if (onReset != null)
        {
            headerHBox.AddSpacer(false);
            var resetBtn = new Button
            {
                Text = "Reset",
                Icon = ModIcons.Get("reset", new Color(0.95f, 0.72f, 0.38f)),
                CustomMinimumSize = new Vector2(78, 24),
                TooltipText = resetTooltip ?? $"Reset {title} to defaults"
            };
            resetBtn.Pressed += onReset;
            captureResetButton?.Invoke(resetBtn);
            headerHBox.AddChild(resetBtn);
        }
        vbox.AddChild(headerHBox);

        var sep = new HSeparator();
        vbox.AddChild(sep);

        vbox.AddChild(content);
        card.AddChild(vbox);
        return card;
    }

    private void CloseActiveModal()
    {
        if (_activeModalOverlay != null && GodotObject.IsInstanceValid(_activeModalOverlay))
        {
            _activeModalOverlay.QueueFree();
        }
        _activeModalOverlay = null;
    }

    private static Texture2D GetModalConfirmIcon(bool isDestructive)
    {
        if (isDestructive && _confirmWarnIcon != null && GodotObject.IsInstanceValid(_confirmWarnIcon)) return _confirmWarnIcon;
        if (!isDestructive && _confirmInfoIcon != null && GodotObject.IsInstanceValid(_confirmInfoIcon)) return _confirmInfoIcon;

        const int size = 24;
        Color accent = isDestructive ? new Color(1f, 0.45f, 0.45f, 1f) : new Color(0.4f, 0.85f, 1f, 1f);
        Color bg = isDestructive ? new Color(0.24f, 0.08f, 0.09f, 1f) : new Color(0.08f, 0.18f, 0.26f, 1f);
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        img.Fill(bg);

        for (int i = 0; i < size; i++)
        {
            img.SetPixel(i, 0, accent);
            img.SetPixel(i, size - 1, accent);
            img.SetPixel(0, i, accent);
            img.SetPixel(size - 1, i, accent);
        }

        if (isDestructive)
        {
            // "!" glyph
            for (int y = 5; y <= 14; y++)
            {
                img.SetPixel(11, y, accent);
                img.SetPixel(12, y, accent);
            }
            for (int y = 17; y <= 18; y++)
            {
                img.SetPixel(11, y, accent);
                img.SetPixel(12, y, accent);
            }
        }
        else
        {
            // "i" glyph
            for (int y = 5; y <= 7; y++)
            {
                img.SetPixel(11, y, accent);
                img.SetPixel(12, y, accent);
            }
            for (int y = 10; y <= 18; y++)
            {
                img.SetPixel(11, y, accent);
                img.SetPixel(12, y, accent);
            }
        }

        var tex = ImageTexture.CreateFromImage(img);
        if (isDestructive) _confirmWarnIcon = tex;
        else _confirmInfoIcon = tex;
        return tex;
    }

    private Control OpenThemedModal(
        string title,
        Color accentColor,
        Vector2 panelSize,
        Control bodyContent,
        string confirmText,
        Action onConfirm,
        bool confirmIsDestructive = false,
        Control? footerLeftExtra = null,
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

        var center = new CenterContainer
        {
            MouseFilter = Control.MouseFilterEnum.Pass
        };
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
                CustomMinimumSize = new Vector2(22, 22),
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
        if (footerLeftExtra != null)
        {
            footer.AddChild(footerLeftExtra);
        }
        footer.AddSpacer(false);

        var cancelBtn = new Button
        {
            Text = " Cancel ",
            CustomMinimumSize = new Vector2(88, 30)
        };
        cancelBtn.Pressed += CloseActiveModal;
        footer.AddChild(cancelBtn);

        var confirmBtn = new Button
        {
            Text = $" {confirmText} ",
            CustomMinimumSize = new Vector2(110, 30)
        };
        Color btnBg = confirmIsDestructive ? new Color(0.32f, 0.11f, 0.12f, 0.98f) : new Color(0.12f, 0.25f, 0.36f, 0.98f);
        Color btnHover = confirmIsDestructive ? new Color(0.46f, 0.15f, 0.17f, 1f) : new Color(0.17f, 0.36f, 0.52f, 1f);
        Color btnPressed = confirmIsDestructive ? new Color(0.24f, 0.08f, 0.09f, 1f) : new Color(0.09f, 0.19f, 0.28f, 1f);
        Color btnBorder = confirmIsDestructive ? new Color(1f, 0.42f, 0.42f, 0.9f) : new Color(accentColor.R, accentColor.G, accentColor.B, 0.9f);
        static StyleBoxFlat MakeModalBtnBox(Color bg, Color border) => new()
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
        confirmBtn.AddThemeStyleboxOverride("normal", MakeModalBtnBox(btnBg, btnBorder));
        confirmBtn.AddThemeStyleboxOverride("hover", MakeModalBtnBox(btnHover, Colors.White));
        confirmBtn.AddThemeStyleboxOverride("pressed", MakeModalBtnBox(btnPressed, btnBorder));
        confirmBtn.Pressed += onConfirm;
        footer.AddChild(confirmBtn);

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

    private void ShowConfirmModal(string title, string message, Action onConfirm, string confirmText = "Confirm", bool isDestructive = false)
    {
        Color accent = isDestructive ? new Color(1f, 0.45f, 0.45f) : new Color(0.4f, 0.85f, 1f);
        var body = new HBoxContainer();
        body.AddThemeConstantOverride("separation", 12);
        body.AddChild(new TextureRect
        {
            Texture = GetModalConfirmIcon(isDestructive),
            CustomMinimumSize = new Vector2(24, 24),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        });
        body.AddChild(new Label
        {
            Text = message,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(380, 0),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            Modulate = new Color(0.92f, 0.95f, 0.98f, 1f)
        });

        OpenThemedModal(
            title,
            accent,
            new Vector2(460, 185),
            body,
            confirmText,
            () =>
            {
                onConfirm();
                CloseActiveModal();
            },
            confirmIsDestructive: isDestructive,
            headerIcon: GetModalConfirmIcon(isDestructive));
    }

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
                if (freeNav) GameHelper.EnsureCustomRunMode();
                FreeMapNavigationHooks.RefreshMapNavigationState(freeNav);

                // Sync ActiveSnapshot BEFORE LoadSettingsValues() so live sliders don't read stale snapshot state
                SyncLiveTweaksToActiveSnapshot(ConfigManager.Current.PreRunTweaks);
                LoadSettingsValues();
                RefreshPresetsDropdown(selected);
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
            if (val)
            {
                GameHelper.EnsureCustomRunMode();
            }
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

    private void ResetPlayerScalingSection(bool finalize = true)
    {
        var tweaks = ConfigManager.Current.PreRunTweaks;
        int prevEnergy = RunTweaksSaveManager.ActiveSnapshot?.PreRunTweaks?.MaxEnergy ?? tweaks.MaxEnergy;
        tweaks.PlayerDamageMultiplier = 1.0f;
        tweaks.PlayerDefendMultiplier = 1.0f;
        tweaks.MaxEnergy = 3;
        tweaks.GameSpeedMultiplier = 1.0f;
        tweaks.OrbValueMultiplier = 1.0f;
        tweaks.BonusOrbPassiveTriggers = 0;
        tweaks.SummonAmountMultiplier = 1.0f;
        tweaks.BonusCardPlayCount = 0;
        tweaks.BonusXValue = 0;
        RuntimeStateManager.SetGameSpeed(1.0f);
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

    private sealed class ItemEntry
    {
        public string Id { get; }
        public string DisplayName { get; }
        public Control Card { get; }
        public Control Container => Card;
        public Label? Label { get; }
        public Color DefaultColor { get; }
        public string Rarity { get; }
        public string Description { get; }
        public string PoolId { get; }
        public MegaCrit.Sts2.Core.Entities.Cards.CardType CardType { get; }
        public MegaCrit.Sts2.Core.Entities.Cards.CardRarity CardRarity { get; }
        public string SearchText { get; }
        public CheckBox? SelectCheckBox { get; set; }
        public StyleBoxFlat? CardStyle { get; set; }

        public ItemEntry(
            string id, 
            string displayName, 
            Control card, 
            Label? label = null, 
            string rarity = "", 
            string description = "",
            string poolId = "",
            MegaCrit.Sts2.Core.Entities.Cards.CardType type = MegaCrit.Sts2.Core.Entities.Cards.CardType.Attack,
            MegaCrit.Sts2.Core.Entities.Cards.CardRarity cardRarity = MegaCrit.Sts2.Core.Entities.Cards.CardRarity.Common)
        {
            Id = id;
            DisplayName = displayName;
            Card = card;
            Label = label;
            DefaultColor = label?.Modulate ?? Colors.White;
            Rarity = rarity;
            Description = description;
            PoolId = poolId;
            CardType = type;
            CardRarity = cardRarity;
            SearchText = $"{id}\n{displayName}\n{description}\n{label?.Text}\n{label?.TooltipText}";
        }

        public ItemEntry(
            string id, 
            Control container, 
            Label? label = null, 
            string poolId = "", 
            MegaCrit.Sts2.Core.Entities.Cards.CardType type = MegaCrit.Sts2.Core.Entities.Cards.CardType.Attack, 
            MegaCrit.Sts2.Core.Entities.Cards.CardRarity rarity = MegaCrit.Sts2.Core.Entities.Cards.CardRarity.Common)
        {
            Id = id;
            DisplayName = label?.Text ?? id;
            Card = container;
            Label = label;
            DefaultColor = label?.Modulate ?? Colors.White;
            PoolId = poolId;
            CardType = type;
            CardRarity = rarity;
            Rarity = rarity.ToString();
            Description = "";
            SearchText = $"{id}\n{DisplayName}\n{label?.TooltipText}";
        }
    }

    private static double CleanSliderValue(float v) => Math.Round(v, 4);

    private static HSlider AddSliderControl(Control parent, string labelText, double min, double max, double step, double def)
    {
        var row = new HBoxContainer();
        row.AddChild(new Label { Text = labelText, CustomMinimumSize = new Vector2(230, 0) });

        var slider = new HSlider
        {
            MinValue = min,
            MaxValue = max,
            Step = step,
            Value = def,
            Scrollable = false,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(160, 0)
        };
        row.AddChild(slider);

        var valLabel = new Label { Text = $" {def:F2}x", CustomMinimumSize = new Vector2(60, 0), HorizontalAlignment = HorizontalAlignment.Right };
        slider.ValueChanged += val => valLabel.Text = $" {val:F2}x";
        row.AddChild(valLabel);

        parent.AddChild(row);
        return slider;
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

    private void LoadSettingsValues()
    {
        _isLoadingSettings = true;
        try
        {
            var tweaks = ConfigManager.Current.PreRunTweaks;
            var effective = RunTweaksSaveManager.GetEffectivePreRunTweaks();
            var sandbox = ConfigManager.Current.CombatSandbox;
            var general = ConfigManager.Current.General;

        _consoleHotkeyVal = string.IsNullOrWhiteSpace(general.ConsoleHotkey) ? GeneralConfig.DefaultConsoleHotkey : general.ConsoleHotkey;
        _guiHotkeyVal = string.IsNullOrWhiteSpace(general.GuiOverlayHotkey) ? GeneralConfig.DefaultGuiOverlayHotkey : general.GuiOverlayHotkey;
        _quickGodModeVal = general.QuickGodModeKey ?? "";
        _quickKillEnemiesVal = general.QuickKillEnemiesKey ?? "";
        _quickOpenShopVal = general.QuickOpenShopKey ?? "";
        _quickInfEnergyVal = general.QuickInfiniteEnergyKey ?? "";
        _quickOneHitKillVal = general.QuickOneHitKillKey ?? "";
        _quickFreeMapNavVal = general.QuickFreeMapNavKey ?? "";
        _quickEndTurnVal = general.QuickEndTurnKey ?? "";
        _quickGameSpeedVal = general.QuickGameSpeedKey ?? "";

        if (_consoleHotkeyBtn != null) UpdateHotkeyButtonText(_consoleHotkeyBtn, _consoleHotkeyVal, GeneralConfig.DefaultConsoleHotkey);
        if (_guiHotkeyBtn != null) UpdateHotkeyButtonText(_guiHotkeyBtn, _guiHotkeyVal, GeneralConfig.DefaultGuiOverlayHotkey);
        if (_quickGodModeBtn != null) UpdateHotkeyButtonText(_quickGodModeBtn, _quickGodModeVal);
        if (_quickKillEnemiesBtn != null) UpdateHotkeyButtonText(_quickKillEnemiesBtn, _quickKillEnemiesVal);
        if (_quickOpenShopBtn != null) UpdateHotkeyButtonText(_quickOpenShopBtn, _quickOpenShopVal);
        if (_quickInfEnergyBtn != null) UpdateHotkeyButtonText(_quickInfEnergyBtn, _quickInfEnergyVal);
        if (_quickOneHitKillBtn != null) UpdateHotkeyButtonText(_quickOneHitKillBtn, _quickOneHitKillVal);
        if (_quickFreeMapNavBtn != null) UpdateHotkeyButtonText(_quickFreeMapNavBtn, _quickFreeMapNavVal);
        if (_quickEndTurnBtn != null) UpdateHotkeyButtonText(_quickEndTurnBtn, _quickEndTurnVal);
        if (_quickGameSpeedBtn != null) UpdateHotkeyButtonText(_quickGameSpeedBtn, _quickGameSpeedVal);
        if (_showConsoleOnStartCheck != null) _showConsoleOnStartCheck.ButtonPressed = ConfigManager.Current.UI.ShowDebugConsoleOnStart;

        if (_tweaksRunLockNoticeContainer != null && _tweaksRunLockNoticeLabel != null)
        {
            if (RunTweaksSaveManager.HasActiveRunSnapshot)
            {
                _tweaksRunLockNoticeContainer.Visible = true;
                var activeSnap = RunTweaksSaveManager.ActiveSnapshot;
                string modeText = (activeSnap?.IsCustom ?? false) ? "Custom" : "Standard";
                string endlessText = (RuntimeStateManager.CurrentEndlessLoopCount > 0) ? $" • Loop #{RuntimeStateManager.CurrentEndlessLoopCount}" : "";
                _tweaksRunLockNoticeLabel.Text = $"Active run ({modeText}{endlessText}) — pre-run settings locked; changes apply next run.";
                _tweaksRunLockNoticeLabel.Modulate = new Color(1f, 0.85f, 0.4f);
            }
            else
            {
                _tweaksRunLockNoticeContainer.Visible = true;
                _tweaksRunLockNoticeLabel.Text = "Pre-run settings below apply to your next run.";
                _tweaksRunLockNoticeLabel.Modulate = new Color(0.4f, 0.9f, 1f);
            }
        }

        if (_mapRoomCountSpin != null)
        {
            _mapRoomCountSpin.Value = tweaks.MapRoomCount;
            if (_mapRoomWarningLabel != null)
            {
                _mapRoomWarningLabel.Visible = tweaks.MapRoomCount > 30;
            }
        }
        if (_goldSlider != null) _goldSlider.Value = CleanSliderValue(tweaks.GoldRewardMultiplier);
        if (_shopDiscountSlider != null) _shopDiscountSlider.Value = CleanSliderValue(tweaks.ShopDiscountMultiplier);
        if (_cardRewardSpin != null) _cardRewardSpin.Value = tweaks.CardRewardCount;
        if (_bonusGoldSpin != null) _bonusGoldSpin.Value = tweaks.StartingGoldBonus;
        if (_bonusHpSpin != null) _bonusHpSpin.Value = tweaks.StartingMaxHpBonus;
        if (_potionSlotsPreRunSpin != null) _potionSlotsPreRunSpin.Value = tweaks.PotionSlots;
        if (_potionSlotsSpin != null) _potionSlotsSpin.SetValueNoSignal(PotionDirector.GetMaxPotionSlots());
        if (_playerPotionSlotSpin != null) _playerPotionSlotSpin.SetValueNoSignal(PotionDirector.GetMaxPotionSlots());
        if (_allowMultipleRelicsCheck != null) _allowMultipleRelicsCheck.ButtonPressed = tweaks.AllowMultipleRelics;
        if (_forceNeowCheck != null) _forceNeowCheck.ButtonPressed = tweaks.ForceNeowBonus;
        if (_customSeedInput != null) _customSeedInput.Text = tweaks.CustomSeed;
        if (_bypassTutorialCheck != null) _bypassTutorialCheck.ButtonPressed = tweaks.BypassTutorialAndDiscoveryLocks;
        UpdateSeedStatusLabel();
        UpdateActiveRunSeedDisplay();

        if (_eliteSlider != null) _eliteSlider.Value = CleanSliderValue(tweaks.MapNodeDistribution.EliteWeightMultiplier);
        if (_shopSlider != null) _shopSlider.Value = CleanSliderValue(tweaks.MapNodeDistribution.ShopWeightMultiplier);
        if (_eventSlider != null) _eventSlider.Value = CleanSliderValue(tweaks.MapNodeDistribution.EventWeightMultiplier);
        if (_restSlider != null) _restSlider.Value = CleanSliderValue(tweaks.MapNodeDistribution.RestSiteWeightMultiplier);
        if (_combatSlider != null) _combatSlider.Value = CleanSliderValue(tweaks.MapNodeDistribution.CombatWeightMultiplier);
        if (_treasureSlider != null) _treasureSlider.Value = CleanSliderValue(tweaks.MapNodeDistribution.TreasureRoomMultiplier);

        if (_enemyHpSlider != null) _enemyHpSlider.Value = CleanSliderValue(effective.EnemyHealthMultiplier);
        if (_enemyDmgSlider != null) _enemyDmgSlider.Value = CleanSliderValue(effective.EnemyDamageMultiplier);
        if (_enemyDefSlider != null) _enemyDefSlider.Value = CleanSliderValue(effective.EnemyDefendMultiplier);

        if (_playerDmgSlider != null) _playerDmgSlider.Value = CleanSliderValue(effective.PlayerDamageMultiplier);
        if (_playerDefSlider != null) _playerDefSlider.Value = CleanSliderValue(effective.PlayerDefendMultiplier);
        if (_maxEnergySpin != null) _maxEnergySpin.Value = effective.MaxEnergy;
        if (_gameSpeedSlider != null) _gameSpeedSlider.Value = CleanSliderValue(effective.GameSpeedMultiplier);
        if (_orbValueSlider != null) _orbValueSlider.Value = CleanSliderValue(effective.OrbValueMultiplier);
        if (_bonusOrbPassiveSpin != null) _bonusOrbPassiveSpin.Value = effective.BonusOrbPassiveTriggers;
        if (_summonAmountSlider != null) _summonAmountSlider.Value = CleanSliderValue(effective.SummonAmountMultiplier);
        if (_bonusCardPlaySpin != null) _bonusCardPlaySpin.Value = effective.BonusCardPlayCount;
        if (_bonusXValueSpin != null) _bonusXValueSpin.Value = effective.BonusXValue;

        if (_restHealSlider != null) _restHealSlider.Value = CleanSliderValue(effective.RestSiteHealMultiplier);
        if (_cardUpgradeChanceSlider != null) _cardUpgradeChanceSlider.Value = CleanSliderValue(effective.CardUpgradeChanceMultiplier);
        if (_cardRewardPickSpin != null) _cardRewardPickSpin.Value = effective.CardRewardPickCount;
        if (_guaranteedPotionsCheck != null) _guaranteedPotionsCheck.ButtonPressed = effective.GuaranteedPotionDrops;
        if (_unlimitedShopRemovalCheck != null) _unlimitedShopRemovalCheck.ButtonPressed = effective.UnlimitedShopCardRemoval;
        if (_autoRefillShopCheck != null) _autoRefillShopCheck.ButtonPressed = effective.AutoRefillShop;
        if (_unlimitedCardUpgradesCheck != null) _unlimitedCardUpgradesCheck.ButtonPressed = effective.UnlimitedCardUpgrades;

        var endlessSnap = RunTweaksSaveManager.ActiveSnapshot;
        bool endlessActive = RunTweaksSaveManager.IsEndlessModeActive();
        if (_endlessModeCheck != null) _endlessModeCheck.ButtonPressed = endlessActive;
        if (_endlessMultiplierSpin != null) _endlessMultiplierSpin.Value = CleanSliderValue(endlessSnap?.PreRunTweaks?.EndlessMode?.EnemyScalingMultiplier ?? (tweaks.EndlessMode?.EnemyScalingMultiplier ?? 2.0f));
        if (_freeMapNavCheck != null) _freeMapNavCheck.ButtonPressed = RunTweaksSaveManager.IsFreeMapNavigationActive();

        if (_godModeCheck != null) _godModeCheck.ButtonPressed = RuntimeStateManager.GodModeEnabled;
        if (_infEnergyCheck != null) _infEnergyCheck.ButtonPressed = RuntimeStateManager.InfiniteEnergyEnabled;
        if (_oneHitKillCheck != null) _oneHitKillCheck.ButtonPressed = RuntimeStateManager.OneHitKillEnabled;
        if (_infPotionsCheck != null) _infPotionsCheck.ButtonPressed = RuntimeStateManager.InfinitePotionsEnabled;
        if (_noExhaustCheck != null) _noExhaustCheck.ButtonPressed = RuntimeStateManager.NoCardExhaustEnabled;
        if (_infStarsCheck != null) _infStarsCheck.ButtonPressed = RuntimeStateManager.InfiniteStarsEnabled;
        if (_keepBlockCheck != null) _keepBlockCheck.ButtonPressed = RuntimeStateManager.KeepBlockEnabled;
        if (_noEtherealExhaustCheck != null) _noEtherealExhaustCheck.ButtonPressed = RuntimeStateManager.NoEtherealExhaustEnabled;
        if (_noCardAfflictionsCheck != null) _noCardAfflictionsCheck.ButtonPressed = RuntimeStateManager.NoCardAfflictionsEnabled;
        if (_bonusDrawSpin != null) _bonusDrawSpin.Value = sandbox.BonusDrawPerTurn;
        RefreshCombatCheatToggleVisuals();

        RefreshPresetsDropdown(_presetNameInput?.Text?.Trim());

        var player = GameHelper.GetActivePlayer();
        var selectedChar = GameHelper.GetSelectedCharacterModel();

        if (player != null)
        {
            if (_goldAmountSpin != null) _goldAmountSpin.Value = Math.Max(0, player.Gold);
            if (player.Creature != null)
            {
                if (_maxHpAmountSpin != null) _maxHpAmountSpin.Value = (double)player.Creature.MaxHp;
                if (_currentHpAmountSpin != null) _currentHpAmountSpin.Value = (double)player.Creature.CurrentHp;
            }
        }
        else if (selectedChar != null)
        {
            if (_goldAmountSpin != null) _goldAmountSpin.Value = Math.Max(0, selectedChar.StartingGold);
            if (_maxHpAmountSpin != null) _maxHpAmountSpin.Value = (double)selectedChar.StartingHp;
            if (_currentHpAmountSpin != null) _currentHpAmountSpin.Value = (double)selectedChar.StartingHp;
        }

        if (_damageAmountSpin != null)
        {
            _damageAmountSpin.Value = 5;
        }
    }
        finally
        {
            _isLoadingSettings = false;
        }
    }

    private void SaveSettingsValues(bool persistToDisk = true)
    {
        if (_isLoadingSettings) return;
        try
        {
            var tweaks = ConfigManager.Current.PreRunTweaks;
            var effective = RunTweaksSaveManager.GetEffectivePreRunTweaks();
            var sandbox = ConfigManager.Current.CombatSandbox;
            var general = ConfigManager.Current.General;

            float prevPlayerDmg = effective.PlayerDamageMultiplier;
            float prevPlayerDef = effective.PlayerDefendMultiplier;
            bool prevFreeMapNav = RunTweaksSaveManager.IsFreeMapNavigationActive();

            general.ConsoleHotkey = string.IsNullOrWhiteSpace(_consoleHotkeyVal) ? GeneralConfig.DefaultConsoleHotkey : _consoleHotkeyVal;
            general.GuiOverlayHotkey = string.IsNullOrWhiteSpace(_guiHotkeyVal) ? GeneralConfig.DefaultGuiOverlayHotkey : _guiHotkeyVal;
            general.QuickGodModeKey = _quickGodModeVal ?? "";
            general.QuickKillEnemiesKey = _quickKillEnemiesVal ?? "";
            general.QuickOpenShopKey = _quickOpenShopVal ?? "";
            general.QuickInfiniteEnergyKey = _quickInfEnergyVal ?? "";
            general.QuickOneHitKillKey = _quickOneHitKillVal ?? "";
            general.QuickFreeMapNavKey = _quickFreeMapNavVal ?? "";
            general.QuickEndTurnKey = _quickEndTurnVal ?? "";
            general.QuickGameSpeedKey = _quickGameSpeedVal ?? "";
            if (_showConsoleOnStartCheck != null && GodotObject.IsInstanceValid(_showConsoleOnStartCheck))
            {
                ConfigManager.Current.UI.ShowDebugConsoleOnStart = _showConsoleOnStartCheck.ButtonPressed;
            }

            if (_mapRoomCountSpin != null && GodotObject.IsInstanceValid(_mapRoomCountSpin)) tweaks.MapRoomCount = (int)_mapRoomCountSpin.Value;
            if (_goldSlider != null && GodotObject.IsInstanceValid(_goldSlider)) tweaks.GoldRewardMultiplier = (float)Math.Round(_goldSlider.Value, 4);
            if (_shopDiscountSlider != null && GodotObject.IsInstanceValid(_shopDiscountSlider)) tweaks.ShopDiscountMultiplier = (float)Math.Round(_shopDiscountSlider.Value, 4);
            if (_cardRewardSpin != null && GodotObject.IsInstanceValid(_cardRewardSpin)) tweaks.CardRewardCount = (int)_cardRewardSpin.Value;
            if (_bonusGoldSpin != null && GodotObject.IsInstanceValid(_bonusGoldSpin)) tweaks.StartingGoldBonus = (int)_bonusGoldSpin.Value;
            if (_bonusHpSpin != null && GodotObject.IsInstanceValid(_bonusHpSpin)) tweaks.StartingMaxHpBonus = (int)_bonusHpSpin.Value;
            if (_potionSlotsPreRunSpin != null && GodotObject.IsInstanceValid(_potionSlotsPreRunSpin)) tweaks.PotionSlots = (int)_potionSlotsPreRunSpin.Value;
            if (_allowMultipleRelicsCheck != null && GodotObject.IsInstanceValid(_allowMultipleRelicsCheck)) tweaks.AllowMultipleRelics = _allowMultipleRelicsCheck.ButtonPressed;
            if (_forceNeowCheck != null && GodotObject.IsInstanceValid(_forceNeowCheck)) tweaks.ForceNeowBonus = _forceNeowCheck.ButtonPressed;
            if (_customSeedInput != null && GodotObject.IsInstanceValid(_customSeedInput)) tweaks.CustomSeed = _customSeedInput.Text.Trim();
            if (_bypassTutorialCheck != null && GodotObject.IsInstanceValid(_bypassTutorialCheck)) tweaks.BypassTutorialAndDiscoveryLocks = _bypassTutorialCheck.ButtonPressed;

            if (tweaks.MapNodeDistribution != null)
            {
                if (_eliteSlider != null && GodotObject.IsInstanceValid(_eliteSlider)) tweaks.MapNodeDistribution.EliteWeightMultiplier = (float)Math.Round(_eliteSlider.Value, 4);
                if (_shopSlider != null && GodotObject.IsInstanceValid(_shopSlider)) tweaks.MapNodeDistribution.ShopWeightMultiplier = (float)Math.Round(_shopSlider.Value, 4);
                if (_eventSlider != null && GodotObject.IsInstanceValid(_eventSlider)) tweaks.MapNodeDistribution.EventWeightMultiplier = (float)Math.Round(_eventSlider.Value, 4);
                if (_restSlider != null && GodotObject.IsInstanceValid(_restSlider)) tweaks.MapNodeDistribution.RestSiteWeightMultiplier = (float)Math.Round(_restSlider.Value, 4);
                if (_combatSlider != null && GodotObject.IsInstanceValid(_combatSlider)) tweaks.MapNodeDistribution.CombatWeightMultiplier = (float)Math.Round(_combatSlider.Value, 4);
                if (_treasureSlider != null && GodotObject.IsInstanceValid(_treasureSlider)) tweaks.MapNodeDistribution.TreasureRoomMultiplier = (float)Math.Round(_treasureSlider.Value, 4);
            }

            if (_enemyHpSlider != null && GodotObject.IsInstanceValid(_enemyHpSlider)) tweaks.EnemyHealthMultiplier = (float)Math.Round(_enemyHpSlider.Value, 4);
            if (_enemyDmgSlider != null && GodotObject.IsInstanceValid(_enemyDmgSlider)) tweaks.EnemyDamageMultiplier = (float)Math.Round(_enemyDmgSlider.Value, 4);
            if (_enemyDefSlider != null && GodotObject.IsInstanceValid(_enemyDefSlider)) tweaks.EnemyDefendMultiplier = (float)Math.Round(_enemyDefSlider.Value, 4);

            if (_playerDmgSlider != null && GodotObject.IsInstanceValid(_playerDmgSlider))
            {
                tweaks.PlayerDamageMultiplier = (float)Math.Round(_playerDmgSlider.Value, 4);
            }
            if (_playerDefSlider != null && GodotObject.IsInstanceValid(_playerDefSlider))
            {
                tweaks.PlayerDefendMultiplier = (float)Math.Round(_playerDefSlider.Value, 4);
            }
            bool playerCardMultChanged = Math.Abs(tweaks.PlayerDamageMultiplier - prevPlayerDmg) > 0.0001f ||
                                         Math.Abs(tweaks.PlayerDefendMultiplier - prevPlayerDef) > 0.0001f;
            if (_maxEnergySpin != null && GodotObject.IsInstanceValid(_maxEnergySpin))
            {
                int energyVal = (int)_maxEnergySpin.Value;
                if (energyVal != tweaks.MaxEnergy)
                {
                    tweaks.MaxEnergy = energyVal;
                    try { GameHelper.SetPlayerMaxEnergy(energyVal); } catch { }
                }
            }
            if (_gameSpeedSlider != null && GodotObject.IsInstanceValid(_gameSpeedSlider))
            {
                tweaks.GameSpeedMultiplier = (float)Math.Round(_gameSpeedSlider.Value, 4);
            }
            if (_orbValueSlider != null && GodotObject.IsInstanceValid(_orbValueSlider)) tweaks.OrbValueMultiplier = (float)Math.Round(_orbValueSlider.Value, 4);
            if (_bonusOrbPassiveSpin != null && GodotObject.IsInstanceValid(_bonusOrbPassiveSpin)) tweaks.BonusOrbPassiveTriggers = (int)_bonusOrbPassiveSpin.Value;
            if (_summonAmountSlider != null && GodotObject.IsInstanceValid(_summonAmountSlider)) tweaks.SummonAmountMultiplier = (float)Math.Round(_summonAmountSlider.Value, 4);
            if (_bonusCardPlaySpin != null && GodotObject.IsInstanceValid(_bonusCardPlaySpin)) tweaks.BonusCardPlayCount = (int)_bonusCardPlaySpin.Value;
            if (_bonusXValueSpin != null && GodotObject.IsInstanceValid(_bonusXValueSpin)) tweaks.BonusXValue = (int)_bonusXValueSpin.Value;

            if (_restHealSlider != null && GodotObject.IsInstanceValid(_restHealSlider)) tweaks.RestSiteHealMultiplier = (float)Math.Round(_restHealSlider.Value, 4);
            if (_cardUpgradeChanceSlider != null && GodotObject.IsInstanceValid(_cardUpgradeChanceSlider)) tweaks.CardUpgradeChanceMultiplier = (float)Math.Round(_cardUpgradeChanceSlider.Value, 4);
            if (_cardRewardPickSpin != null && GodotObject.IsInstanceValid(_cardRewardPickSpin)) tweaks.CardRewardPickCount = (int)_cardRewardPickSpin.Value;
            if (_guaranteedPotionsCheck != null && GodotObject.IsInstanceValid(_guaranteedPotionsCheck)) tweaks.GuaranteedPotionDrops = _guaranteedPotionsCheck.ButtonPressed;
            if (_unlimitedShopRemovalCheck != null && GodotObject.IsInstanceValid(_unlimitedShopRemovalCheck)) tweaks.UnlimitedShopCardRemoval = _unlimitedShopRemovalCheck.ButtonPressed;
            if (_autoRefillShopCheck != null && GodotObject.IsInstanceValid(_autoRefillShopCheck)) tweaks.AutoRefillShop = _autoRefillShopCheck.ButtonPressed;
            if (_unlimitedCardUpgradesCheck != null && GodotObject.IsInstanceValid(_unlimitedCardUpgradesCheck)) tweaks.UnlimitedCardUpgrades = _unlimitedCardUpgradesCheck.ButtonPressed;

            if (tweaks.EndlessMode != null)
            {
                if (_endlessModeCheck != null && GodotObject.IsInstanceValid(_endlessModeCheck)) tweaks.EndlessMode.Enabled = _endlessModeCheck.ButtonPressed;
                if (_endlessMultiplierSpin != null && GodotObject.IsInstanceValid(_endlessMultiplierSpin)) tweaks.EndlessMode.EnemyScalingMultiplier = (float)Math.Round(_endlessMultiplierSpin.Value, 4);
            }
            if (_freeMapNavCheck != null && GodotObject.IsInstanceValid(_freeMapNavCheck) && _freeMapNavCheck.ButtonPressed != prevFreeMapNav)
            {
                RunTweaksSaveManager.SetFreeMapNavigation(_freeMapNavCheck.ButtonPressed);
            }

            if (_godModeCheck != null && GodotObject.IsInstanceValid(_godModeCheck))
            {
                RuntimeStateManager.GodModeEnabled = _godModeCheck.ButtonPressed;
            }
            if (_infEnergyCheck != null && GodotObject.IsInstanceValid(_infEnergyCheck))
            {
                RuntimeStateManager.InfiniteEnergyEnabled = _infEnergyCheck.ButtonPressed;
            }
            if (_oneHitKillCheck != null && GodotObject.IsInstanceValid(_oneHitKillCheck))
            {
                RuntimeStateManager.OneHitKillEnabled = _oneHitKillCheck.ButtonPressed;
            }
            if (_infPotionsCheck != null && GodotObject.IsInstanceValid(_infPotionsCheck))
            {
                RuntimeStateManager.InfinitePotionsEnabled = _infPotionsCheck.ButtonPressed;
            }
            if (_noExhaustCheck != null && GodotObject.IsInstanceValid(_noExhaustCheck))
            {
                RuntimeStateManager.NoCardExhaustEnabled = _noExhaustCheck.ButtonPressed;
            }
            if (_infStarsCheck != null && GodotObject.IsInstanceValid(_infStarsCheck))
            {
                RuntimeStateManager.InfiniteStarsEnabled = _infStarsCheck.ButtonPressed;
            }
            if (_keepBlockCheck != null && GodotObject.IsInstanceValid(_keepBlockCheck))
            {
                RuntimeStateManager.KeepBlockEnabled = _keepBlockCheck.ButtonPressed;
            }
            if (_noEtherealExhaustCheck != null && GodotObject.IsInstanceValid(_noEtherealExhaustCheck))
            {
                RuntimeStateManager.NoEtherealExhaustEnabled = _noEtherealExhaustCheck.ButtonPressed;
            }
            if (_noCardAfflictionsCheck != null && GodotObject.IsInstanceValid(_noCardAfflictionsCheck))
            {
                RuntimeStateManager.NoCardAfflictionsEnabled = _noCardAfflictionsCheck.ButtonPressed;
            }
            if (_bonusDrawSpin != null && GodotObject.IsInstanceValid(_bonusDrawSpin)) sandbox.BonusDrawPerTurn = (int)_bonusDrawSpin.Value;

            SyncLiveTweaksToActiveSnapshot(tweaks, persistToDisk);
            if (playerCardMultChanged)
            {
                try { GameHelper.RefreshAllVisibleCards(); } catch { }
            }

            if (_dialogPanel != null && GodotObject.IsInstanceValid(_dialogPanel) && _dialogPanel.Visible)
            {
                if (_hasUserAdjustedLayout)
                {
                    ConfigManager.Current.UI.MenuPosX = _dialogPanel.Position.X;
                    ConfigManager.Current.UI.MenuPosY = _dialogPanel.Position.Y;
                    ConfigManager.Current.UI.MenuWidth = _dialogPanel.Size.X;
                    ConfigManager.Current.UI.MenuHeight = _dialogPanel.Size.Y;
                }
            }

            if (persistToDisk)
            {
                ConfigManager.SaveConfig();
                ModLogger.Debug("Mod settings saved successfully.");
            }
        }
        catch (Exception ex)
        {
            ModLogger.Error("ModSettingsDialog.SaveSettingsValues: Failed to save settings values.", ex);
        }
    }

    private void StartHotkeyAssignment(Button button, string currentVal, string fallbackDefault, Action<string> onAssigned)
    {
        if (_activeAssignButton != null && _activeAssignButton != button)
        {
            CancelHotkeyAssignment();
        }

        _activeAssignButton = button;
        _activeAssignCallback = onAssigned;
        _previousAssignVal = currentVal;
        _activeFallbackDefault = fallbackDefault;

        button.Text = "Press a key... (Esc to cancel)";
        button.Modulate = new Color(1f, 0.85f, 0.3f);
    }

    private void CancelHotkeyAssignment()
    {
        if (_activeAssignButton != null)
        {
            UpdateHotkeyButtonText(_activeAssignButton, _previousAssignVal ?? "", _activeFallbackDefault);
            _activeAssignButton.ReleaseFocus();
        }

        _activeAssignButton = null;
        _activeAssignCallback = null;
        _previousAssignVal = null;
        _activeFallbackDefault = "";
    }

    private void CompleteHotkeyAssignment(string keyName)
    {
        if (_activeAssignButton != null)
        {
            _activeAssignCallback?.Invoke(keyName);
            UpdateHotkeyButtonText(_activeAssignButton, keyName, _activeFallbackDefault);
            _activeAssignButton.ReleaseFocus();
            SaveSettingsValues();
        }

        _activeAssignButton = null;
        _activeAssignCallback = null;
        _previousAssignVal = null;
        _activeFallbackDefault = "";
    }

    private static void UpdateHotkeyButtonText(Button btn, string keyVal, string fallbackDefault = "")
    {
        string displayKey = GameHelper.FormatHotkeyDisplay(keyVal, fallbackDefault);
        if (string.IsNullOrWhiteSpace(displayKey) || displayKey.Equals("None", StringComparison.OrdinalIgnoreCase))
        {
            btn.Text = "None";
            btn.Modulate = new Color(0.7f, 0.7f, 0.75f);
        }
        else
        {
            btn.Text = displayKey;
            btn.Modulate = Colors.White;
        }
    }

    private static bool IsModifierKey(Key key)
    {
        return key is Key.Shift or Key.Ctrl or Key.Alt or Key.Meta or Key.Capslock;
    }

    private HBoxContainer CreateHotkeyRow(string labelText, out Button outButton, Func<string> getVal, Action<string> setVal, string fallbackDefault = "")
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(new Label { Text = labelText, CustomMinimumSize = new Vector2(230, 0) });

        var assignBtn = new Button
        {
            CustomMinimumSize = new Vector2(180, 32),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            TooltipText = "Click to bind"
        };
        UpdateHotkeyButtonText(assignBtn, getVal(), fallbackDefault);

        var clearBtn = new Button
        {
            Text = "Clear",
            CustomMinimumSize = new Vector2(60, 32)
        };

        assignBtn.Pressed += () =>
        {
            if (_activeAssignButton == assignBtn)
            {
                CancelHotkeyAssignment();
            }
            else
            {
                StartHotkeyAssignment(assignBtn, getVal(), fallbackDefault, (newKey) =>
                {
                    setVal(newKey);
                });
            }
        };

        clearBtn.Pressed += () =>
        {
            if (_activeAssignButton == assignBtn)
            {
                CancelHotkeyAssignment();
            }
            setVal("");
            UpdateHotkeyButtonText(assignBtn, "", fallbackDefault);
            SaveSettingsValues();
        };

        row.AddChild(assignBtn);
        row.AddChild(clearBtn);

        outButton = assignBtn;
        return row;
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
        for (int i = 0; i < presets.Count; i++)
        {
            string name = presets[i];
            _presetOptionButton.AddItem(name, i);
            _presetOptionButton.SetItemMetadata(i, name);
            if (!string.IsNullOrEmpty(selectName) && name.Equals(selectName, StringComparison.OrdinalIgnoreCase))
            {
                selectIdx = i;
            }
        }
        _presetOptionButton.Select(selectIdx);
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

public partial class FormattedTooltipPanel : PanelContainer
{
    public override Control? _MakeCustomTooltip(string forText)
    {
        return ModSettingsDialog.CreateFormattedTooltip(forText);
    }
}

public partial class FormattedTooltipLabel : Label
{
    public override Control? _MakeCustomTooltip(string forText)
    {
        return ModSettingsDialog.CreateFormattedTooltip(forText);
    }
}

public partial class FormattedTooltipCheckBox : CheckBox
{
    public override Control? _MakeCustomTooltip(string forText)
    {
        return ModSettingsDialog.CreateFormattedTooltip(forText);
    }
}
