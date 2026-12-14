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
        "rmcard", "removecard", "upcard", "upgradecard", "exhaustcard", "exhaust",
        "enchantcard", "enchant", "clearenchant", "disenchant", "attr", "attribute",
        "keyword", "event", "clearevent", "draw", "energy", "maxenergy", "endless",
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
                if (newState)
                {
                    GameHelper.EnsureCustomRunMode();
                }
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

    private void ExecuteCommand(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return;

        HideAutocomplete();
        string trimmed = input.Trim();
        ModLogger.Verbose("DebugConsole", $"ExecuteCommand: '{trimmed}'");
        _commandHistory.Add(trimmed);
        _historyIndex = _commandHistory.Count;
        if (_commandInput != null) _commandInput.Text = string.Empty;

        LogColored($"> {trimmed}", "yellow");

        string[] parts = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string cmd = parts[0].ToLowerInvariant();

        switch (cmd)
        {
            case "help":
                LogColored("Commands available:\n" +
                           "  [Combat & Toggles]\n" +
                           "    god, infenergy, onehitkill (ohk), killall, endturn, infpotions, noexhaust\n" +
                           "    infstars, keepblock, noethereal, noafflict, block <amount> [player|enemyIdx|all]\n" +
                           "  [Player, Resources & Orbs]\n" +
                           "    gold <amt>, setgold <amt>, forcegold <amt|clear>, heal <amt>, damage <amt> (dmg)\n" +
                           "    setmaxhp <amt>, energy <amt>, maxenergy <amt>, stars <amt>, draw <count>\n" +
                           "    bonusdraw <0-10>, setdraw <count|clear>, orbslot <amt>, orb <orbId> [count], evoke [count|all] [keep|count], summon <amt>\n" +
                           "  [Cards & Deck]\n" +
                           "    card <id> [true/false], handcard <id>, rmcard <id>, upcard <id> [+/-levels], upgradeall, removecurses\n" +
                           "    exhaust <id>, enchant <cardId> <enchId> [amt], disenchant <id>, attr <cardId> <kw> [add|remove|toggle]\n" +
                           "  [Relics, Potions & Statuses]\n" +
                           "    relic <id>, rmrelic <id>, potion <id> [slot], rmpotion <id|slot>, clearpotions, potionslots <1-10>\n" +
                           "    status <powerId> <amt> [player|enemyIdx|all] (power), rmstatus <powerId> [player|enemyIdx|all], clearstatus [player|enemyIdx|all]\n" +
                           "  [Multipliers & Speed]\n" +
                           "    playerdmg <mult>, playerdef <mult>, enemyhp <mult>, enemydmg <mult>, enemydef <mult>, speed <0.5-4.0>\n" +
                           "  [Events, Rooms & Navigation]\n" +
                           "    event <id>, eventnow <id>, clearevent, shop, restsite, treasure, fight <encounterId>, setboss <encounterId>\n" +
                           "    freeroam [on/off], endless [on/off/loop <n>/status], seed [val/clear/roll/status], proceed (nextact)\n" +
                           "  [System]\n" +
                           "    help, verbose, lag [on/off/status], clear, reset", "cyan");
                break;

            case "proceed":
            case "nextact":
                if (RunManager.Instance?.ActChangeSynchronizer != null)
                {
                    EndlessModeHooks.ActChangeSyncLastActField
                        ?.SetValue(RunManager.Instance.ActChangeSynchronizer, -1);
                    RunManager.Instance.ActChangeSynchronizer.SetLocalPlayerReady();
                    LogToConsole("[color=green]Invoked ActChangeSynchronizer.SetLocalPlayerReady(). Transitioning to next act...[/color]");
                }
                else if (RunManager.Instance != null)
                {
                    TaskHelper.RunSafely(RunManager.Instance.EnterNextAct());
                    LogToConsole("[color=green]Invoked RunManager.EnterNextAct(). Transitioning to next act...[/color]");
                }
                else
                {
                    LogError("No active RunManager instance found.", ErrorType.NotFound);
                }
                break;

            case "verbose":
            case "debuglog":
#if DEBUG
                LogToConsole($"[color=green]Debug Build: Verbose debugging is forcefully ENABLED by default (Log: {ModLogger.LogFilePath}).[/color]");
#else
                LogToConsole("[color=yellow]Release Build: Debug messages are disabled in release configuration.[/color]");
#endif
                break;

            case "god":
                CombatDirector.ToggleGodMode();
                break;

            case "infenergy":
                CombatDirector.ToggleInfiniteEnergy();
                break;

            case "onehitkill":
            case "ohk":
                CombatDirector.ToggleOneHitKill();
                break;

            case "killall":
                CombatDirector.KillAllEnemies();
                break;

            case "endturn":
                CombatDirector.EndTurn();
                break;

            case "gold":
                if (parts.Length > 1 && int.TryParse(parts[1], out int goldAmt))
                    InventoryDirector.AddGold(goldAmt);
                else
                    LogError("Usage: gold <amount>", ErrorType.Syntax);
                break;

            case "setgold":
                if (parts.Length > 1 && int.TryParse(parts[1], out int sGold))
                    InventoryDirector.SetGold(sGold);
                else
                    LogError("Usage: setgold <amount>", ErrorType.Syntax);
                break;

            case "heal":
                if (parts.Length > 1 && int.TryParse(parts[1], out int healAmt))
                    InventoryDirector.Heal(healAmt);
                else
                    LogError("Usage: heal <amount>", ErrorType.Syntax);
                break;

            case "damage":
            case "dmg":
                if (parts.Length > 1 && int.TryParse(parts[1], out int dmgAmt))
                    InventoryDirector.DamagePlayer(dmgAmt);
                else
                    LogError("Usage: damage <amount>", ErrorType.Syntax);
                break;

            case "setmaxhp":
                if (parts.Length > 1 && int.TryParse(parts[1], out int maxHp))
                    InventoryDirector.SetMaxHp(maxHp);
                else
                    LogError("Usage: setmaxhp <amount>", ErrorType.Syntax);
                break;

            case "relic":
                if (parts.Length > 1)
                    RelicDirector.AddRelic(parts[1]);
                else
                    LogError("Usage: relic <relic_id>", ErrorType.Syntax);
                break;

            case "rmrelic":
                if (parts.Length > 1)
                    RelicDirector.RemoveRelic(parts[1]);
                else
                    LogError("Usage: rmrelic <relic_id>", ErrorType.Syntax);
                break;

            case "card":
                if (parts.Length > 1)
                {
                    bool up = parts.Length > 2 && bool.TryParse(parts[2], out bool u) && u;
                    CardDirector.AddCardToDeck(parts[1], up);
                }
                else
                {
                    LogError("Usage: card <card_id> [true/false]", ErrorType.Syntax);
                }
                break;

            case "handcard":
                if (parts.Length > 1)
                    CardDirector.SpawnCardInHand(parts[1]);
                else
                    LogError("Usage: handcard <card_id>", ErrorType.Syntax);
                break;

            case "rmcard":
            case "removecard":
                if (parts.Length > 1)
                    CardDirector.RemoveCardFromDeck(parts[1]);
                else
                    LogError("Usage: rmcard <card_id>", ErrorType.Syntax);
                break;

            case "upcard":
            case "upgradecard":
                if (parts.Length > 1)
                {
                    int delta = 1;
                    if (parts.Length > 2 && !int.TryParse(parts[2].TrimStart('+'), out delta))
                    {
                        LogError("Usage: upcard <card_id> [+/-levels]", ErrorType.Syntax);
                        break;
                    }
                    if (delta != 0)
                    {
                        CardDirector.AdjustUpgradeInDeck(parts[1], delta);
                    }
                }
                else
                {
                    LogError("Usage: upcard <card_id> [+/-levels]", ErrorType.Syntax);
                }
                break;

            case "exhaustcard":
            case "exhaust":
                if (parts.Length > 1)
                    CardDirector.ExhaustCardFromDeck(parts[1]);
                else
                    LogError("Usage: exhaustcard <card_id>", ErrorType.Syntax);
                break;

            case "enchantcard":
            case "enchant":
                if (parts.Length > 2)
                {
                    decimal amt = 1;
                    if (parts.Length > 3 && decimal.TryParse(parts[3], NumberStyles.Number, CultureInfo.InvariantCulture, out decimal a)) amt = a;
                    CardDirector.EnchantCardInDeck(parts[1], parts[2], amt);
                }
                else
                {
                    LogError("Usage: enchant <card_id> <enchantment_id> [amount]", ErrorType.Syntax);
                }
                break;

            case "clearenchant":
            case "disenchant":
                if (parts.Length > 1)
                    CardDirector.ClearEnchantmentInDeck(parts[1]);
                else
                    LogError("Usage: disenchant <card_id>", ErrorType.Syntax);
                break;

            case "attr":
            case "attribute":
            case "keyword":
                if (parts.Length > 2)
                {
                    if (Enum.TryParse<MegaCrit.Sts2.Core.Entities.Cards.CardKeyword>(parts[2], true, out var kw))
                    {
                        string op = parts.Length > 3 ? parts[3].ToLowerInvariant() : "toggle";
                        if (op == "add") CardDirector.AddKeywordToDeck(parts[1], kw);
                        else if (op == "remove" || op == "rm") CardDirector.RemoveKeywordFromDeck(parts[1], kw);
                        else CardDirector.ToggleKeywordInDeck(parts[1], kw);
                    }
                    else
                    {
                        LogError($"Unknown keyword '{parts[2]}'. Valid: {string.Join(", ", GameHelper.GetAllCardKeywords())}", ErrorType.Validation);
                    }
                }
                else
                {
                    LogError("Usage: attr <card_id> <keyword> [add|remove|toggle]", ErrorType.Syntax);
                }
                break;

            case "event":
                if (parts.Length > 1)
                    EventDirector.ForceNextEvent(parts[1]);
                else
                    LogError("Usage: event <event_id>", ErrorType.Syntax);
                break;

            case "clearevent":
                EventDirector.ClearForcedEvent();
                break;

            case "draw":
                if (parts.Length > 1 && int.TryParse(parts[1], out int drawCount))
                    CombatDirector.DrawCards(drawCount);
                else
                    LogError("Usage: draw <count>", ErrorType.Syntax);
                break;

            case "energy":
                if (parts.Length > 1 && int.TryParse(parts[1], out int engAmt))
                    CombatDirector.AddEnergy(engAmt);
                else
                    LogError("Usage: energy <amount>", ErrorType.Syntax);
                break;

            case "maxenergy":
                if (parts.Length > 1 && int.TryParse(parts[1], out int newMaxEng))
                {
                    GameHelper.SetPlayerMaxEnergy(newMaxEng);
                    LogToConsole($"[color=green]Max Energy set to {newMaxEng}.[/color]");
                }
                else
                {
                    LogToConsole($"[color=yellow]Current Max Energy: {GameHelper.GetPlayerMaxEnergy()}[/color]");
                    LogError("Usage: maxenergy <amount>", ErrorType.Syntax);
                }
                break;

            case "endless":
                if (parts.Length > 1)
                {
                    string sub = parts[1].ToLowerInvariant();
                    if (sub == "on" || sub == "true" || sub == "enable")
                    {
                        if (ConfigManager.Current.PreRunTweaks.EndlessMode != null)
                            ConfigManager.Current.PreRunTweaks.EndlessMode.Enabled = true;

                        var snap = RunTweaksSaveManager.ActiveSnapshot;
                        if (snap?.PreRunTweaks?.EndlessMode != null)
                        {
                            snap.PreRunTweaks.EndlessMode.Enabled = true;
                            RunTweaksSaveManager.EnsureActiveRunMarkedCustomIfNeeded();
                            RunTweaksSaveManager.SaveActiveSnapshot();
                        }
                        ConfigManager.SaveConfig();
                        LogToConsole("[color=green]Endless Mode ENABLED for current run and future runs.[/color]");
                    }
                    else if (sub == "off" || sub == "false" || sub == "disable")
                    {
                        if (ConfigManager.Current.PreRunTweaks.EndlessMode != null)
                            ConfigManager.Current.PreRunTweaks.EndlessMode.Enabled = false;

                        var snap = RunTweaksSaveManager.ActiveSnapshot;
                        if (snap?.PreRunTweaks?.EndlessMode != null)
                        {
                            snap.PreRunTweaks.EndlessMode.Enabled = false;
                            RunTweaksSaveManager.SaveActiveSnapshot();
                        }
                        ConfigManager.SaveConfig();
                        LogToConsole("[color=yellow]Endless Mode DISABLED.[/color]");
                    }
                    else if (sub == "loop" && parts.Length > 2 && int.TryParse(parts[2], out int targetLoop))
                    {
                        RuntimeStateManager.CurrentEndlessLoopCount = Math.Max(0, targetLoop);
                        var snap = RunTweaksSaveManager.ActiveSnapshot;
                        if (snap != null)
                        {
                            snap.EndlessLoopCount = RuntimeStateManager.CurrentEndlessLoopCount;
                            RunTweaksSaveManager.SaveActiveSnapshot();
                        }
                        LogToConsole($"[color=cyan]Endless Loop Count set to {RuntimeStateManager.CurrentEndlessLoopCount}.[/color]");
                    }
                    else if (sub == "status")
                    {
                        bool active = RunTweaksSaveManager.IsEndlessModeActive();
                        int loop = RuntimeStateManager.CurrentEndlessLoopCount;
                        float mult = RunTweaksSaveManager.ActiveSnapshot?.PreRunTweaks?.EndlessMode?.EnemyScalingMultiplier ?? ConfigManager.Current.PreRunTweaks.EndlessMode?.EnemyScalingMultiplier ?? 2.0f;
                        double scale = Math.Pow(mult, loop);
                        LogToConsole($"[color=cyan]Endless Mode: {(active ? "ACTIVE" : "INACTIVE")} | Loop #{loop} | Multiplier: {mult:F1}x (Current Enemy Scale: {scale:F2}x)[/color]");
                    }
                    else
                    {
                        LogError("Usage: endless <on|off|loop <count>|status>", ErrorType.Syntax);
                    }
                }
                else
                {
                    bool active = RunTweaksSaveManager.IsEndlessModeActive();
                    int loop = RuntimeStateManager.CurrentEndlessLoopCount;
                    LogToConsole($"[color=cyan]Endless Mode is {(active ? "ENABLED" : "DISABLED")} (Current Loop: {loop}). Usage: endless <on|off|loop <count>|status>[/color]");
                }
                break;

            case "freeroam":
            case "freemap":
                if (parts.Length > 1)
                {
                    string sub = parts[1].ToLowerInvariant();
                    if (sub == "on" || sub == "true" || sub == "enable" || sub == "1")
                    {
                        RunTweaksSaveManager.SetFreeMapNavigation(true);
                        GameHelper.EnsureCustomRunMode();
                        FreeMapNavigationHooks.RefreshMapNavigationState(true);
                        ConfigManager.SaveConfig();
                        LogToConsole("[color=green]Free Map Navigation ENABLED (Free Roam). Click ANY room freely on the map.[/color]");
                    }
                    else if (sub == "off" || sub == "false" || sub == "disable" || sub == "0")
                    {
                        RunTweaksSaveManager.SetFreeMapNavigation(false);
                        FreeMapNavigationHooks.RefreshMapNavigationState(false);
                        ConfigManager.SaveConfig();
                        LogToConsole("[color=yellow]Free Map Navigation DISABLED. Returned to normal path selection.[/color]");
                    }
                    else
                    {
                        LogError("Usage: freeroam <on|off>", ErrorType.Syntax);
                    }
                }
                else
                {
                    bool active = RunTweaksSaveManager.IsFreeMapNavigationActive();
                    bool newState = !active;
                    RunTweaksSaveManager.SetFreeMapNavigation(newState);
                    if (newState)
                    {
                        GameHelper.EnsureCustomRunMode();
                    }
                    FreeMapNavigationHooks.RefreshMapNavigationState(newState);
                    ConfigManager.SaveConfig();
                    LogToConsole($"[color=cyan]Free Map Navigation toggled: {(newState ? "[color=green]ENABLED[/color]" : "[color=yellow]DISABLED[/color]")}[/color]");
                }
                break;

            case "seed":
                if (parts.Length > 1)
                {
                    string sub = parts[1];
                    string subLower = sub.ToLowerInvariant();
                    if (subLower == "clear" || subLower == "none" || subLower == "random")
                    {
                        ConfigManager.Current.PreRunTweaks.CustomSeed = "";
                        ConfigManager.SaveConfig();
                        LogToConsole("[color=green]Pre-run custom seed cleared. Next run will use a procedural random seed.[/color]");
                    }
                    else if (subLower == "roll" || subLower == "new")
                    {
                        string rand = MegaCrit.Sts2.Core.Helpers.SeedHelper.GetRandomSeed();
                        ConfigManager.Current.PreRunTweaks.CustomSeed = rand;
                        ConfigManager.SaveConfig();
                        LogToConsole($"[color=green]Rolled new pre-run custom seed: '{rand}'. Next run will use this seed.[/color]");
                    }
                    else if (subLower == "status")
                    {
                        string preRunSeed = ConfigManager.Current.PreRunTweaks.CustomSeed;
                        string? activeSeed = RunTweaksSaveManager.GetActiveRunSeed();
                        LogToConsole($"[color=cyan]Active Run Seed: {(string.IsNullOrEmpty(activeSeed) ? "(None / No active run)" : activeSeed)} | Configured Pre-Run Seed: {(string.IsNullOrEmpty(preRunSeed) ? "(Procedural / Random)" : preRunSeed)}[/color]");
                    }
                    else
                    {
                        string canonical = MegaCrit.Sts2.Core.Helpers.SeedHelper.CanonicalizeSeed(sub);
                        ConfigManager.Current.PreRunTweaks.CustomSeed = canonical;
                        ConfigManager.SaveConfig();
                        LogToConsole($"[color=green]Set pre-run custom seed to '{canonical}'. Next run will start in Custom Mode with this seed.[/color]");
                    }
                }
                else
                {
                    string preRunSeed = ConfigManager.Current.PreRunTweaks.CustomSeed;
                    string? activeSeed = RunTweaksSaveManager.GetActiveRunSeed();
                    LogToConsole($"[color=cyan]Seed Status: Active Run = {(string.IsNullOrEmpty(activeSeed) ? "(None)" : activeSeed)}, Pre-Run Config = {(string.IsNullOrEmpty(preRunSeed) ? "(Procedural)" : preRunSeed)}\nUsage: seed <value | clear | roll | status>[/color]");
                }
                break;

            case "playerdmg":
            case "dmgmult":
                if (parts.Length > 1 && float.TryParse(parts[1], System.Globalization.CultureInfo.InvariantCulture, out float dmgMult))
                {
                    float clampedDmg = Math.Max(0f, dmgMult);
                    ConfigManager.Current.PreRunTweaks.PlayerDamageMultiplier = clampedDmg;
                    if (RunTweaksSaveManager.ActiveSnapshot?.PreRunTweaks != null)
                    {
                        RunTweaksSaveManager.ActiveSnapshot.PreRunTweaks.PlayerDamageMultiplier = clampedDmg;
                        RunTweaksSaveManager.EnsureActiveRunMarkedCustomIfNeeded();
                        RunTweaksSaveManager.SaveActiveSnapshot();
                    }
                    ConfigManager.SaveConfig();
                    GameHelper.RefreshAllVisibleCards();
                    LogToConsole($"[color=green]Player damage multiplier set to {clampedDmg:F2}x. Card damage updated.[/color]");
                }
                else
                {
                    LogToConsole($"[color=yellow]Current Player Damage Multiplier: {RuntimeStateManager.GetEffectivePlayerDamageMultiplier():F2}x[/color]");
                    LogError("Usage: playerdmg <multiplier>", ErrorType.Syntax);
                }
                break;

            case "playerdef":
            case "defmult":
                if (parts.Length > 1 && float.TryParse(parts[1], System.Globalization.CultureInfo.InvariantCulture, out float defMult))
                {
                    float clampedDef = Math.Max(0f, defMult);
                    ConfigManager.Current.PreRunTweaks.PlayerDefendMultiplier = clampedDef;
                    if (RunTweaksSaveManager.ActiveSnapshot?.PreRunTweaks != null)
                    {
                        RunTweaksSaveManager.ActiveSnapshot.PreRunTweaks.PlayerDefendMultiplier = clampedDef;
                        RunTweaksSaveManager.EnsureActiveRunMarkedCustomIfNeeded();
                        RunTweaksSaveManager.SaveActiveSnapshot();
                    }
                    ConfigManager.SaveConfig();
                    GameHelper.RefreshAllVisibleCards();
                    LogToConsole($"[color=green]Player defend multiplier set to {clampedDef:F2}x. Card block values updated.[/color]");
                }
                else
                {
                    LogToConsole($"[color=yellow]Current Player Defend Multiplier: {RuntimeStateManager.GetEffectivePlayerDefendMultiplier():F2}x[/color]");
                    LogError("Usage: playerdef <multiplier>", ErrorType.Syntax);
                }
                break;

            case "shop":
            case "openshop":
            case "merchant":
                if (GameHelper.OpenShopMenu())
                {
                    SetConsoleVisibility(false);
                    LogToConsole("[color=green]Opened randomized merchant shop overlay.[/color]");
                }
                else
                {
                    LogError("Failed to open shop overlay. Ensure you are in an active run.", ErrorType.NotFound);
                }
                break;

            case "potion":
                if (parts.Length > 1)
                {
                    int slot = parts.Length > 2 && int.TryParse(parts[2], out int sIdx) ? sIdx : -1;
                    if (!PotionDirector.AddPotion(parts[1], slot))
                        LogError($"Failed to add potion '{parts[1]}'.", ErrorType.NotFound);
                }
                else
                {
                    LogError("Usage: potion <potion_id> [slot_index]", ErrorType.Syntax);
                }
                break;

            case "rmpotion":
                if (parts.Length > 1)
                {
                    string query = string.Join(" ", parts.Skip(1));
                    var slots = PotionDirector.GetCurrentPotionSlots();
                    var match = slots?.FirstOrDefault(p => p != null && (
                        p.GetType().Name.Equals(query, StringComparison.OrdinalIgnoreCase) ||
                        p.Id.Entry.Equals(query, StringComparison.OrdinalIgnoreCase) ||
                        (p.Title?.GetFormattedText()?.Equals(query, StringComparison.OrdinalIgnoreCase) ?? false)));
                    if (match != null && PotionDirector.RemovePotion(match))
                    {
                        LogToConsole($"[color=green]Removed potion '{match.GetType().Name}'.[/color]");
                    }
                    else if (int.TryParse(parts[1], out int slotIdx) && PotionDirector.RemovePotionAt(slotIdx))
                    {
                        LogToConsole($"[color=green]Removed potion at slot {slotIdx}.[/color]");
                    }
                    else
                    {
                        LogError($"Potion '{query}' not found in active slots.", ErrorType.NotFound);
                    }
                }
                else
                {
                    LogError("Usage: rmpotion <potion_id|slot_index>", ErrorType.Syntax);
                }
                break;

            case "clearpotions":
                if (PotionDirector.ClearAllPotions())
                    LogToConsole("[color=green]Cleared all potions from player inventory.[/color]");
                else
                    LogError("Failed to clear potions. Ensure you are in an active run.", ErrorType.NotFound);
                break;

            case "potionslots":
                if (parts.Length > 1 && int.TryParse(parts[1], out int pSlots))
                {
                    int clamped = Math.Clamp(pSlots, 1, 10);
                    PotionDirector.SetMaxPotionSlots(clamped);
                    ConfigManager.SaveConfig();
                    LogToConsole($"[color=green]Max potion slots set to {clamped}.[/color]");
                }
                else
                {
                    LogToConsole($"[color=yellow]Current Max Potion Slots: {PotionDirector.GetMaxPotionSlots()}[/color]");
                    LogError("Usage: potionslots <1-10>", ErrorType.Syntax);
                }
                break;

            case "status":
            case "power":
                if (parts.Length > 2 && int.TryParse(parts[2], out int statusAmt))
                {
                    string? targetArg = parts.Length > 3 ? parts[3] : null;
                    var targets = ResolveTargetCreatures(targetArg, out string? targetErr);
                    if (targetErr != null)
                    {
                        LogError(targetErr, ErrorType.Validation);
                        break;
                    }
                    int applied = 0;
                    foreach (var t in targets)
                    {
                        if (StatusDirector.ApplyStatus(t, parts[1], statusAmt)) applied++;
                    }
                    if (applied > 0)
                        LogToConsole($"[color=green]Applied status '{parts[1]}' ({statusAmt}) to {applied} target(s).[/color]");
                    else
                        LogError($"Failed to apply status '{parts[1]}'.", ErrorType.NotFound);
                }
                else
                {
                    LogError("Usage: status <powerId> <amount> [player|enemyIdx|all]", ErrorType.Syntax);
                }
                break;

            case "rmstatus":
                if (parts.Length > 1)
                {
                    string? targetArg = parts.Length > 2 ? parts[2] : null;
                    var targets = ResolveTargetCreatures(targetArg, out string? targetErr);
                    if (targetErr != null)
                    {
                        LogError(targetErr, ErrorType.Validation);
                        break;
                    }
                    int removed = 0;
                    foreach (var t in targets)
                    {
                        if (StatusDirector.RemoveStatus(t, parts[1])) removed++;
                    }
                    if (removed > 0)
                        LogToConsole($"[color=green]Removed status '{parts[1]}' from {removed} target(s).[/color]");
                    else
                        LogError($"Status '{parts[1]}' not found on target(s).", ErrorType.NotFound);
                }
                else
                {
                    LogError("Usage: rmstatus <powerId> [player|enemyIdx|all]", ErrorType.Syntax);
                }
                break;

            case "clearstatus":
                {
                    string? targetArg = parts.Length > 1 ? parts[1] : null;
                    var targets = ResolveTargetCreatures(targetArg, out string? targetErr);
                    if (targetErr != null)
                    {
                        LogError(targetErr, ErrorType.Validation);
                        break;
                    }
                    int cleared = 0;
                    foreach (var t in targets)
                    {
                        if (StatusDirector.ClearAllStatuses(t)) cleared++;
                    }
                    if (cleared > 0)
                        LogToConsole($"[color=green]Cleared all statuses from {cleared} target(s).[/color]");
                    else
                        LogError("Failed to clear statuses.", ErrorType.NotFound);
                }
                break;

            case "infpotions":
                CombatDirector.ToggleInfinitePotions();
                LogToConsole($"[color=cyan]Infinite Potions: {(RuntimeStateManager.InfinitePotionsEnabled ? "[color=green]ENABLED[/color]" : "[color=yellow]DISABLED[/color]")}[/color]");
                break;

            case "noexhaust":
                CombatDirector.ToggleNoCardExhaust();
                LogToConsole($"[color=cyan]No Card Exhaust: {(RuntimeStateManager.NoCardExhaustEnabled ? "[color=green]ENABLED[/color]" : "[color=yellow]DISABLED[/color]")}[/color]");
                break;

            case "bonusdraw":
                if (parts.Length > 1 && int.TryParse(parts[1], out int bonusDraw))
                {
                    int clamped = Math.Clamp(bonusDraw, 0, 10);
                    ConfigManager.Current.CombatSandbox.BonusDrawPerTurn = clamped;
                    ConfigManager.SaveConfig();
                    LogToConsole($"[color=green]Bonus draw per turn set to {clamped}.[/color]");
                }
                else
                {
                    LogToConsole($"[color=yellow]Current Bonus Draw Per Turn: {ConfigManager.Current.CombatSandbox.BonusDrawPerTurn}[/color]");
                    LogError("Usage: bonusdraw <0-10>", ErrorType.Syntax);
                }
                break;

            case "setdraw":
                if (parts.Length > 1)
                {
                    string arg = parts[1].ToLowerInvariant();
                    if (arg == "clear" || arg == "off" || arg == "none")
                    {
                        RuntimeStateManager.OverrideCardDrawCount = null;
                        LogToConsole("[color=green]Cleared per-turn card draw override.[/color]");
                    }
                    else if (int.TryParse(parts[1], out int drawOverride))
                    {
                        int clamped = Math.Max(0, drawOverride);
                        RuntimeStateManager.OverrideCardDrawCount = clamped;
                        LogToConsole($"[color=green]Per-turn card draw override set to {clamped}.[/color]");
                    }
                    else
                    {
                        LogError("Usage: setdraw <count|clear>", ErrorType.Syntax);
                    }
                }
                else
                {
                    string cur = RuntimeStateManager.OverrideCardDrawCount?.ToString() ?? "None";
                    LogToConsole($"[color=yellow]Current Draw Override: {cur}[/color]");
                    LogError("Usage: setdraw <count|clear>", ErrorType.Syntax);
                }
                break;

            case "infstars":
                CombatDirector.ToggleInfiniteStars();
                LogToConsole($"[color=cyan]Infinite Stars: {(RuntimeStateManager.InfiniteStarsEnabled ? "[color=green]ENABLED[/color]" : "[color=yellow]DISABLED[/color]")}[/color]");
                break;

            case "stars":
                if (parts.Length > 1 && int.TryParse(parts[1], out int starAmt))
                {
                    if (CombatDirector.AddStars(starAmt))
                        LogToConsole($"[color=green]Adjusted Stars by {starAmt}.[/color]");
                    else
                        LogError("Failed to adjust Stars (ensure player is in combat and amount != 0).", ErrorType.Validation);
                }
                else
                {
                    LogError("Usage: stars <amount>", ErrorType.Syntax);
                }
                break;

            case "keepblock":
                CombatDirector.ToggleKeepBlock();
                LogToConsole($"[color=cyan]Keep Block Between Turns: {(RuntimeStateManager.KeepBlockEnabled ? "[color=green]ENABLED[/color]" : "[color=yellow]DISABLED[/color]")}[/color]");
                break;

            case "noethereal":
                CombatDirector.ToggleNoEtherealExhaust();
                LogToConsole($"[color=cyan]No Ethereal Exhaust: {(RuntimeStateManager.NoEtherealExhaustEnabled ? "[color=green]ENABLED[/color]" : "[color=yellow]DISABLED[/color]")}[/color]");
                break;

            case "noafflict":
                CombatDirector.ToggleNoCardAfflictions();
                LogToConsole($"[color=cyan]No Card Afflictions: {(RuntimeStateManager.NoCardAfflictionsEnabled ? "[color=green]ENABLED[/color]" : "[color=yellow]DISABLED[/color]")}[/color]");
                break;

            case "block":
                if (parts.Length > 1 && int.TryParse(parts[1], out int blockAmt))
                {
                    string? targetArg = parts.Length > 2 ? parts[2] : null;
                    var targets = ResolveTargetCreatures(targetArg, out string? targetErr);
                    if (targetErr != null)
                    {
                        LogError(targetErr, ErrorType.Validation);
                        break;
                    }
                    int applied = 0;
                    foreach (var t in targets)
                    {
                        if (CombatDirector.AddBlock(t, blockAmt)) applied++;
                    }
                    if (applied > 0)
                        LogToConsole($"[color=green]Added {blockAmt} Block to {applied} target(s).[/color]");
                    else
                        LogError("Failed to add block (amount must be > 0 and target alive).", ErrorType.Validation);
                }
                else
                {
                    LogError("Usage: block <amount> [player|enemyIdx|all]", ErrorType.Syntax);
                }
                break;

            case "orbslot":
                if (parts.Length > 1 && int.TryParse(parts[1], out int orbSlotAmt))
                {
                    if (CombatDirector.AddOrbSlots(orbSlotAmt))
                        LogToConsole($"[color=green]Adjusted Orb slots by {orbSlotAmt}.[/color]");
                    else
                        LogError("Failed to adjust Orb slots (ensure player is in combat and amount != 0).", ErrorType.NotFound);
                }
                else
                {
                    LogError("Usage: orbslot <amount>", ErrorType.Syntax);
                }
                break;

            case "orb":
                if (parts.Length > 1)
                {
                    int orbCount = 1;
                    string orbQuery;
                    if (parts.Length > 2 && int.TryParse(parts[^1], out int parsedCount))
                    {
                        orbCount = Math.Clamp(parsedCount, 1, 20);
                        orbQuery = string.Join(" ", parts.Skip(1).Take(parts.Length - 2));
                    }
                    else
                    {
                        orbQuery = string.Join(" ", parts.Skip(1));
                    }

                    if (CombatDirector.ChannelOrb(orbQuery, orbCount))
                        LogToConsole($"[color=green]Channeled orb '{orbQuery}' x{orbCount}.[/color]");
                    else
                        LogError($"Failed to channel orb '{orbQuery}' (not found or player not in combat).", ErrorType.NotFound);
                }
                else
                {
                    LogError("Usage: orb <orbId> [count]", ErrorType.Syntax);
                }
                break;

            case "evoke":
                if (parts.Length > 1 && parts[1].Equals("all", StringComparison.OrdinalIgnoreCase))
                {
                    int perOrb = 1;
                    if (parts.Length > 2 && (!int.TryParse(parts[2], out perOrb) || perOrb <= 0))
                    {
                        LogError("Usage: evoke all [count]", ErrorType.Syntax);
                        break;
                    }
                    if (CombatDirector.EvokeAllOrbs(perOrb))
                        LogToConsole($"[color=green]Evoked all orbs x{Math.Clamp(perOrb, 1, 99)}.[/color]");
                    else
                        LogError("Failed to evoke orbs (no channeled orbs or not in combat).", ErrorType.NotFound);
                }
                else
                {
                    int evokeCount = 1;
                    bool keepOrb = false;
                    bool validArgs = true;
                    for (int i = 1; i < parts.Length; i++)
                    {
                        if (parts[i].Equals("keep", StringComparison.OrdinalIgnoreCase))
                        {
                            keepOrb = true;
                        }
                        else if (int.TryParse(parts[i], out int parsedEvoke) && parsedEvoke > 0)
                        {
                            evokeCount = parsedEvoke;
                        }
                        else
                        {
                            validArgs = false;
                            break;
                        }
                    }

                    if (!validArgs)
                    {
                        LogError("Usage: evoke [count|all] [keep|count]", ErrorType.Syntax);
                        break;
                    }

                    if (CombatDirector.EvokeNextOrb(evokeCount, keepOrb))
                        LogToConsole($"[color=green]Evoked next orb x{Math.Clamp(evokeCount, 1, 99)}{(keepOrb ? " (kept)" : "")}.[/color]");
                    else
                        LogError("Failed to evoke orb (no channeled orbs or not in combat).", ErrorType.NotFound);
                }
                break;

            case "summon":
                if (parts.Length > 1 && int.TryParse(parts[1], out int summonAmt))
                {
                    if (CombatDirector.SummonOsty(summonAmt))
                        LogToConsole($"[color=green]Summoned Osty ({summonAmt}).[/color]");
                    else
                        LogError("Failed to summon Osty (ensure amount > 0 and player is in combat).", ErrorType.Validation);
                }
                else
                {
                    LogError("Usage: summon <amount>", ErrorType.Syntax);
                }
                break;

            case "forcegold":
                if (parts.Length > 1)
                {
                    string arg = parts[1].ToLowerInvariant();
                    if (arg == "clear" || arg == "off" || arg == "none")
                    {
                        RuntimeStateManager.ForcedGoldDropAmount = null;
                        LogToConsole("[color=green]Cleared forced gold drop amount.[/color]");
                    }
                    else if (int.TryParse(parts[1], out int fgAmt))
                    {
                        int clamped = Math.Max(0, fgAmt);
                        RuntimeStateManager.ForcedGoldDropAmount = clamped;
                        LogToConsole($"[color=green]Forced gold drop amount set to {clamped}.[/color]");
                    }
                    else
                    {
                        LogError("Usage: forcegold <amount|clear>", ErrorType.Syntax);
                    }
                }
                else
                {
                    string cur = RuntimeStateManager.ForcedGoldDropAmount?.ToString() ?? "None";
                    LogToConsole($"[color=yellow]Current Forced Gold Drop: {cur}[/color]");
                    LogError("Usage: forcegold <amount|clear>", ErrorType.Syntax);
                }
                break;

            case "enemyhp":
                if (parts.Length > 1 && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float eHpMult))
                {
                    float clamped = Math.Max(0.01f, eHpMult);
                    ConfigManager.Current.PreRunTweaks.EnemyHealthMultiplier = clamped;
                    if (RunTweaksSaveManager.ActiveSnapshot?.PreRunTweaks != null)
                    {
                        RunTweaksSaveManager.ActiveSnapshot.PreRunTweaks.EnemyHealthMultiplier = clamped;
                        RunTweaksSaveManager.EnsureActiveRunMarkedCustomIfNeeded();
                        RunTweaksSaveManager.SaveActiveSnapshot();
                    }
                    ConfigManager.SaveConfig();
                    GameHelper.RescaleActiveMonstersHp();
                    LogToConsole($"[color=green]Enemy health multiplier set to {clamped:F2}x.[/color]");
                }
                else
                {
                    LogToConsole($"[color=yellow]Current Enemy Health Multiplier: {RuntimeStateManager.GetEffectiveEnemyHealthMultiplier():F2}x[/color]");
                    LogError("Usage: enemyhp <multiplier>", ErrorType.Syntax);
                }
                break;

            case "enemydmg":
                if (parts.Length > 1 && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float eDmgMult))
                {
                    float clamped = Math.Max(0f, eDmgMult);
                    ConfigManager.Current.PreRunTweaks.EnemyDamageMultiplier = clamped;
                    if (RunTweaksSaveManager.ActiveSnapshot?.PreRunTweaks != null)
                    {
                        RunTweaksSaveManager.ActiveSnapshot.PreRunTweaks.EnemyDamageMultiplier = clamped;
                        RunTweaksSaveManager.EnsureActiveRunMarkedCustomIfNeeded();
                        RunTweaksSaveManager.SaveActiveSnapshot();
                    }
                    ConfigManager.SaveConfig();
                    CombatDirector.RefreshCombatIntents();
                    LogToConsole($"[color=green]Enemy damage multiplier set to {clamped:F2}x.[/color]");
                }
                else
                {
                    LogToConsole($"[color=yellow]Current Enemy Damage Multiplier: {RuntimeStateManager.GetEffectiveEnemyDamageMultiplier():F2}x[/color]");
                    LogError("Usage: enemydmg <multiplier>", ErrorType.Syntax);
                }
                break;

            case "enemydef":
                if (parts.Length > 1 && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float eDefMult))
                {
                    float clamped = Math.Max(0f, eDefMult);
                    ConfigManager.Current.PreRunTweaks.EnemyDefendMultiplier = clamped;
                    if (RunTweaksSaveManager.ActiveSnapshot?.PreRunTweaks != null)
                    {
                        RunTweaksSaveManager.ActiveSnapshot.PreRunTweaks.EnemyDefendMultiplier = clamped;
                        RunTweaksSaveManager.EnsureActiveRunMarkedCustomIfNeeded();
                        RunTweaksSaveManager.SaveActiveSnapshot();
                    }
                    ConfigManager.SaveConfig();
                    CombatDirector.RefreshCombatIntents();
                    LogToConsole($"[color=green]Enemy defend multiplier set to {clamped:F2}x.[/color]");
                }
                else
                {
                    LogToConsole($"[color=yellow]Current Enemy Defend Multiplier: {RuntimeStateManager.GetEffectiveEnemyDefendMultiplier():F2}x[/color]");
                    LogError("Usage: enemydef <multiplier>", ErrorType.Syntax);
                }
                break;

            case "upgradeall":
                {
                    int count = CardDirector.UpgradeAllCardsInDeck();
                    LogToConsole($"[color=green]Upgraded {count} card(s) in Master Deck.[/color]");
                }
                break;

            case "removecurses":
                {
                    int count = CardDirector.RemoveAllCursesAndStatuses();
                    LogToConsole($"[color=green]Removed {count} Curse/Status card(s).[/color]");
                }
                break;

            case "eventnow":
                if (parts.Length > 1)
                {
                    EventDirector.ForceImmediateEvent(parts[1]);
                    SetConsoleVisibility(false);
                    LogToConsole($"[color=green]Forced immediate event '{parts[1]}'.[/color]");
                }
                else
                {
                    LogError("Usage: eventnow <event_id>", ErrorType.Syntax);
                }
                break;

            case "fight":
                if (parts.Length > 1)
                {
                    string encId = string.Join(" ", parts.Skip(1));
                    if (GameHelper.StartEncounter(encId))
                    {
                        SetConsoleVisibility(false);
                        LogToConsole($"[color=green]Started encounter '{encId}'.[/color]");
                    }
                    else
                    {
                        LogError($"Failed to start encounter '{encId}'. Ensure you are in an active run.", ErrorType.NotFound);
                    }
                }
                else
                {
                    LogError("Usage: fight <encounter_id>", ErrorType.Syntax);
                }
                break;

            case "setboss":
                if (parts.Length > 1)
                {
                    string bossId = string.Join(" ", parts.Skip(1));
                    if (GameHelper.SetActBoss(bossId))
                    {
                        LogToConsole($"[color=green]Act boss set to '{bossId}'.[/color]");
                    }
                    else
                    {
                        LogError($"Failed to set act boss to '{bossId}'. Ensure it is a valid Boss encounter in an active run.", ErrorType.Validation);
                    }
                }
                else
                {
                    LogError("Usage: setboss <encounter_id>", ErrorType.Syntax);
                }
                break;

            case "restsite":
                if (GameHelper.OpenRestSite())
                {
                    SetConsoleVisibility(false);
                    LogToConsole("[color=green]Opened Rest Site room.[/color]");
                }
                else
                {
                    LogError("Failed to open Rest Site. Ensure you are in an active run.", ErrorType.NotFound);
                }
                break;

            case "treasure":
                if (GameHelper.OpenTreasureRoom())
                {
                    SetConsoleVisibility(false);
                    LogToConsole("[color=green]Opened Treasure room.[/color]");
                }
                else
                {
                    LogError("Failed to open Treasure room. Ensure you are in an active run.", ErrorType.NotFound);
                }
                break;

            case "speed":
                if (parts.Length > 1 && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float spd))
                {
                    float normalized = RuntimeStateManager.SetGameSpeed(spd);
                    if (Math.Abs(normalized - 1.0f) > 0.05f)
                    {
                        _lastNonDefaultGameSpeed = normalized;
                    }
                    ConfigManager.SaveConfig();
                    LogToConsole($"[color=green]Game speed set to {normalized:F2}x.[/color]");
                }
                else
                {
                    LogToConsole($"[color=yellow]Current Game Speed: {ConfigManager.Current.PreRunTweaks.GameSpeedMultiplier:F2}x[/color]");
                    LogError("Usage: speed <0.5-4.0>", ErrorType.Syntax);
                }
                break;

            case "clear":
                ClearLog();
                break;

            case "lag":
                if (parts.Length > 1)
                {
                    if (parts[1].Equals("on", StringComparison.OrdinalIgnoreCase))
                        ModLogger.LagDeduplicationEnabled = true;
                    else if (parts[1].Equals("off", StringComparison.OrdinalIgnoreCase))
                        ModLogger.LagDeduplicationEnabled = false;
                    else if (parts[1].Equals("status", StringComparison.OrdinalIgnoreCase))
                    {
                        LogToConsole($"[color=cyan]Lag deduplication filter is currently {(ModLogger.LagDeduplicationEnabled ? "ENABLED" : "DISABLED")}.[/color]");
                        break;
                    }
                }
                else
                {
                    ModLogger.LagDeduplicationEnabled = !ModLogger.LagDeduplicationEnabled;
                }
                LogToConsole($"[color=cyan]Lag deduplication filter is now {(ModLogger.LagDeduplicationEnabled ? "ENABLED (consecutive duplicate logs collapsed)" : "DISABLED (all raw logs emitted)")}.[/color]");
                break;

            case "reset":
                RuntimeStateManager.ResetSessionState();
                LogToConsole("[color=green]Session cheats reset to default state.[/color]");
                break;

            default:
                GameHelper.ExecuteConsoleCommand(trimmed);
                LogColored($"Dispatched '{trimmed}' to engine command processor.", "gray");
                break;
        }
    }

    private static List<Creature> ResolveTargetCreatures(string? targetArg, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(targetArg) ||
            targetArg.Equals("player", StringComparison.OrdinalIgnoreCase) ||
            targetArg.Equals("p", StringComparison.OrdinalIgnoreCase) ||
            targetArg.Equals("self", StringComparison.OrdinalIgnoreCase))
        {
            var playerCreature = GameHelper.GetActivePlayer()?.Creature;
            if (playerCreature == null)
            {
                error = "No active player creature found.";
                return new List<Creature>();
            }
            return new List<Creature> { playerCreature };
        }

        var enemies = GameHelper.GetActiveCombatEnemies();
        if (enemies == null || enemies.Count == 0)
        {
            error = "No active combat enemies found.";
            return new List<Creature>();
        }

        if (targetArg.Equals("all", StringComparison.OrdinalIgnoreCase) ||
            targetArg.Equals("enemies", StringComparison.OrdinalIgnoreCase))
        {
            var alive = enemies.Where(e => e != null && !e.IsDead).ToList();
            if (alive.Count == 0)
            {
                error = "No alive combat enemies found.";
            }
            return alive;
        }

        if (int.TryParse(targetArg, out int idx))
        {
            if (idx < 0 || idx >= enemies.Count)
            {
                error = $"Enemy index {idx} out of range (valid: 0..{enemies.Count - 1}).";
                return new List<Creature>();
            }
            var target = enemies[idx];
            if (target == null || target.IsDead)
            {
                error = $"Enemy at index {idx} is dead or unavailable.";
                return new List<Creature>();
            }
            return new List<Creature> { target };
        }

        error = $"Invalid target '{targetArg}'. Expected 'player', 'all', or enemy index (0..{enemies.Count - 1}).";
        return new List<Creature>();
    }

    private const int MaxConsoleLogLines = 500;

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
                "card" or "handcard" or "rmcard" or "removecard" or "upcard" or "upgradecard" or "exhaustcard" or "exhaust" or "enchant" or "enchantcard" or "disenchant" or "clearenchant" or "attr" or "attribute" or "keyword" => GameHelper.GetAllCardIds(),
                "potion" or "rmpotion" => GameHelper.GetAllPotionIds(),
                "event" or "eventnow" => GameHelper.GetAllEventIds(),
                "status" or "power" or "rmstatus" => GameHelper.GetAllPowerInfos().Select(p => p.TypeName),
                "fight" or "setboss" => GameHelper.GetAllEncounterInfos().Select(e => e.Id),
                "orb" => GameHelper.GetAllOrbInfos().Select(o => o.Id),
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
                "attr" or "attribute" or "keyword" => GameHelper.GetAllCardKeywords().Select(k => k.ToString()),
                "card" => new[] { "true", "false" },
                "block" or "rmstatus" => new[] { "player", "all" },
                _ => Array.Empty<string>()
            },
            2 => lower switch
            {
                "attr" or "attribute" or "keyword" => new[] { "add", "remove", "toggle" },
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
