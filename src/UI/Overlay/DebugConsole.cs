using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using AIOTweaks.Core;
using AIOTweaks.Core.Config;
using AIOTweaks.Core.Logging;
using AIOTweaks.Core.State;
using AIOTweaks.Cheats;
using AIOTweaks.Hooks;
using AIOTweaks.UI.Menu;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;

namespace AIOTweaks.UI.Overlay;

/// <summary>
/// In-game Godot overlay providing an interactive cheat console, quick toggles, and live log viewer.
/// </summary>
public partial class DebugConsole : CanvasLayer
{
    private PanelContainer? _rootPanel;
    private RichTextLabel? _logLabel;
    private LineEdit? _commandInput;
    private bool _isConsoleVisible = false;
    public static bool IsConsoleVisible { get; private set; } = false;

    private readonly List<string> _commandHistory = new();
    private readonly Queue<ConsoleHelper.ConsoleLogEntry> _logEntries = new();
    private readonly ConcurrentQueue<(string Message, string Color, bool IsWarnOrError)> _pendingLogs = new();
    private OptionButton? _logLevelFilter;
    private LineEdit? _logSearchInput;
    private Button? _copyLogBtn;
    private Tween? _copyBtnTween;
    private bool _logDirty = false;
    private int _renderedLineCount = 0;
    private const int RebuildSlack = 100;
    private int _historyIndex = -1;
    private double _bossRescueCheckTimer = 0;
    private float _lastNonDefaultGameSpeed = 2.0f;
    private PanelContainer? _autocompletePanel;
    private ItemList? _autocompleteList;
    private Label? _autocompleteHintLabel;
    private ConsoleHelper.CompletionContext _autocompleteCtx = new("", "", true, Array.Empty<string>());
    private int _autocompleteIndex = -1;
    private bool _autocompleteUserNavigated = false;
    private bool _suppressAutocomplete = false;

    private static readonly string[] ConsoleCommands =
    [
        "help", "proceed", "nextact", "verbose", "debuglog", "god", "infenergy",
        "onehitkill", "ohk", "killall", "endturn", "gold", "setgold", "heal",
        "damage", "dmg", "setmaxhp", "relic", "rmrelic", "card", "handcard",
        "rmcard", "removecard", "upcard", "upgradecard", "exhaustcard", "exhaust", "movecard",
        "enchantcard", "enchant", "clearenchant", "disenchant", "attr", "attribute",
        "keyword", "loadout", "event", "clearevent", "draw", "energy", "maxenergy", "endless",
        "freeroam", "freemap", "seed", "playerdmg", "dmgmult", "playerdef", "defmult",
        "shop", "openshop", "merchant", "potion", "rmpotion", "clearpotions",
        "potionslots", "status", "power", "rmstatus", "clearstatus", "infpotions",
        "noexhaust", "bonusdraw", "setdraw", "infstars", "stars", "keepblock",
        "noethereal", "noafflict", "block", "orbslot", "orb", "evoke", "summon",
        "forcegold", "enemyhp", "enemydmg", "enemydef", "upgradeall", "removecurses",
        "eventnow", "fight", "setboss", "restsite", "treasure", "speed", "clear",
        "lag", "reset"
    ];

    public override void _Ready()
    {
        ModLogger.Verbose("DebugConsole", "_Ready called: setting Layer=128, constructing UI...");
        ProcessMode = ProcessModeEnum.Always;
        Layer = 128;
        SetupUI();

        ModLogger.OnLogged += OnLogReceived;

        SetConsoleVisibility(ConfigManager.Current.UI.ShowDebugConsoleOnStart);
        ModLogger.Debug("DebugConsole initialized and ready.");
    }

    public override void _ExitTree()
    {
        ModLogger.Verbose("DebugConsole", "_ExitTree called: cleaning up listeners and blocking state...");
        _isConsoleVisible = false;
        IsConsoleVisible = false;
        UpdateBlockingState(false);
        ModLogger.OnLogged -= OnLogReceived;
        _pendingLogs.Clear();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (_isConsoleVisible)
        {
            DrainPendingLogs();
        }
        if (RuntimeStateManager.CurrentEndlessLoopCount > 0)
        {
            _bossRescueCheckTimer += delta;
            if (_bossRescueCheckTimer >= 0.25)
            {
                _bossRescueCheckTimer = 0;
                EndlessModeHooks.RescueBossRoomProceed();
            }
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouseButton mouseEvent && mouseEvent.Pressed)
        {
            if (ModSettingsDialog.IsAssigningHotkey() || ModSettingsDialog.IsDialogOpen())
            {
                return;
            }

            HandleHotkeyEvent(mouseEvent);
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo)
        {
            HandleHotkeyEvent(keyEvent);
        }

        if (_isConsoleVisible)
        {
            GetViewport().SetInputAsHandled();
        }
    }

    private bool HandleHotkeyEvent(InputEvent @event)
    {
        var general = ConfigManager.Current?.General;
        if (general == null || !general.Enabled)
        {
            return false;
        }

        if (ModSettingsDialog.IsAssigningHotkey())
        {
            return false;
        }

        string consoleHotkey = !string.IsNullOrWhiteSpace(general.ConsoleHotkey) && !general.ConsoleHotkey.Equals("None", StringComparison.OrdinalIgnoreCase)
            ? general.ConsoleHotkey
            : GeneralConfig.DefaultConsoleHotkey;
        if (GameHelper.IsHotkeyMatch(@event, consoleHotkey))
        {
            ModLogger.Verbose("DebugConsole", "Console hotkey matched. Toggling visibility...");
            ToggleConsoleVisibility();
            GetViewport().SetInputAsHandled();
            return true;
        }

        if (_isConsoleVisible && @event is InputEventKey keyEvent && keyEvent.Keycode == Key.Escape)
        {
            if (_autocompletePanel is { Visible: true })
            {
                HideAutocomplete();
                GetViewport().SetInputAsHandled();
                return true;
            }
            ModLogger.Verbose("DebugConsole", "Escape key pressed while console visible. Closing console...");
            SetConsoleVisibility(false);
            GetViewport().SetInputAsHandled();
            return true;
        }

        if (!_isConsoleVisible)
        {
            var focusOwner = GetViewport()?.GuiGetFocusOwner();
            if (focusOwner is LineEdit or TextEdit)
            {
                return false;
            }

            if (GameHelper.IsShopMenuOpen() && @event is InputEventKey escKey && escKey.Keycode == Key.Escape)
            {
                ModLogger.Verbose("DebugConsole", "Escape key pressed while shop overlay visible. Closing shop...");
                GameHelper.CloseShopMenu();
                GetViewport().SetInputAsHandled();
                return true;
            }

            string guiHotkey = !string.IsNullOrWhiteSpace(general.GuiOverlayHotkey) && !general.GuiOverlayHotkey.Equals("None", StringComparison.OrdinalIgnoreCase)
                ? general.GuiOverlayHotkey
                : GeneralConfig.DefaultGuiOverlayHotkey;
            if (GameHelper.IsHotkeyMatch(@event, guiHotkey))
            {
                ModLogger.Verbose("DebugConsole", $"GUI overlay hotkey matched ({guiHotkey}). Toggling ModSettingsDialog...");
                ModSettingsDialog.ToggleDialog();
                GetViewport().SetInputAsHandled();
                return true;
            }

            if (GameHelper.IsHotkeyMatch(@event, general.QuickOpenShopKey))
            {
                ModLogger.Verbose("DebugConsole", "Quick Open Shop hotkey matched. Toggling Shop Menu...");
                GameHelper.OpenShopMenu();
                GetViewport().SetInputAsHandled();
                return true;
            }

            if (GameHelper.IsHotkeyMatch(@event, general.QuickGodModeKey))
            {
                ModLogger.Verbose("DebugConsole", "Quick God Mode hotkey matched. Toggling GodMode...");
                CombatDirector.ToggleGodMode();
                GetViewport().SetInputAsHandled();
                return true;
            }

            if (GameHelper.IsHotkeyMatch(@event, general.QuickKillEnemiesKey))
            {
                ModLogger.Verbose("DebugConsole", "Quick Kill Enemies hotkey matched. Invoking KillAllEnemies...");
                CombatDirector.KillAllEnemies();
                GetViewport().SetInputAsHandled();
                return true;
            }

            if (GameHelper.IsHotkeyMatch(@event, general.QuickInfiniteEnergyKey))
            {
                ModLogger.Verbose("DebugConsole", "Quick Infinite Energy hotkey matched. Toggling InfiniteEnergy...");
                CombatDirector.ToggleInfiniteEnergy();
                GetViewport().SetInputAsHandled();
                return true;
            }

            if (GameHelper.IsHotkeyMatch(@event, general.QuickOneHitKillKey))
            {
                ModLogger.Verbose("DebugConsole", "Quick One-Hit Kill hotkey matched. Toggling OneHitKill...");
                CombatDirector.ToggleOneHitKill();
                GetViewport().SetInputAsHandled();
                return true;
            }

            if (GameHelper.IsHotkeyMatch(@event, general.QuickFreeMapNavKey))
            {
                bool newState = !RunTweaksSaveManager.IsFreeMapNavigationActive();
                ModLogger.Verbose("DebugConsole", $"Quick Free Map Nav hotkey matched. Toggling FreeMapNavigation -> {newState}...");
                RunTweaksSaveManager.SetFreeMapNavigation(newState);
                FreeMapNavigationHooks.RefreshMapNavigationState(newState);
                ConfigManager.SaveConfig();
                GetViewport().SetInputAsHandled();
                return true;
            }

            if (GameHelper.IsHotkeyMatch(@event, general.QuickEndTurnKey))
            {
                ModLogger.Verbose("DebugConsole", "Quick End Turn hotkey matched. Invoking EndTurn...");
                CombatDirector.EndTurn();
                GetViewport().SetInputAsHandled();
                return true;
            }

            if (GameHelper.IsHotkeyMatch(@event, general.QuickGameSpeedKey))
            {
                float currentScale = (float)Engine.TimeScale;
                float targetScale;
                if (Math.Abs(currentScale - 1.0f) > 0.05f)
                {
                    _lastNonDefaultGameSpeed = currentScale;
                    targetScale = 1.0f;
                }
                else
                {
                    float configured = ConfigManager.Current?.PreRunTweaks?.GameSpeedMultiplier ?? 1.0f;
                    targetScale = Math.Abs(configured - 1.0f) > 0.05f ? configured : _lastNonDefaultGameSpeed;
                }
                float applied = RuntimeStateManager.SetGameSpeed(targetScale);
                ConfigManager.SaveConfig();
                ModLogger.Verbose("DebugConsole", $"Quick Game Speed hotkey matched. Toggled speed -> {applied:F2}x.");
                GetViewport().SetInputAsHandled();
                return true;
            }
        }

        return false;
    }

    public void ToggleConsoleVisibility()
    {
        SetConsoleVisibility(!_isConsoleVisible);
    }

    public void SetConsoleVisibility(bool visible)
    {
        ModLogger.Verbose("DebugConsole", $"SetConsoleVisibility: {visible}");
        _isConsoleVisible = visible;
        IsConsoleVisible = visible;
        if (_rootPanel != null)
        {
            _rootPanel.Visible = visible;
            if (visible)
            {
                DrainPendingLogs();
                if (_logDirty)
                {
                    RebuildLogView();
                }
                _commandInput?.GrabFocus();
                UpdateBlockingState(true);
            }
            else
            {
                HideAutocomplete();
                _commandInput?.ReleaseFocus();
                UpdateBlockingState(false);
            }
        }
    }

    private void UpdateBlockingState(bool block)
    {
        try
        {
            var hotkeyManager = NGame.Instance?.HotkeyManager;
            if (hotkeyManager != null && GodotObject.IsInstanceValid(hotkeyManager))
            {
                var targetNode = (Node?)_rootPanel ?? this;
                if (block)
                {
                    hotkeyManager.AddBlockingScreen(targetNode);
                    ModLogger.Verbose("DebugConsole", "DebugConsole: In-game hotkey input disabled while console is shown.");
                }
                else
                {
                    hotkeyManager.RemoveBlockingScreen(targetNode);
                    ModLogger.Verbose("DebugConsole", "DebugConsole: In-game hotkey input restored.");
                }
            }
        }
        catch (Exception ex)
        {
            ModLogger.Debug($"DebugConsole UpdateBlockingState note: {ex.Message}");
        }
    }

    private void SetupUI()
    {
        _rootPanel = new PanelContainer
        {
            Name = "DebugConsolePanel",
            AnchorLeft = 0.05f,
            AnchorTop = 0.05f,
            AnchorRight = 0.95f,
            AnchorBottom = 0.65f,
            Theme = ModSettingsDialog.CreateModTheme(),
            Visible = false
        };
        AddChild(_rootPanel);

        var vbox = new VBoxContainer { Name = "MainLayout" };
        vbox.AddThemeConstantOverride("separation", 6);
        vbox.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _rootPanel.AddChild(vbox);

        var headerHBox = new HBoxContainer();
        headerHBox.AddThemeConstantOverride("separation", 8);
        var title = new Label { Text = " [AIOTweaks] Slay the Spire 2 Sandbox & Debug Console ", Modulate = new Color(0.3f, 0.85f, 1f) };
        _copyLogBtn = new Button
        {
            Text = "Copy Log",
            Icon = AIOTweaks.UI.Menu.ModIcons.Get("copy", new Color(0.55f, 0.85f, 1f)),
            TooltipText = "Copy currently visible console log lines to the clipboard"
        };
        _copyLogBtn.Pressed += CopyFilteredLogsToClipboard;
        var closeBtn = new Button { Text = " X " };
        closeBtn.Pressed += () => SetConsoleVisibility(false);
        headerHBox.AddChild(title);
        headerHBox.AddSpacer(false);
        headerHBox.AddChild(_copyLogBtn);
        headerHBox.AddChild(closeBtn);
        vbox.AddChild(headerHBox);

        var logFilterRow = new HBoxContainer();
        logFilterRow.AddThemeConstantOverride("separation", 8);
        _logLevelFilter = new OptionButton { CustomMinimumSize = new Vector2(130, 0) };
        _logLevelFilter.AddItem("All Logs", 0);
        _logLevelFilter.AddItem("Warn + Error", 1);
        _logLevelFilter.ItemSelected += _ => RebuildLogView();
        _logSearchInput = new LineEdit
        {
            PlaceholderText = "Filter log output...",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClearButtonEnabled = true
        };
        _logSearchInput.TextChanged += _ => RebuildLogView();
        logFilterRow.AddChild(_logLevelFilter);
        logFilterRow.AddChild(_logSearchInput);
        vbox.AddChild(logFilterRow);

        _logLabel = new RichTextLabel
        {
            Name = "ConsoleLog",
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            ScrollFollowing = true,
            BbcodeEnabled = true
        };
        vbox.AddChild(_logLabel);

        var inputHBox = new HBoxContainer();
        var promptLabel = new Label { Text = "> " };
        _commandInput = new LineEdit
        {
            PlaceholderText = "Type command (autocomplete opens as you type; Tab/Click to complete)...",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        _commandInput.TextChanged += text =>
        {
            if (!_suppressAutocomplete)
            {
                UpdateAutocomplete(text);
            }
        };
        _commandInput.TextSubmitted += ExecuteCommand;
        _commandInput.GuiInput += @event =>
        {
            if (@event is InputEventKey keyEvent && keyEvent.Pressed)
            {
                if (keyEvent.Keycode == Key.Tab && !keyEvent.Echo)
                {
                    if (_autocompletePanel is { Visible: true } && _autocompleteCtx.Matches.Count > 0)
                    {
                        ApplyAutocompleteSelection(Math.Max(0, _autocompleteIndex));
                    }
                    else
                    {
                        UpdateAutocomplete(_commandInput.Text);
                        if (_autocompleteCtx.Matches.Count > 0)
                        {
                            ApplyAutocompleteSelection(0);
                        }
                    }
                    GetViewport().SetInputAsHandled();
                }
                else if (keyEvent.Keycode == Key.Up && !keyEvent.Echo)
                {
                    if (_autocompletePanel is { Visible: true } && _autocompleteCtx.Matches.Count > 0)
                    {
                        int count = _autocompleteCtx.Matches.Count;
                        _autocompleteIndex = _autocompleteIndex <= 0 ? count - 1 : _autocompleteIndex - 1;
                        _autocompleteList?.Select(_autocompleteIndex);
                        _autocompleteList?.EnsureCurrentIsVisible();
                        _autocompleteUserNavigated = true;
                        GetViewport().SetInputAsHandled();
                    }
                    else if (_commandHistory.Count > 0)
                    {
                        _historyIndex = Math.Clamp(_historyIndex - 1, 0, _commandHistory.Count - 1);
                        _commandInput.Text = _commandHistory[_historyIndex];
                        _commandInput.CaretColumn = _commandInput.Text.Length;
                        HideAutocomplete();
                        GetViewport().SetInputAsHandled();
                    }
                }
                else if (keyEvent.Keycode == Key.Down && !keyEvent.Echo)
                {
                    if (_autocompletePanel is { Visible: true } && _autocompleteCtx.Matches.Count > 0)
                    {
                        int count = _autocompleteCtx.Matches.Count;
                        _autocompleteIndex = (_autocompleteIndex + 1) % count;
                        _autocompleteList?.Select(_autocompleteIndex);
                        _autocompleteList?.EnsureCurrentIsVisible();
                        _autocompleteUserNavigated = true;
                        GetViewport().SetInputAsHandled();
                    }
                    else if (_commandHistory.Count > 0)
                    {
                        _historyIndex = Math.Clamp(_historyIndex + 1, 0, _commandHistory.Count);
                        if (_historyIndex < _commandHistory.Count)
                        {
                            _commandInput.Text = _commandHistory[_historyIndex];
                        }
                        else
                        {
                            _commandInput.Text = string.Empty;
                        }
                        _commandInput.CaretColumn = _commandInput.Text.Length;
                        HideAutocomplete();
                        GetViewport().SetInputAsHandled();
                    }
                }
                else if ((keyEvent.Keycode == Key.Enter || keyEvent.Keycode == Key.KpEnter) && !keyEvent.Echo)
                {
                    if (_autocompletePanel is { Visible: true } &&
                        _autocompleteUserNavigated &&
                        _autocompleteIndex >= 0 &&
                        _autocompleteIndex < _autocompleteCtx.Matches.Count)
                    {
                        ApplyAutocompleteSelection(_autocompleteIndex);
                        GetViewport().SetInputAsHandled();
                    }
                }
                else if (keyEvent.Keycode == Key.Escape)
                {
                    if (_autocompletePanel is { Visible: true })
                    {
                        HideAutocomplete();
                    }
                    else
                    {
                        SetConsoleVisibility(false);
                    }
                    GetViewport().SetInputAsHandled();
                }
            }
        };
        var sendBtn = new Button { Text = " Run " };
        sendBtn.Pressed += () =>
        {
            if (_commandInput != null && !string.IsNullOrWhiteSpace(_commandInput.Text))
            {
                ExecuteCommand(_commandInput.Text);
            }
        };

        inputHBox.AddChild(promptLabel);
        inputHBox.AddChild(_commandInput);
        inputHBox.AddChild(sendBtn);
        vbox.AddChild(inputHBox);

        SetupAutocompletePopup();
    }

    private void SetupAutocompletePopup()
    {
        var popupStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.04f, 0.055f, 0.085f, 0.96f),
            BorderColor = new Color(0.28f, 0.52f, 0.90f, 0.85f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomLeft = 4,
            CornerRadiusBottomRight = 4,
            ContentMarginLeft = 6,
            ContentMarginRight = 6,
            ContentMarginTop = 4,
            ContentMarginBottom = 4
        };

        _autocompletePanel = new PanelContainer
        {
            Name = "AutocompletePopup",
            Visible = false,
            Theme = ModSettingsDialog.CreateModTheme(),
            ZIndex = 10
        };
        _autocompletePanel.AddThemeStyleboxOverride("panel", popupStyle);
        AddChild(_autocompletePanel);

        var popupVBox = new VBoxContainer();
        popupVBox.AddThemeConstantOverride("separation", 2);
        _autocompletePanel.AddChild(popupVBox);

        var selectedStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.16f, 0.24f, 0.38f, 0.92f),
            CornerRadiusTopLeft = 3,
            CornerRadiusTopRight = 3,
            CornerRadiusBottomLeft = 3,
            CornerRadiusBottomRight = 3
        };

        _autocompleteList = new ItemList
        {
            FocusMode = Control.FocusModeEnum.None,
            SelectMode = ItemList.SelectModeEnum.Single,
            AllowReselect = true,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        _autocompleteList.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        _autocompleteList.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        _autocompleteList.AddThemeStyleboxOverride("selected", selectedStyle);
        _autocompleteList.AddThemeStyleboxOverride("selected_focus", selectedStyle);
        _autocompleteList.AddThemeColorOverride("font_color", new Color(0.88f, 0.91f, 0.96f));
        _autocompleteList.AddThemeColorOverride("font_selected_color", new Color(1.0f, 0.88f, 0.30f));
        _autocompleteList.AddThemeColorOverride("font_hovered_color", Colors.White);
        _autocompleteList.AddThemeFontSizeOverride("font_size", 14);
        _autocompleteList.AddThemeConstantOverride("v_separation", 2);
        _autocompleteList.ItemClicked += (index, _, mouseBtn) =>
        {
            if (mouseBtn == (long)MouseButton.Left)
            {
                ApplyAutocompleteSelection((int)index);
            }
        };
        popupVBox.AddChild(_autocompleteList);

        _autocompleteHintLabel = new Label
        {
            Text = "Tab: complete • ↑↓: select",
            ClipText = true,
            Modulate = new Color(0.62f, 0.68f, 0.78f)
        };
        _autocompleteHintLabel.AddThemeFontSizeOverride("font_size", 11);
        popupVBox.AddChild(_autocompleteHintLabel);
    }

    private void DrainPendingLogs()
    {
        while (_pendingLogs.TryDequeue(out var item))
        {
            foreach (var entry in ConsoleHelper.CreateColoredEntries(item.Message, item.Color, item.IsWarnOrError))
            {
                AppendEntry(entry);
            }
        }
    }

    private void AppendEntry(ConsoleHelper.ConsoleLogEntry entry)
    {
        _logEntries.Enqueue(entry);
        while (_logEntries.Count > MaxConsoleLogLines)
        {
            _logEntries.Dequeue();
        }

        if (!_isConsoleVisible || _logLabel == null || !GodotObject.IsInstanceValid(_logLabel))
        {
            _logDirty = true;
            return;
        }

        if (_logDirty)
        {
            RebuildLogView();
            return;
        }

        if (!MatchesActiveLogFilter(entry)) return;

        if (_renderedLineCount >= MaxConsoleLogLines + RebuildSlack)
        {
            RebuildLogView();
            return;
        }

        _logLabel.AppendText($"{entry.Bbcode}\n");
        _renderedLineCount++;
    }

    private void LogColored(string plainText, string color, bool isWarnOrError = false, bool alwaysVisible = true)
    {
        foreach (var entry in ConsoleHelper.CreateColoredEntries(plainText, color, isWarnOrError, alwaysVisible))
        {
            AppendEntry(entry);
        }
    }

    private void LogToConsole(string bbcodeText, bool isWarnOrError = false, bool alwaysVisible = true)
    {
        var entry = new ConsoleHelper.ConsoleLogEntry(bbcodeText, TextFormatting.CleanBbCode(bbcodeText), isWarnOrError, alwaysVisible);
        AppendEntry(entry);
    }

    private bool MatchesActiveLogFilter(ConsoleHelper.ConsoleLogEntry entry)
    {
        bool warnOnly = _logLevelFilter != null && _logLevelFilter.Selected == 1;
        return ConsoleHelper.MatchesFilter(entry, warnOnly, _logSearchInput?.Text);
    }

    private void RebuildLogView()
    {
        if (_logLabel == null || !GodotObject.IsInstanceValid(_logLabel)) return;
        _logLabel.Clear();

        bool warnOnly = _logLevelFilter != null && _logLevelFilter.Selected == 1;
        string query = _logSearchInput?.Text ?? "";
        var matched = new List<string>();
        foreach (var entry in ConsoleHelper.FilterLogEntries(_logEntries, warnOnly, query))
        {
            matched.Add(entry.Bbcode);
        }

        if (matched.Count > 0)
        {
            _logLabel.AppendText(string.Join("\n", matched) + "\n");
        }
        _renderedLineCount = matched.Count;
        _logDirty = false;
    }

    private void CopyFilteredLogsToClipboard()
    {
        bool warnOnly = _logLevelFilter != null && _logLevelFilter.Selected == 1;
        string query = _logSearchInput?.Text ?? "";
        var lines = ConsoleHelper.FilterLogEntries(_logEntries, warnOnly, query)
            .Select(e => e.PlainText)
            .ToList();

        if (lines.Count > 0)
        {
            DisplayServer.ClipboardSet(string.Join("\n", lines));
            FlashCopyButton($" Copied ({lines.Count})! ");
        }
        else
        {
            FlashCopyButton(" Nothing to Copy ");
        }
    }

    private void FlashCopyButton(string label)
    {
        if (_copyLogBtn == null || !GodotObject.IsInstanceValid(_copyLogBtn)) return;

        if (_copyBtnTween != null && GodotObject.IsInstanceValid(_copyBtnTween))
        {
            _copyBtnTween.Kill();
            _copyBtnTween = null;
        }

        _copyLogBtn.Text = label;
        float speedScale = 1f / Math.Clamp((float)Engine.TimeScale, 0.1f, 10f);
        if (Engine.TimeScale <= 0.05) speedScale = 1f;

        _copyBtnTween = _copyLogBtn.CreateTween().SetSpeedScale(speedScale);
        _copyBtnTween.TweenInterval(1.5);
        _copyBtnTween.TweenCallback(Callable.From(() =>
        {
            if (_copyLogBtn != null && GodotObject.IsInstanceValid(_copyLogBtn))
            {
                _copyLogBtn.Text = " Copy Log ";
            }
        }));
    }

    private void UpdateAutocomplete(string text)
    {
        if (_autocompletePanel == null || _autocompleteList == null || _commandInput == null ||
            !GodotObject.IsInstanceValid(_autocompletePanel) ||
            !GodotObject.IsInstanceValid(_autocompleteList) ||
            !GodotObject.IsInstanceValid(_commandInput))
        {
            return;
        }

        _autocompleteCtx = ConsoleHelper.GetSuggestions(text, ConsoleCommands, GetArgumentCandidates, maxResults: 50);
        if (_autocompleteCtx.Matches.Count == 0)
        {
            HideAutocomplete();
            return;
        }

        _autocompleteList.Clear();
        Font? listFont = _autocompleteList.GetThemeFont("font");
        float maxItemWidth = 0f;
        foreach (string match in _autocompleteCtx.Matches)
        {
            _autocompleteList.AddItem(match);
            if (listFont != null)
            {
                float w = listFont.GetStringSize(match, HorizontalAlignment.Left, -1, 14).X;
                if (w > maxItemWidth) maxItemWidth = w;
            }
        }

        _autocompleteIndex = 0;
        _autocompleteUserNavigated = false;
        _autocompleteList.Select(0);
        _autocompleteList.EnsureCurrentIsVisible();

        if (_autocompleteHintLabel != null && GodotObject.IsInstanceValid(_autocompleteHintLabel))
        {
            int count = _autocompleteCtx.Matches.Count;
            string countText = count == 1 ? "1 match" : $"{count} matches";
            _autocompleteHintLabel.Text = $"{countText} • Tab: complete • ↑↓: select";
        }

        Rect2 inputRect = _commandInput.GetGlobalRect();
        Vector2 viewportSize = GetViewport()?.GetVisibleRect().Size ?? new Vector2(1920f, 1080f);
        float prefixOffset = 0f;
        if (!string.IsNullOrEmpty(_autocompleteCtx.Prefix))
        {
            Font? inputFont = _commandInput.GetThemeFont("font");
            int inputFontSize = _commandInput.GetThemeFontSize("font_size");
            if (inputFont != null)
            {
                prefixOffset = inputFont.GetStringSize(_autocompleteCtx.Prefix, HorizontalAlignment.Left, -1, inputFontSize).X + 8f;
            }
        }

        float width = Math.Clamp(maxItemWidth + 36f, 240f, 460f);
        float height = Math.Min(_autocompleteCtx.Matches.Count, 8) * 24f + 32f;
        float desiredX = inputRect.Position.X + prefixOffset;
        float x = Math.Clamp(desiredX, 8f, Math.Max(8f, viewportSize.X - width - 8f));
        float belowY = inputRect.Position.Y + inputRect.Size.Y + 4f;
        float y = belowY + height <= viewportSize.Y - 8f
            ? belowY
            : Math.Max(8f, inputRect.Position.Y - height - 4f);

        _autocompletePanel.Position = new Vector2(x, y);
        _autocompletePanel.Size = new Vector2(width, height);
        _autocompletePanel.Visible = true;
    }

    private void ApplyAutocompleteSelection(int index)
    {
        if (_commandInput == null || !GodotObject.IsInstanceValid(_commandInput)) return;
        if (index < 0 || index >= _autocompleteCtx.Matches.Count) return;

        string completed = ConsoleHelper.ApplySuggestion(_autocompleteCtx, _autocompleteCtx.Matches[index]);
        _suppressAutocomplete = true;
        _commandInput.Text = completed;
        _commandInput.CaretColumn = completed.Length;
        _suppressAutocomplete = false;

        _commandInput.GrabFocus();
        UpdateAutocomplete(completed);
    }

    private void HideAutocomplete()
    {
        if (_autocompletePanel != null && GodotObject.IsInstanceValid(_autocompletePanel))
        {
            _autocompletePanel.Visible = false;
        }
        if (_autocompleteList != null && GodotObject.IsInstanceValid(_autocompleteList))
        {
            _autocompleteList.Clear();
        }
        _autocompleteCtx = new ConsoleHelper.CompletionContext("", "", true, Array.Empty<string>());
        _autocompleteIndex = -1;
        _autocompleteUserNavigated = false;
    }

    private static IEnumerable<string> GetArgumentCandidates(string cmd, int argIndex)
    {
        string lower = cmd.ToLowerInvariant();
        return argIndex switch
        {
            0 => lower switch
            {
                "relic" or "rmrelic" => GameHelper.GetAllRelicIds(),
                "card" or "handcard" or "rmcard" or "removecard" or "upcard" or "upgradecard" or "exhaustcard" or "exhaust" or "movecard" or "enchant" or "enchantcard" or "disenchant" or "clearenchant" or "attr" or "attribute" or "keyword" => GameHelper.GetAllCardIds(),
                "loadout" => new[] { "list", "save", "load", "delete", "export", "import" },
                "potion" or "rmpotion" => GameHelper.GetAllPotionIds(),
                "event" or "eventnow" => GameHelper.GetAllEventIds(),
                "status" or "power" or "rmstatus" => GameHelper.GetAllPowerIds(),
                "fight" or "setboss" => GameHelper.GetAllEncounterIds(),
                "orb" => GameHelper.GetAllOrbIds(),
                "endless" => new[] { "on", "off", "loop", "status" },
                "freeroam" or "freemap" => new[] { "on", "off" },
                "seed" => new[] { "clear", "roll", "status" },
                "lag" => new[] { "on", "off", "status" },
                "clearstatus" => new[] { "player", "all" },
                "evoke" => new[] { "all", "1", "2", "3" },
                _ => Array.Empty<string>()
            },
            1 => lower switch
            {
                "enchant" or "enchantcard" => GameHelper.GetAllEnchantmentIds(),
                "movecard" => new[] { "hand", "draw", "discard", "exhaust" },
                "loadout" => LoadoutStore.List(ConfigManager.GetLoadoutsFilePath()),
                "attr" or "attribute" or "keyword" => GameHelper.GetAllCardKeywords().Select(k => k.ToString()),
                "card" => new[] { "true", "false" },
                "block" or "rmstatus" => new[] { "player", "all" },
                _ => Array.Empty<string>()
            },
            2 => lower switch
            {
                "attr" or "attribute" or "keyword" => new[] { "add", "remove", "toggle" },
                "loadout" => new[] { "replace", "append" },
                "status" or "power" => new[] { "player", "all" },
                _ => Array.Empty<string>()
            },
            _ => Array.Empty<string>()
        };
    }

    private void LogError(string text, ErrorType type = ErrorType.General)
    {
        string color = ModLogger.GetErrorColor(text, type);
        foreach (var entry in ConsoleHelper.CreateColoredEntries(text, color, isWarnOrError: true))
        {
            AppendEntry(entry);
        }
    }

    private void ClearLog()
    {
        ModLogger.Flush();
        _pendingLogs.Clear();
        _logEntries.Clear();
        _renderedLineCount = 0;
        _logDirty = false;
        if (_logLabel != null && GodotObject.IsInstanceValid(_logLabel))
        {
            _logLabel.Clear();
            LogColored("--- Log Cleared ---", "gray");
        }
    }

    private void OnLogReceived(LogLevel level, string message)
    {
#if !DEBUG
        if (level == LogLevel.Debug) return;
#endif
        string color = level switch
        {
            LogLevel.Debug => "gray",
            LogLevel.Info => "white",
            LogLevel.Warn => "yellow",
            LogLevel.Error => ModLogger.GetErrorColor(message),
            _ => "white"
        };

        bool isWarnOrError = level == LogLevel.Warn || level == LogLevel.Error;
        _pendingLogs.Enqueue((message, color, isWarnOrError));
        while (_pendingLogs.Count > MaxConsoleLogLines * 2 && _pendingLogs.TryDequeue(out _)) { }
    }
}
