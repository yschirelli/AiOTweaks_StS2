using System;
using System.Collections.Generic;
using System.Globalization;
using AIOTweaks.Core.Config;
using AIOTweaks.Core.Logging;
using AIOTweaks.Core.State;
using Godot;

namespace AIOTweaks.UI.Overlay;

/// <summary>
/// Draggable translucent Mini-HUD pill showing active, enabled cheats and runtime modifiers.
/// </summary>
public partial class MiniHudOverlay : CanvasLayer
{
    private const float DefaultMargin = 16f;

    public static MiniHudOverlay? Instance { get; private set; }

    private PanelContainer? _panel;
    private HBoxContainer? _chipsContainer;
    private bool _dragging;
    private Vector2 _dragOffset;
    private Callable? _viewportResizedCallable;

    public override void _Ready()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
        Layer = 120;

        BuildUI();

        RuntimeStateManager.OnStateChanged += OnRuntimeStateChanged;

        var viewport = GetViewport();
        if (viewport != null && GodotObject.IsInstanceValid(viewport))
        {
            _viewportResizedCallable = Callable.From(OnViewportResized);
            viewport.Connect("size_changed", _viewportResizedCallable.Value);
        }

        Refresh();
        ModLogger.Debug("MiniHudOverlay initialized.");
    }

    public override void _ExitTree()
    {
        RuntimeStateManager.OnStateChanged -= OnRuntimeStateChanged;

        var viewport = GetViewport();
        if (viewport != null && GodotObject.IsInstanceValid(viewport) && _viewportResizedCallable.HasValue
            && viewport.IsConnected("size_changed", _viewportResizedCallable.Value))
        {
            viewport.Disconnect("size_changed", _viewportResizedCallable.Value);
        }

        if (ReferenceEquals(Instance, this))
        {
            Instance = null;
        }
    }

    private void BuildUI()
    {
        var panelStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.08f, 0.09f, 0.12f, 0.90f),
            BorderColor = new Color(0.38f, 0.44f, 0.56f, 0.70f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 10,
            CornerRadiusTopRight = 10,
            CornerRadiusBottomLeft = 10,
            CornerRadiusBottomRight = 10,
            ContentMarginLeft = 8,
            ContentMarginRight = 8,
            ContentMarginTop = 5,
            ContentMarginBottom = 5
        };

        _panel = new PanelContainer
        {
            Name = "MiniHudPill",
            MouseFilter = Control.MouseFilterEnum.Stop,
            Visible = false
        };
        _panel.AddThemeStyleboxOverride("panel", panelStyle);
        _panel.GuiInput += OnPanelGuiInput;

        _chipsContainer = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _chipsContainer.AddThemeConstantOverride("separation", 6);
        _panel.AddChild(_chipsContainer);

        AddChild(_panel);
    }

    private void OnRuntimeStateChanged()
    {
        if (!GodotObject.IsInstanceValid(this))
        {
            return;
        }

        Callable.From(Refresh).CallDeferred();
    }

    private void OnViewportResized()
    {
        if (!GodotObject.IsInstanceValid(this) || _panel == null || !GodotObject.IsInstanceValid(_panel))
        {
            return;
        }

        ApplyPosition();
    }

    public static void ResetPosition()
    {
        var cfg = GetMiniHudConfig();
        cfg.PosX = null;
        cfg.PosY = null;
        ConfigManager.SaveConfig();
        Instance?.Refresh();
    }

    public void Refresh()
    {
        if (!GodotObject.IsInstanceValid(this) || _panel == null || !GodotObject.IsInstanceValid(_panel)
            || _chipsContainer == null || !GodotObject.IsInstanceValid(_chipsContainer))
        {
            return;
        }

        var cfg = GetMiniHudConfig();
        if (!cfg.Enabled)
        {
            _panel.Visible = false;
            return;
        }

        _panel.Modulate = new Color(1f, 1f, 1f, cfg.Opacity);

        foreach (Node child in _chipsContainer.GetChildren())
        {
            _chipsContainer.RemoveChild(child);
            child.QueueFree();
        }

        var badges = CollectActiveBadges(cfg);
        if (badges.Count == 0)
        {
            if (cfg.HideWhenIdle)
            {
                _panel.Visible = false;
                return;
            }

            _chipsContainer.AddChild(CreateChip("AIOTweaks", new Color(0.24f, 0.27f, 0.34f, 0.85f), new Color(0.82f, 0.86f, 0.92f)));
        }
        else
        {
            foreach (var badge in badges)
            {
                _chipsContainer.AddChild(CreateChip(badge.Text, badge.BgColor, badge.TextColor));
            }
        }

        _panel.Visible = true;
        _panel.ResetSize();
        ApplyPosition();
    }

    private static List<(string Text, Color BgColor, Color TextColor)> CollectActiveBadges(MiniHudConfig cfg)
    {
        var badges = new List<(string Text, Color BgColor, Color TextColor)>();

        if (cfg.ShowGodMode && RuntimeStateManager.GodModeEnabled)
            badges.Add(("GOD", new Color(0.75f, 0.52f, 0.08f, 0.92f), Colors.White));
        if (cfg.ShowInfiniteEnergy && RuntimeStateManager.InfiniteEnergyEnabled)
            badges.Add(("INF ENERGY", new Color(0.08f, 0.54f, 0.68f, 0.92f), Colors.White));
        if (cfg.ShowOneHitKill && RuntimeStateManager.OneHitKillEnabled)
            badges.Add(("1-HIT", new Color(0.74f, 0.16f, 0.18f, 0.92f), Colors.White));
        if (cfg.ShowInfinitePotions && RuntimeStateManager.InfinitePotionsEnabled)
            badges.Add(("INF POTIONS", new Color(0.18f, 0.58f, 0.28f, 0.92f), Colors.White));
        if (cfg.ShowNoExhaust && RuntimeStateManager.NoCardExhaustEnabled)
            badges.Add(("NO EXHAUST", new Color(0.45f, 0.24f, 0.68f, 0.92f), Colors.White));
        if (cfg.ShowInfiniteStars && RuntimeStateManager.InfiniteStarsEnabled)
            badges.Add(("INF STARS", new Color(0.68f, 0.58f, 0.08f, 0.92f), Colors.White));
        if (cfg.ShowKeepBlock && RuntimeStateManager.KeepBlockEnabled)
            badges.Add(("KEEP BLOCK", new Color(0.20f, 0.42f, 0.68f, 0.92f), Colors.White));
        if (cfg.ShowKeepEthereal && RuntimeStateManager.NoEtherealExhaustEnabled)
            badges.Add(("KEEP ETHEREAL", new Color(0.36f, 0.34f, 0.68f, 0.92f), Colors.White));
        if (cfg.ShowNoAfflictions && RuntimeStateManager.NoCardAfflictionsEnabled)
            badges.Add(("NO AFFLICT", new Color(0.10f, 0.52f, 0.48f, 0.92f), Colors.White));
        if (cfg.ShowFreeMapNav && RuntimeStateManager.FreeMapNavigationEnabled)
            badges.Add(("FREE MAP", new Color(0.28f, 0.52f, 0.36f, 0.92f), Colors.White));

        float speed = ConfigManager.Current?.PreRunTweaks?.GameSpeedMultiplier ?? 1.0f;
        if (cfg.ShowGameSpeed && Math.Abs(speed - 1.0f) > 0.001f)
            badges.Add(($"{speed.ToString("0.#", CultureInfo.InvariantCulture)}x", new Color(0.76f, 0.38f, 0.10f, 0.92f), Colors.White));

        int loop = RuntimeStateManager.CurrentEndlessLoopCount;
        if (cfg.ShowEndlessLoop && loop > 0)
            badges.Add(($"LOOP {loop}", new Color(0.64f, 0.18f, 0.52f, 0.92f), Colors.White));

        return badges;
    }

    private static PanelContainer CreateChip(string text, Color bgColor, Color textColor)
    {
        var chipStyle = new StyleBoxFlat
        {
            BgColor = bgColor,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            ContentMarginLeft = 7,
            ContentMarginRight = 7,
            ContentMarginTop = 2,
            ContentMarginBottom = 2
        };

        var chip = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        chip.AddThemeStyleboxOverride("panel", chipStyle);

        var label = new Label
        {
            Text = text,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        label.AddThemeFontSizeOverride("font_size", 11);
        label.AddThemeColorOverride("font_color", textColor);
        chip.AddChild(label);

        return chip;
    }

    private void ApplyPosition()
    {
        if (_panel == null || !GodotObject.IsInstanceValid(_panel))
        {
            return;
        }

        var viewport = GetViewport();
        if (viewport == null || !GodotObject.IsInstanceValid(viewport))
        {
            return;
        }

        Vector2 vpSize = viewport.GetVisibleRect().Size;
        Vector2 pillSize = _panel.GetCombinedMinimumSize();
        var cfg = GetMiniHudConfig();

        Vector2 targetPos;
        if (cfg.PosX.HasValue && cfg.PosY.HasValue)
        {
            targetPos = new Vector2(cfg.PosX.Value, cfg.PosY.Value);
        }
        else
        {
            targetPos = new Vector2(vpSize.X - pillSize.X - DefaultMargin, DefaultMargin);
        }

        _panel.GlobalPosition = ClampToViewport(targetPos, vpSize, pillSize);
    }

    private static Vector2 ClampToViewport(Vector2 pos, Vector2 vpSize, Vector2 pillSize)
    {
        float maxX = Math.Max(0f, vpSize.X - pillSize.X);
        float maxY = Math.Max(0f, vpSize.Y - pillSize.Y);
        return new Vector2(Math.Clamp(pos.X, 0f, maxX), Math.Clamp(pos.Y, 0f, maxY));
    }

    private void OnPanelGuiInput(InputEvent @event)
    {
        if (_panel == null || !GodotObject.IsInstanceValid(_panel))
        {
            return;
        }

        if (@event is InputEventMouseButton mouseBtn && mouseBtn.ButtonIndex == MouseButton.Left)
        {
            if (mouseBtn.Pressed)
            {
                _dragging = true;
                _dragOffset = mouseBtn.GlobalPosition - _panel.GlobalPosition;
                _panel.AcceptEvent();
            }
            else if (_dragging)
            {
                _dragging = false;
                var cfg = GetMiniHudConfig();
                cfg.PosX = _panel.GlobalPosition.X;
                cfg.PosY = _panel.GlobalPosition.Y;
                ConfigManager.SaveConfig();
                _panel.AcceptEvent();
            }
        }
        else if (@event is InputEventMouseMotion mouseMotion && _dragging)
        {
            var viewport = GetViewport();
            if (viewport != null && GodotObject.IsInstanceValid(viewport))
            {
                Vector2 vpSize = viewport.GetVisibleRect().Size;
                Vector2 pillSize = _panel.Size;
                _panel.GlobalPosition = ClampToViewport(mouseMotion.GlobalPosition - _dragOffset, vpSize, pillSize);
            }
            else
            {
                _panel.GlobalPosition = mouseMotion.GlobalPosition - _dragOffset;
            }
            _panel.AcceptEvent();
        }
    }

    private static MiniHudConfig GetMiniHudConfig()
    {
        ConfigManager.Current.UI ??= new UIConfig();
        ConfigManager.Current.UI.MiniHud ??= new MiniHudConfig();
        return ConfigManager.Current.UI.MiniHud;
    }
}
