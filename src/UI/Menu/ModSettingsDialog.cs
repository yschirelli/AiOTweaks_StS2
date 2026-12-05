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
    private TabContainer? _tabs;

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

    private string _consoleHotkeyVal = GeneralConfig.DefaultConsoleHotkey;
    private string _guiHotkeyVal = GeneralConfig.DefaultGuiOverlayHotkey;
    private string _quickGodModeVal = "";
    private string _quickKillEnemiesVal = "";
    private string _quickOpenShopVal = "";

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
    private CheckBox? _forceNeowCheck;
    private bool _isLoadingSettings = false;
    private Label? _tweaksRunLockNoticeLabel;
    private PanelContainer? _tweaksRunLockNoticeContainer;

    private HSlider? _playerDmgSlider;
    private HSlider? _playerDefSlider;
    private SpinBox? _maxEnergySpin;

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

    private LineEdit? _relicInput;
    private LineEdit? _cardInput;
    private SpinBox? _goldAmountSpin;
    private SpinBox? _currentHpAmountSpin;
    private SpinBox? _damageAmountSpin;
    private SpinBox? _maxHpAmountSpin;
    private Label? _eventOverrideLabel;

    public override void _Ready()
    {
        _instance = this;
        ProcessMode = ProcessModeEnum.Always;
        Layer = 130;
        SetupDialogUI();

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
        LoadSettingsValues();
        HideDialog();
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
        if (_dialogPanel != null && _dialogPanel.Visible && _tabs?.CurrentTab == 1)
        {
            CallDeferred(nameof(RefreshRealTimeCardTabs));
        }
    }

    private void OnRelicsModified()
    {
        if (_dialogPanel != null && _dialogPanel.Visible && _tabs?.CurrentTab == 0)
        {
            CallDeferred(nameof(RefreshRealTimeRelicTabs));
        }
    }

    private void OnPotionsModified()
    {
        if (_dialogPanel != null && _dialogPanel.Visible && _tabs?.CurrentTab == 2)
        {
            CallDeferred(nameof(RefreshRealTimePotionTabs));
        }
    }

    private void OnPotionSlotsModified(int slots)
    {
        if (_potionSlotsSpin != null && (int)_potionSlotsSpin.Value != slots)
        {
            _potionSlotsSpin.SetValueNoSignal(slots);
        }
        if (_playerPotionSlotSpin != null && (int)_playerPotionSlotSpin.Value != slots)
        {
            _playerPotionSlotSpin.SetValueNoSignal(slots);
        }
        if (_potionSlotsPreRunSpin != null && (int)_potionSlotsPreRunSpin.Value != slots)
        {
            _potionSlotsPreRunSpin.SetValueNoSignal(slots);
        }
        if (_dialogPanel != null && _dialogPanel.Visible && _tabs?.CurrentTab == 2)
        {
            CallDeferred(nameof(RefreshRealTimePotionTabs));
        }
    }

    private void OnStatusesModified()
    {
        if (_dialogPanel != null && _dialogPanel.Visible && _tabs?.CurrentTab == 4)
        {
            CallDeferred(nameof(RefreshRealTimeStatusTabs));
        }
    }

    private void OnForcedEventChanged(string? eventId)
    {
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
                ToggleDialog();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (isDialogOpen && keyEvent.Keycode == Key.Escape)
            {
                CloseDialog();
                GetViewport().SetInputAsHandled();
                return;
            }
        }
        else if (@event is InputEventMouseButton mouseBtn && mouseBtn.Pressed)
        {
            string guiKey = !string.IsNullOrWhiteSpace(ConfigManager.Current.General.GuiOverlayHotkey) && !ConfigManager.Current.General.GuiOverlayHotkey.Equals("None", StringComparison.OrdinalIgnoreCase)
                ? ConfigManager.Current.General.GuiOverlayHotkey
                : GeneralConfig.DefaultGuiOverlayHotkey;
            if (GameHelper.IsMouseButtonMatch(mouseBtn, guiKey))
            {
                ToggleDialog();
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
            if (_instance._dialogPanel != null && GodotObject.IsInstanceValid(_instance._dialogPanel))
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
        if (_dialogPanel == null || !GodotObject.IsInstanceValid(_dialogPanel) || !_dialogPanel.Visible)
        {
            return;
        }

        ModLogger.Verbose("ModSettingsDialog", "CloseDialog called.");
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

    private static Theme CreateModTheme()
    {
        var theme = new Theme();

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
            TooltipText = "Click and drag to move window"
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

        var title = new Label
        {
            Text = $"  AIOTweaks {ModEntry.GetVersionString()} - {ModEntry.BuildConfiguration}  ",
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

        _tabs.TabChanged += (tabIdx) =>
        {
            RefreshTab(tabIdx);
        };

        var footer = new HBoxContainer();

        var defaultBtn = new Button 
        { 
            Text = " Reset to Game Defaults ",
            TooltipText = "Resets gameplay tweaks, multipliers, and sandbox cheats back to vanilla game defaults. Your hotkeys and keybindings are preserved."
        };
        defaultBtn.Pressed += () =>
        {
            if (_activeAssignButton != null)
            {
                CancelHotkeyAssignment();
            }

            ConfigManager.Current.PreRunTweaks.MapRoomCount = 15;
            ConfigManager.Current.PreRunTweaks.GoldRewardMultiplier = 1.0f;
            ConfigManager.Current.PreRunTweaks.ShopDiscountMultiplier = 1.0f;
            ConfigManager.Current.PreRunTweaks.CardRewardCount = 3;
            ConfigManager.Current.PreRunTweaks.StartingGoldBonus = 0;
            ConfigManager.Current.PreRunTweaks.StartingMaxHpBonus = 0;
            ConfigManager.Current.PreRunTweaks.ForceNeowBonus = true;
            ConfigManager.Current.PreRunTweaks.AllowMultipleRelics = false;
            ConfigManager.Current.PreRunTweaks.PotionSlots = 3;
            ConfigManager.Current.PreRunTweaks.FreeMapNavigation = false;

            ConfigManager.Current.PreRunTweaks.MapNodeDistribution.EliteWeightMultiplier = 1.0f;
            ConfigManager.Current.PreRunTweaks.MapNodeDistribution.ShopWeightMultiplier = 1.0f;
            ConfigManager.Current.PreRunTweaks.MapNodeDistribution.EventWeightMultiplier = 1.0f;
            ConfigManager.Current.PreRunTweaks.MapNodeDistribution.RestSiteWeightMultiplier = 1.0f;
            ConfigManager.Current.PreRunTweaks.MapNodeDistribution.CombatWeightMultiplier = 1.0f;
            ConfigManager.Current.PreRunTweaks.MapNodeDistribution.TreasureRoomMultiplier = 1.0f;

            ConfigManager.Current.PreRunTweaks.EnemyHealthMultiplier = 1.0f;
            ConfigManager.Current.PreRunTweaks.EnemyDamageMultiplier = 1.0f;
            ConfigManager.Current.PreRunTweaks.EnemyDefendMultiplier = 1.0f;

            ConfigManager.Current.PreRunTweaks.EndlessMode.Enabled = false;
            ConfigManager.Current.PreRunTweaks.EndlessMode.EnemyScalingMultiplier = 2.0f;
            ConfigManager.Current.PreRunTweaks.CustomSeed = "";
            ConfigManager.Current.PreRunTweaks.BypassTutorialAndDiscoveryLocks = true;
            RunTweaksSaveManager.SetFreeMapNavigation(false);

            ConfigManager.Current.PreRunTweaks.PlayerDamageMultiplier = 1.0f;
            ConfigManager.Current.PreRunTweaks.PlayerDefendMultiplier = 1.0f;
            ConfigManager.Current.PreRunTweaks.MaxEnergy = 3;

            var snap = RunTweaksSaveManager.ActiveSnapshot;
            if (snap?.PreRunTweaks != null)
            {
                snap.PreRunTweaks.EnemyHealthMultiplier = 1.0f;
                snap.PreRunTweaks.EnemyDamageMultiplier = 1.0f;
                snap.PreRunTweaks.EnemyDefendMultiplier = 1.0f;
                snap.PreRunTweaks.PlayerDamageMultiplier = 1.0f;
                snap.PreRunTweaks.PlayerDefendMultiplier = 1.0f;
                snap.PreRunTweaks.MaxEnergy = 3;
                snap.PreRunTweaks.PotionSlots = 3;
                snap.PreRunTweaks.FreeMapNavigation = false;
                if (snap.PreRunTweaks.EndlessMode != null)
                {
                    snap.PreRunTweaks.EndlessMode.Enabled = false;
                    snap.PreRunTweaks.EndlessMode.EnemyScalingMultiplier = 2.0f;
                }
                RunTweaksSaveManager.SaveActiveSnapshot();
            }

            ConfigManager.Current.CombatSandbox.GodMode = false;
            ConfigManager.Current.CombatSandbox.InfiniteEnergy = false;
            ConfigManager.Current.CombatSandbox.OneHitKill = false;
            ConfigManager.Current.CombatSandbox.InfinitePotions = false;
            ConfigManager.Current.CombatSandbox.NoCardExhaust = false;
            ConfigManager.Current.CombatSandbox.BonusDrawPerTurn = 0;

            RuntimeStateManager.ResetSessionState();
            GameHelper.SetPlayerMaxEnergy(3);
            GameHelper.SetPlayerMaxPotionSlots(3);
            GameHelper.RescaleActiveMonstersHp();
            GameHelper.RefreshCombatIntents();
            GameHelper.RefreshAllVisibleCards();
            MapGenerationHooks.RefreshMapNavigationState(false);

            LoadSettingsValues();
            ConfigManager.SaveConfig();
            ModLogger.Info("Reset all tweaks and settings to game defaults (hotkeys preserved).");
        };

        var doneBtn = new Button { Text = " Return to Game " };
        doneBtn.Pressed += CloseDialog;

        var resizeGrip = new Control
        {
            Name = "ResizeGrip",
            CustomMinimumSize = new Vector2(26, 26),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseDefaultCursorShape = Control.CursorShape.Fdiagsize,
            TooltipText = "Drag to resize window"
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

    private void MarkTweaksModified()
    {
        if (_isLoadingSettings) return;
        SaveSettingsValues();
    }

    private static PanelContainer CreateSectionCard(string title, Control content, Color? accentColor = null, string? subtitle = null)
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
        vbox.AddChild(headerHBox);

        var sep = new HSeparator();
        vbox.AddChild(sep);

        vbox.AddChild(content);
        card.AddChild(vbox);
        return card;
    }

    private Control BuildTweaksTab()
    {
        var scroll = new ScrollContainer 
        { 
            Name = "Tweaks & Multipliers",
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
            Text = "[Locked] Pre-run map generation & starting bonus settings are locked during an active run.\n(All options can be freely customized from the Main Menu)",
            Modulate = new Color(1f, 0.7f, 0.6f)
        };
        _tweaksRunLockNoticeContainer.AddChild(_tweaksRunLockNoticeLabel);
        rootVbox.AddChild(_tweaksRunLockNoticeContainer);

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
            Text = "Click any hotkey button and press a key or mouse thumb button (Mouse 4 / Mouse 5) to rebind (Esc or Right-Click to cancel, Backspace/Clear to remove). If left empty, default hotkeys (F1 for Console, F3 for GUI) will be automatically restored.", 
            Modulate = new Color(0.65f, 0.7f, 0.78f, 0.8f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        hotkeysBox.AddChild(hotkeyNote);

        hotkeysBox.AddChild(CreateHotkeyRow("Console Hotkey: ", out _consoleHotkeyBtn, () => _consoleHotkeyVal, val => _consoleHotkeyVal = val, GeneralConfig.DefaultConsoleHotkey));
        hotkeysBox.AddChild(CreateHotkeyRow("GUI Menu Overlay Hotkey: ", out _guiHotkeyBtn, () => _guiHotkeyVal, val => _guiHotkeyVal = val, GeneralConfig.DefaultGuiOverlayHotkey));
        hotkeysBox.AddChild(CreateHotkeyRow("Quick God Mode Hotkey: ", out _quickGodModeBtn, () => _quickGodModeVal, val => _quickGodModeVal = val));
        hotkeysBox.AddChild(CreateHotkeyRow("Quick Kill All Enemies Hotkey: ", out _quickKillEnemiesBtn, () => _quickKillEnemiesVal, val => _quickKillEnemiesVal = val));
        hotkeysBox.AddChild(CreateHotkeyRow("Quick Open Shop Hotkey: ", out _quickOpenShopBtn, () => _quickOpenShopVal, val => _quickOpenShopVal = val));

        leftCol.AddChild(CreateSectionCard("Keybindings & Hotkeys", hotkeysBox, new Color(0.4f, 0.85f, 1f)));

        var preRunBox = new VBoxContainer();
        preRunBox.AddThemeConstantOverride("separation", 8);

        var mapRoomRow = new HBoxContainer();
        mapRoomRow.AddChild(new Label { Text = "Map Size (Floors / Room Count): ", CustomMinimumSize = new Vector2(230, 0) });
        _mapRoomCountSpin = new SpinBox { MinValue = 15, MaxValue = 50, Value = 15, Step = 1, TooltipText = "Sets the number of rooms/floors per act (15 to 50). Minimum 15 is required by map generator." }.MakeNumericOnly();
        _mapRoomWarningLabel = new Label
        {
            Text = "  [Warning: >30 rooms may cause unexpected crashes and bugs]",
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

        _goldSlider = AddSliderControl(preRunBox, "Gold Drop Multiplier:", 0.1f, 5.0f, 0.1f, 1.0f);
        _goldSlider.ValueChanged += _ => MarkTweaksModified();
        _shopDiscountSlider = AddSliderControl(preRunBox, "Shop Discount Multiplier:", 0.1f, 2.0f, 0.05f, 1.0f);
        _shopDiscountSlider.ValueChanged += _ => MarkTweaksModified();

        var cardRewardRow = new HBoxContainer();
        cardRewardRow.AddChild(new Label { Text = "Card Choices per Reward: ", CustomMinimumSize = new Vector2(230, 0) });
        _cardRewardSpin = new SpinBox { MinValue = 1, MaxValue = 10, Value = 3 }.MakeNumericOnly();
        _cardRewardSpin.ValueChanged += _ => MarkTweaksModified();
        cardRewardRow.AddChild(_cardRewardSpin);
        preRunBox.AddChild(cardRewardRow);

        var startGoldRow = new HBoxContainer();
        startGoldRow.AddChild(new Label { Text = "Starting Gold Bonus: ", CustomMinimumSize = new Vector2(230, 0) });
        _bonusGoldSpin = new SpinBox { MinValue = 0, MaxValue = 9999, Step = 25, Value = 0 }.MakeNumericOnly();
        _bonusGoldSpin.ValueChanged += _ => MarkTweaksModified();
        startGoldRow.AddChild(_bonusGoldSpin);
        preRunBox.AddChild(startGoldRow);

        var startHpRow = new HBoxContainer();
        startHpRow.AddChild(new Label { Text = "Starting Max HP Bonus: ", CustomMinimumSize = new Vector2(230, 0) });
        _bonusHpSpin = new SpinBox { MinValue = 0, MaxValue = 500, Step = 5, Value = 0 }.MakeNumericOnly();
        _bonusHpSpin.ValueChanged += _ => MarkTweaksModified();
        startHpRow.AddChild(_bonusHpSpin);
        preRunBox.AddChild(startHpRow);

        var startPotionSlotsRow = new HBoxContainer();
        startPotionSlotsRow.AddChild(new Label { Text = "Starting Potion Slots: ", CustomMinimumSize = new Vector2(230, 0) });
        _potionSlotsPreRunSpin = new SpinBox { MinValue = 1, MaxValue = 10, Step = 1, Value = 3, TooltipText = "Default: 3. Leaving at default 3 preserves standard game logic and ascension penalties (e.g. Ascension 4+ Tight Belt starting with 2 slots)." }.MakeNumericOnly();
        _potionSlotsPreRunSpin.ValueChanged += _ => MarkTweaksModified();
        startPotionSlotsRow.AddChild(_potionSlotsPreRunSpin);
        preRunBox.AddChild(startPotionSlotsRow);

        _allowMultipleRelicsCheck = new CheckBox 
        { 
            Text = " Allow Multiple Relics (Equipped relics can reappear in chests, shops, and drops)", 
            TooltipText = "When enabled, relics in your inventory will not be removed from reward/shop/chest grab bags." 
        };
        _allowMultipleRelicsCheck.Toggled += _ => MarkTweaksModified();
        preRunBox.AddChild(_allowMultipleRelicsCheck);

        _forceNeowCheck = new CheckBox 
        { 
            Text = " Spawn Neow at start? (Uncheck to skip Neow and start on map)", 
            TooltipText = "Guarantees Neow blessing when checked. When unchecked, skips Neow and starts directly on the map.",
            ButtonPressed = ConfigManager.Current.PreRunTweaks.ForceNeowBonus
        };
        _forceNeowCheck.Toggled += _ => MarkTweaksModified();
        preRunBox.AddChild(_forceNeowCheck);

        preRunBox.AddChild(new HSeparator());
        var seedHeaderRow = new HBoxContainer();
        seedHeaderRow.AddThemeConstantOverride("separation", 8);
        seedHeaderRow.AddChild(new Label { Text = "--- Run Seed & Procedural Variety ---", Modulate = new Color(0.3f, 0.85f, 1f) });
        seedHeaderRow.AddChild(new Label 
        { 
            Text = "[BETA]", 
            Modulate = new Color(1f, 0.75f, 0.25f),
            TooltipText = "The seeding system is currently in beta." 
        });
        preRunBox.AddChild(seedHeaderRow);

        var seedRow = new HBoxContainer();
        seedRow.AddChild(new Label { Text = "Custom Run Seed: ", CustomMinimumSize = new Vector2(230, 0) });

        _customSeedInput = new LineEdit
        {
            PlaceholderText = "Random (Leave blank for new seed)",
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
            MarkTweaksModified();
            UpdateSeedStatusLabel();
        };
        seedRow.AddChild(_customSeedInput);

        var randomSeedBtn = new Button { Text = " Randomize " };
        randomSeedBtn.Pressed += () =>
        {
            string rand = MegaCrit.Sts2.Core.Helpers.SeedHelper.GetRandomSeed();
            if (_customSeedInput != null)
            {
                _customSeedInput.Text = rand;
            }
            MarkTweaksModified();
            UpdateSeedStatusLabel();
        };
        seedRow.AddChild(randomSeedBtn);

        var clearSeedBtn = new Button { Text = " Clear " };
        clearSeedBtn.Pressed += () =>
        {
            if (_customSeedInput != null)
            {
                _customSeedInput.Text = "";
            }
            MarkTweaksModified();
            UpdateSeedStatusLabel();
        };
        seedRow.AddChild(clearSeedBtn);
        preRunBox.AddChild(seedRow);

        _seedStatusLabel = new Label
        {
            Text = "Procedural: A fresh unique seed will be rolled automatically on embarkation.",
            Modulate = new Color(0.6f, 0.95f, 0.6f)
        };
        preRunBox.AddChild(_seedStatusLabel);

        var activeSeedRow = new HBoxContainer();
        _activeRunSeedLabel = new Label
        {
            Text = "Active Run Seed: (No active run)",
            CustomMinimumSize = new Vector2(320, 0),
            Modulate = new Color(0.7f, 0.7f, 0.7f)
        };
        activeSeedRow.AddChild(_activeRunSeedLabel);

        var copyActiveSeedBtn = new Button { Text = " Copy Active Seed " };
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
            Text = " Force Procedural Encounters (Bypass Tutorial & Discovery Locks)",
            TooltipText = "When enabled (default), bypasses the game's hardcoded tutorial encounters/bosses/card rewards on fresh or modded profiles, ensuring true procedural variety.",
            ButtonPressed = ConfigManager.Current.PreRunTweaks.BypassTutorialAndDiscoveryLocks
        };
        _bypassTutorialCheck.Toggled += _ => MarkTweaksModified();
        preRunBox.AddChild(_bypassTutorialCheck);

        leftCol.AddChild(CreateSectionCard("Pre-Run Tweaks & Map Generation (Pre-Run Only)", preRunBox, new Color(1f, 0.85f, 0.35f)));

        var endlessBox = new VBoxContainer();
        endlessBox.AddThemeConstantOverride("separation", 8);

        _endlessModeCheck = new CheckBox { Text = " Enable Endless Mode (Scale enemies each loop)" };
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
        endlessMultRow.AddChild(new Label { Text = "Endless Loop Scaling Multiplier: ", CustomMinimumSize = new Vector2(230, 0) });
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

        _freeMapNavCheck = new CheckBox { Text = " Free Map Navigation (Click & travel to ANY room freely on map)" };
        _freeMapNavCheck.Toggled += val =>
        {
            if (_isLoadingSettings) return;
            MarkTweaksModified();
            RunTweaksSaveManager.SetFreeMapNavigation(val);
            if (val)
            {
                GameHelper.EnsureCustomRunMode();
            }
            MapGenerationHooks.RefreshMapNavigationState(val);
        };
        endlessBox.AddChild(_freeMapNavCheck);

        leftCol.AddChild(CreateSectionCard("Endless Mode & Map Navigation", endlessBox, new Color(0.8f, 0.55f, 1f)));

        var weightsBox = new VBoxContainer();
        weightsBox.AddThemeConstantOverride("separation", 8);

        var fairNote = new Label
        {
            Text = "Note: Non-default map multipliers mark runs as Seeded/Custom (locks achievements). Keep all at 1.0x for standard runs.",
            Modulate = new Color(1f, 0.8f, 0.4f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        weightsBox.AddChild(fairNote);

        _eliteSlider = AddSliderControl(weightsBox, "Elite Encounter Weight:", 0.0f, 5.0f, 0.1f, 1.0f);
        _eliteSlider.ValueChanged += _ => MarkTweaksModified();
        _shopSlider = AddSliderControl(weightsBox, "Shop Node Weight:", 0.0f, 5.0f, 0.1f, 1.0f);
        _shopSlider.ValueChanged += _ => MarkTweaksModified();
        _eventSlider = AddSliderControl(weightsBox, "Event / Unknown Weight:", 0.0f, 5.0f, 0.1f, 1.0f);
        _eventSlider.ValueChanged += _ => MarkTweaksModified();
        _restSlider = AddSliderControl(weightsBox, "Rest Site Weight:", 0.0f, 5.0f, 0.1f, 1.0f);
        _restSlider.ValueChanged += _ => MarkTweaksModified();
        _combatSlider = AddSliderControl(weightsBox, "Normal Combat Weight:", 0.0f, 5.0f, 0.1f, 1.0f);
        _combatSlider.ValueChanged += _ => MarkTweaksModified();
        _treasureSlider = AddSliderControl(weightsBox, "Treasure Room Multiplier:", 0.0f, 5.0f, 0.1f, 1.0f);
        _treasureSlider.ValueChanged += _ => MarkTweaksModified();

        rightCol.AddChild(CreateSectionCard("Map Node Generation Weights", weightsBox, new Color(0.45f, 0.95f, 0.65f)));

        var enemyBox = new VBoxContainer();
        enemyBox.AddThemeConstantOverride("separation", 8);

        _enemyHpSlider = AddSliderControl(enemyBox, "Enemy Health Multiplier:", 0.1f, 10.0f, 0.1f, 1.0f);
        _enemyHpSlider.ValueChanged += val =>
        {
            if (_isLoadingSettings) return;
            MarkTweaksModified();
            ConfigManager.Current.PreRunTweaks.EnemyHealthMultiplier = (float)val;
            var snap = RunTweaksSaveManager.ActiveSnapshot;
            if (snap?.PreRunTweaks != null)
            {
                snap.PreRunTweaks.EnemyHealthMultiplier = (float)val;
            }
            GameHelper.RescaleActiveMonstersHp();
        };
        _enemyHpSlider.DragEnded += changed => { if (changed) RunTweaksSaveManager.SaveActiveSnapshot(); };

        _enemyDmgSlider = AddSliderControl(enemyBox, "Enemy Damage Multiplier:", 0.0f, 10.0f, 0.1f, 1.0f);
        _enemyDmgSlider.ValueChanged += val =>
        {
            if (_isLoadingSettings) return;
            MarkTweaksModified();
            ConfigManager.Current.PreRunTweaks.EnemyDamageMultiplier = (float)val;
            var snap = RunTweaksSaveManager.ActiveSnapshot;
            if (snap?.PreRunTweaks != null)
            {
                snap.PreRunTweaks.EnemyDamageMultiplier = (float)val;
            }
            GameHelper.RefreshCombatIntents();
        };
        _enemyDmgSlider.DragEnded += changed => { if (changed) RunTweaksSaveManager.SaveActiveSnapshot(); };

        _enemyDefSlider = AddSliderControl(enemyBox, "Enemy Defend/Block Multiplier:", 0.0f, 10.0f, 0.1f, 1.0f);
        _enemyDefSlider.ValueChanged += val =>
        {
            if (_isLoadingSettings) return;
            MarkTweaksModified();
            ConfigManager.Current.PreRunTweaks.EnemyDefendMultiplier = (float)val;
            var snap = RunTweaksSaveManager.ActiveSnapshot;
            if (snap?.PreRunTweaks != null)
            {
                snap.PreRunTweaks.EnemyDefendMultiplier = (float)val;
            }
            GameHelper.RefreshCombatIntents();
        };
        _enemyDefSlider.DragEnded += changed => { if (changed) RunTweaksSaveManager.SaveActiveSnapshot(); };

        rightCol.AddChild(CreateSectionCard("Enemy Multipliers & Scaling", enemyBox, new Color(1f, 0.45f, 0.45f)));

        var playerScalingBox = new VBoxContainer();
        playerScalingBox.AddThemeConstantOverride("separation", 8);

        _playerDmgSlider = AddSliderControl(playerScalingBox, "Player Damage Multiplier:", 0.0f, 10.0f, 0.1f, 1.0f);
        _playerDmgSlider.ValueChanged += val =>
        {
            if (_isLoadingSettings) return;
            MarkTweaksModified();
            ConfigManager.Current.PreRunTweaks.PlayerDamageMultiplier = (float)val;
            var snap = RunTweaksSaveManager.ActiveSnapshot;
            if (snap?.PreRunTweaks != null)
            {
                snap.PreRunTweaks.PlayerDamageMultiplier = (float)val;
            }
            GameHelper.RefreshAllVisibleCards();
        };
        _playerDmgSlider.DragEnded += changed => { if (changed) RunTweaksSaveManager.SaveActiveSnapshot(); };

        _playerDefSlider = AddSliderControl(playerScalingBox, "Player Defend/Block Multiplier:", 0.0f, 10.0f, 0.1f, 1.0f);
        _playerDefSlider.ValueChanged += val =>
        {
            if (_isLoadingSettings) return;
            MarkTweaksModified();
            ConfigManager.Current.PreRunTweaks.PlayerDefendMultiplier = (float)val;
            var snap = RunTweaksSaveManager.ActiveSnapshot;
            if (snap?.PreRunTweaks != null)
            {
                snap.PreRunTweaks.PlayerDefendMultiplier = (float)val;
            }
            GameHelper.RefreshAllVisibleCards();
        };
        _playerDefSlider.DragEnded += changed => { if (changed) RunTweaksSaveManager.SaveActiveSnapshot(); };

        var maxEnergyRow = new HBoxContainer();
        maxEnergyRow.AddChild(new Label { Text = "Max Energy Count: ", CustomMinimumSize = new Vector2(230, 0) });
        _maxEnergySpin = new SpinBox { MinValue = 1, MaxValue = 20, Step = 1, Value = GameHelper.GetPlayerMaxEnergy(), TooltipText = "Sets the baseline Max Energy count. Dynamically reads and syncs with the active game state." }.MakeNumericOnly();
        _maxEnergySpin.ValueChanged += val =>
        {
            if (_isLoadingSettings) return;
            MarkTweaksModified();
            ConfigManager.Current.PreRunTweaks.MaxEnergy = (int)val;
            GameHelper.SetPlayerMaxEnergy((int)val);
        };
        maxEnergyRow.AddChild(_maxEnergySpin);
        playerScalingBox.AddChild(maxEnergyRow);

        rightCol.AddChild(CreateSectionCard("Player & Combat Scaling", playerScalingBox, new Color(0.35f, 0.85f, 1f)));

        return scroll;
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
        if (_eliteSlider != null) _eliteSlider.Editable = allowPreRunEdits;
        if (_shopSlider != null) _shopSlider.Editable = allowPreRunEdits;
        if (_eventSlider != null) _eventSlider.Editable = allowPreRunEdits;
        if (_restSlider != null) _restSlider.Editable = allowPreRunEdits;
        if (_combatSlider != null) _combatSlider.Editable = allowPreRunEdits;
        if (_treasureSlider != null) _treasureSlider.Editable = allowPreRunEdits;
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
        }
    }

    private static HSlider AddSliderControl(Control parent, string labelText, float min, float max, float step, float def)
    {
        var row = new HBoxContainer();
        row.AddChild(new Label { Text = labelText, CustomMinimumSize = new Vector2(230, 0) });

        var slider = new HSlider
        {
            MinValue = min,
            MaxValue = max,
            Step = step,
            Value = def,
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
            _seedStatusLabel.Text = "Procedural: A fresh unique seed will be rolled automatically on embarkation.";
            _seedStatusLabel.Modulate = new Color(0.6f, 0.95f, 0.6f);
        }
        else
        {
            string canonical = MegaCrit.Sts2.Core.Helpers.SeedHelper.CanonicalizeSeed(text);
            _seedStatusLabel.Text = $"Custom Seed: '{canonical}' (Next run will start in Custom Mode with fixed RNG seed)";
            _seedStatusLabel.Modulate = new Color(1f, 0.85f, 0.3f);
        }
    }

    private void UpdateActiveRunSeedDisplay()
    {
        if (_activeRunSeedLabel == null) return;
        string? activeSeed = RunTweaksSaveManager.GetActiveRunSeed();

        if (!string.IsNullOrEmpty(activeSeed))
        {
            _activeRunSeedLabel.Text = $"Active Run Seed: {activeSeed}";
            _activeRunSeedLabel.Modulate = new Color(0.4f, 0.9f, 1f);
        }
        else
        {
            _activeRunSeedLabel.Text = "Active Run Seed: (No active run)";
            _activeRunSeedLabel.Modulate = new Color(0.6f, 0.6f, 0.6f);
        }
    }

    private void LoadSettingsValues()
    {
        _isLoadingSettings = true;
        try
        {
            var tweaks = ConfigManager.Current.PreRunTweaks;
            var sandbox = ConfigManager.Current.CombatSandbox;
            var general = ConfigManager.Current.General;

        _consoleHotkeyVal = string.IsNullOrWhiteSpace(general.ConsoleHotkey) ? GeneralConfig.DefaultConsoleHotkey : general.ConsoleHotkey;
        _guiHotkeyVal = string.IsNullOrWhiteSpace(general.GuiOverlayHotkey) ? GeneralConfig.DefaultGuiOverlayHotkey : general.GuiOverlayHotkey;
        _quickGodModeVal = general.QuickGodModeKey ?? "";
        _quickKillEnemiesVal = general.QuickKillEnemiesKey ?? "";
        _quickOpenShopVal = general.QuickOpenShopKey ?? "";

        if (_consoleHotkeyBtn != null) UpdateHotkeyButtonText(_consoleHotkeyBtn, _consoleHotkeyVal, GeneralConfig.DefaultConsoleHotkey);
        if (_guiHotkeyBtn != null) UpdateHotkeyButtonText(_guiHotkeyBtn, _guiHotkeyVal, GeneralConfig.DefaultGuiOverlayHotkey);
        if (_quickGodModeBtn != null) UpdateHotkeyButtonText(_quickGodModeBtn, _quickGodModeVal);
        if (_quickKillEnemiesBtn != null) UpdateHotkeyButtonText(_quickKillEnemiesBtn, _quickKillEnemiesVal);
        if (_quickOpenShopBtn != null) UpdateHotkeyButtonText(_quickOpenShopBtn, _quickOpenShopVal);

        if (_tweaksRunLockNoticeContainer != null && _tweaksRunLockNoticeLabel != null)
        {
            if (RunTweaksSaveManager.HasActiveRunSnapshot)
            {
                _tweaksRunLockNoticeContainer.Visible = true;
                var activeSnap = RunTweaksSaveManager.ActiveSnapshot;
                string modeText = (activeSnap?.IsCustom ?? false) ? "Custom (Seeded/Fair Mode)" : "Standard (Non-Custom)";
                string endlessText = (RuntimeStateManager.CurrentEndlessLoopCount > 0) ? $", Endless Loop #{RuntimeStateManager.CurrentEndlessLoopCount}" : "";
                _tweaksRunLockNoticeLabel.Text = $"[Active Run In Progress - {modeText}{endlessText}]\nMap generation & starting modifiers are locked to this run's snapshot. Any changes saved below will apply when you start your NEXT run.";
                _tweaksRunLockNoticeLabel.Modulate = new Color(1f, 0.85f, 0.4f);
            }
            else
            {
                _tweaksRunLockNoticeContainer.Visible = true;
                _tweaksRunLockNoticeLabel.Text = "[Ready for Next Run]\nPre-run tweaks and map generation settings configured below will be applied when you embark on your next run.";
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
        if (_goldSlider != null) _goldSlider.Value = tweaks.GoldRewardMultiplier;
        if (_shopDiscountSlider != null) _shopDiscountSlider.Value = tweaks.ShopDiscountMultiplier;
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

        if (_eliteSlider != null) _eliteSlider.Value = tweaks.MapNodeDistribution.EliteWeightMultiplier;
        if (_shopSlider != null) _shopSlider.Value = tweaks.MapNodeDistribution.ShopWeightMultiplier;
        if (_eventSlider != null) _eventSlider.Value = tweaks.MapNodeDistribution.EventWeightMultiplier;
        if (_restSlider != null) _restSlider.Value = tweaks.MapNodeDistribution.RestSiteWeightMultiplier;
        if (_combatSlider != null) _combatSlider.Value = tweaks.MapNodeDistribution.CombatWeightMultiplier;
        if (_treasureSlider != null) _treasureSlider.Value = tweaks.MapNodeDistribution.TreasureRoomMultiplier;

        if (_enemyHpSlider != null) _enemyHpSlider.Value = tweaks.EnemyHealthMultiplier;
        if (_enemyDmgSlider != null) _enemyDmgSlider.Value = tweaks.EnemyDamageMultiplier;
        if (_enemyDefSlider != null) _enemyDefSlider.Value = tweaks.EnemyDefendMultiplier;

        if (_playerDmgSlider != null) _playerDmgSlider.Value = tweaks.PlayerDamageMultiplier;
        if (_playerDefSlider != null) _playerDefSlider.Value = tweaks.PlayerDefendMultiplier;
        if (_maxEnergySpin != null) _maxEnergySpin.Value = tweaks.MaxEnergy;

        var endlessSnap = RunTweaksSaveManager.ActiveSnapshot;
        bool endlessActive = RunTweaksSaveManager.IsEndlessModeActive();
        if (_endlessModeCheck != null) _endlessModeCheck.ButtonPressed = endlessActive;
        if (_endlessMultiplierSpin != null) _endlessMultiplierSpin.Value = endlessSnap?.PreRunTweaks?.EndlessMode?.EnemyScalingMultiplier ?? (tweaks.EndlessMode?.EnemyScalingMultiplier ?? 2.0f);
        if (_freeMapNavCheck != null) _freeMapNavCheck.ButtonPressed = RunTweaksSaveManager.IsFreeMapNavigationActive();

        if (_godModeCheck != null) _godModeCheck.ButtonPressed = RuntimeStateManager.GodModeEnabled;
        if (_infEnergyCheck != null) _infEnergyCheck.ButtonPressed = RuntimeStateManager.InfiniteEnergyEnabled;
        if (_oneHitKillCheck != null) _oneHitKillCheck.ButtonPressed = RuntimeStateManager.OneHitKillEnabled;
        if (_infPotionsCheck != null) _infPotionsCheck.ButtonPressed = RuntimeStateManager.InfinitePotionsEnabled;
        if (_noExhaustCheck != null) _noExhaustCheck.ButtonPressed = RuntimeStateManager.NoCardExhaustEnabled;
        if (_bonusDrawSpin != null) _bonusDrawSpin.Value = sandbox.BonusDrawPerTurn;

        var player = InventoryDirector.GetActivePlayer();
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

    private void SaveSettingsValues()
    {
        if (_isLoadingSettings) return;
        try
        {
            var tweaks = ConfigManager.Current.PreRunTweaks;
            var sandbox = ConfigManager.Current.CombatSandbox;
            var general = ConfigManager.Current.General;

            general.ConsoleHotkey = string.IsNullOrWhiteSpace(_consoleHotkeyVal) ? GeneralConfig.DefaultConsoleHotkey : _consoleHotkeyVal;
            general.GuiOverlayHotkey = string.IsNullOrWhiteSpace(_guiHotkeyVal) ? GeneralConfig.DefaultGuiOverlayHotkey : _guiHotkeyVal;
            general.QuickGodModeKey = _quickGodModeVal ?? "";
            general.QuickKillEnemiesKey = _quickKillEnemiesVal ?? "";
            general.QuickOpenShopKey = _quickOpenShopVal ?? "";

            if (_mapRoomCountSpin != null && GodotObject.IsInstanceValid(_mapRoomCountSpin)) tweaks.MapRoomCount = (int)_mapRoomCountSpin.Value;
            if (_goldSlider != null && GodotObject.IsInstanceValid(_goldSlider)) tweaks.GoldRewardMultiplier = (float)_goldSlider.Value;
            if (_shopDiscountSlider != null && GodotObject.IsInstanceValid(_shopDiscountSlider)) tweaks.ShopDiscountMultiplier = (float)_shopDiscountSlider.Value;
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
                if (_eliteSlider != null && GodotObject.IsInstanceValid(_eliteSlider)) tweaks.MapNodeDistribution.EliteWeightMultiplier = (float)_eliteSlider.Value;
                if (_shopSlider != null && GodotObject.IsInstanceValid(_shopSlider)) tweaks.MapNodeDistribution.ShopWeightMultiplier = (float)_shopSlider.Value;
                if (_eventSlider != null && GodotObject.IsInstanceValid(_eventSlider)) tweaks.MapNodeDistribution.EventWeightMultiplier = (float)_eventSlider.Value;
                if (_restSlider != null && GodotObject.IsInstanceValid(_restSlider)) tweaks.MapNodeDistribution.RestSiteWeightMultiplier = (float)_restSlider.Value;
                if (_combatSlider != null && GodotObject.IsInstanceValid(_combatSlider)) tweaks.MapNodeDistribution.CombatWeightMultiplier = (float)_combatSlider.Value;
                if (_treasureSlider != null && GodotObject.IsInstanceValid(_treasureSlider)) tweaks.MapNodeDistribution.TreasureRoomMultiplier = (float)_treasureSlider.Value;
            }

            if (_enemyHpSlider != null && GodotObject.IsInstanceValid(_enemyHpSlider)) tweaks.EnemyHealthMultiplier = (float)_enemyHpSlider.Value;
            if (_enemyDmgSlider != null && GodotObject.IsInstanceValid(_enemyDmgSlider)) tweaks.EnemyDamageMultiplier = (float)_enemyDmgSlider.Value;
            if (_enemyDefSlider != null && GodotObject.IsInstanceValid(_enemyDefSlider)) tweaks.EnemyDefendMultiplier = (float)_enemyDefSlider.Value;

            if (_playerDmgSlider != null && GodotObject.IsInstanceValid(_playerDmgSlider))
            {
                tweaks.PlayerDamageMultiplier = (float)_playerDmgSlider.Value;
                try { GameHelper.RefreshAllVisibleCards(); } catch { }
            }
            if (_playerDefSlider != null && GodotObject.IsInstanceValid(_playerDefSlider))
            {
                tweaks.PlayerDefendMultiplier = (float)_playerDefSlider.Value;
                try { GameHelper.RefreshAllVisibleCards(); } catch { }
            }
            if (_maxEnergySpin != null && GodotObject.IsInstanceValid(_maxEnergySpin))
            {
                int energyVal = (int)_maxEnergySpin.Value;
                if (energyVal != tweaks.MaxEnergy)
                {
                    tweaks.MaxEnergy = energyVal;
                    try { GameHelper.SetPlayerMaxEnergy(energyVal); } catch { }
                }
            }

            if (tweaks.EndlessMode != null)
            {
                if (_endlessModeCheck != null && GodotObject.IsInstanceValid(_endlessModeCheck)) tweaks.EndlessMode.Enabled = _endlessModeCheck.ButtonPressed;
                if (_endlessMultiplierSpin != null && GodotObject.IsInstanceValid(_endlessMultiplierSpin)) tweaks.EndlessMode.EnemyScalingMultiplier = (float)_endlessMultiplierSpin.Value;
            }
            if (_freeMapNavCheck != null && GodotObject.IsInstanceValid(_freeMapNavCheck))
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
            if (_bonusDrawSpin != null && GodotObject.IsInstanceValid(_bonusDrawSpin)) sandbox.BonusDrawPerTurn = (int)_bonusDrawSpin.Value;

            var snap = RunTweaksSaveManager.ActiveSnapshot;
            if (snap?.PreRunTweaks != null)
            {
                snap.PreRunTweaks.FreeMapNavigation = tweaks.FreeMapNavigation;
                snap.PreRunTweaks.EnemyHealthMultiplier = tweaks.EnemyHealthMultiplier;
                snap.PreRunTweaks.EnemyDamageMultiplier = tweaks.EnemyDamageMultiplier;
                snap.PreRunTweaks.EnemyDefendMultiplier = tweaks.EnemyDefendMultiplier;
                snap.PreRunTweaks.PlayerDamageMultiplier = tweaks.PlayerDamageMultiplier;
                snap.PreRunTweaks.PlayerDefendMultiplier = tweaks.PlayerDefendMultiplier;
                snap.PreRunTweaks.MaxEnergy = tweaks.MaxEnergy;
                if (snap.PreRunTweaks.EndlessMode != null && tweaks.EndlessMode != null)
                {
                    snap.PreRunTweaks.EndlessMode.Enabled = tweaks.EndlessMode.Enabled;
                    snap.PreRunTweaks.EndlessMode.EnemyScalingMultiplier = tweaks.EndlessMode.EnemyScalingMultiplier;
                }
                RunTweaksSaveManager.SaveActiveSnapshot();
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

            ConfigManager.SaveConfig();
            ModLogger.Info("Mod settings saved successfully.");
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

        button.Text = "Press key or mouse thumb button... (Esc: Cancel)";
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
            btn.Text = "None (Assign Key)";
            btn.Modulate = new Color(0.7f, 0.7f, 0.75f);
        }
        else
        {
            btn.Text = $"{displayKey} (Assign Key)";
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
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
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
