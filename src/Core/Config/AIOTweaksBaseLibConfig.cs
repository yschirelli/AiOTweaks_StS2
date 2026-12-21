using System;
using BaseLib.Config;
using AIOTweaks.Core.Logging;
using AIOTweaks.UI.Menu;
using AIOTweaks.UI.Overlay;

namespace AIOTweaks.Core.Config;

/// <summary>
/// Registers AIOTweaks directly with BaseLib's Mod Configuration screen.
/// Minimal configuration: Menu Hotkey, Console Hotkey, and Reset GUI Position button.
/// Note: BaseLib requires all exposed configuration properties to be static.
/// </summary>
public sealed class AIOTweaksBaseLibConfig : SimpleModConfig
{
    public AIOTweaksBaseLibConfig()
    {
        ModId = "AIOTweaks";
    }

    [ConfigSection("Hotkeys & UI")]
    [ConfigTextInput(TextInputPreset.Alphanumeric)]
    public static string GuiOverlayHotkey
    {
        get => ConfigManager.Current.General.GuiOverlayHotkey;
        set
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                ConfigManager.Current.General.GuiOverlayHotkey = value.Trim();
                ConfigManager.SaveConfig();
            }
        }
    }

    [ConfigTextInput(TextInputPreset.Alphanumeric)]
    public static string ConsoleHotkey
    {
        get => ConfigManager.Current.General.ConsoleHotkey;
        set
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                ConfigManager.Current.General.ConsoleHotkey = value.Trim();
                ConfigManager.SaveConfig();
            }
        }
    }

    [ConfigButton("Reset Window")]
    public static void ResetGuiLayoutAction()
    {
        ModLogger.Verbose("AIOTweaksBaseLibConfig", "ResetGuiLayoutAction clicked.");
        ModSettingsDialog.ResetWindowLayout();
        ModLogger.Info("AIOTweaks: GUI position and size reset to default via BaseLib Mod Config.");
    }

    private static MiniHudConfig MiniHud
    {
        get
        {
            ConfigManager.Current.UI ??= new UIConfig();
            ConfigManager.Current.UI.MiniHud ??= new MiniHudConfig();
            return ConfigManager.Current.UI.MiniHud;
        }
    }

    private static void SaveAndRefreshMiniHud()
    {
        ConfigManager.SaveConfig();
        MiniHudOverlay.Instance?.Refresh();
    }

    [ConfigSection("Mini-HUD")]
    public static bool MiniHudEnabled
    {
        get => MiniHud.Enabled;
        set
        {
            MiniHud.Enabled = value;
            SaveAndRefreshMiniHud();
        }
    }

    public static bool MiniHudHideWhenIdle
    {
        get => MiniHud.HideWhenIdle;
        set
        {
            MiniHud.HideWhenIdle = value;
            SaveAndRefreshMiniHud();
        }
    }

    public static bool ShowGodMode
    {
        get => MiniHud.ShowGodMode;
        set
        {
            MiniHud.ShowGodMode = value;
            SaveAndRefreshMiniHud();
        }
    }

    public static bool ShowInfiniteEnergy
    {
        get => MiniHud.ShowInfiniteEnergy;
        set
        {
            MiniHud.ShowInfiniteEnergy = value;
            SaveAndRefreshMiniHud();
        }
    }

    public static bool ShowOneHitKill
    {
        get => MiniHud.ShowOneHitKill;
        set
        {
            MiniHud.ShowOneHitKill = value;
            SaveAndRefreshMiniHud();
        }
    }

    public static bool ShowInfinitePotions
    {
        get => MiniHud.ShowInfinitePotions;
        set
        {
            MiniHud.ShowInfinitePotions = value;
            SaveAndRefreshMiniHud();
        }
    }

    public static bool ShowNoExhaust
    {
        get => MiniHud.ShowNoExhaust;
        set
        {
            MiniHud.ShowNoExhaust = value;
            SaveAndRefreshMiniHud();
        }
    }

    public static bool ShowInfiniteStars
    {
        get => MiniHud.ShowInfiniteStars;
        set
        {
            MiniHud.ShowInfiniteStars = value;
            SaveAndRefreshMiniHud();
        }
    }

    public static bool ShowKeepBlock
    {
        get => MiniHud.ShowKeepBlock;
        set
        {
            MiniHud.ShowKeepBlock = value;
            SaveAndRefreshMiniHud();
        }
    }

    public static bool ShowKeepEthereal
    {
        get => MiniHud.ShowKeepEthereal;
        set
        {
            MiniHud.ShowKeepEthereal = value;
            SaveAndRefreshMiniHud();
        }
    }

    public static bool ShowNoAfflictions
    {
        get => MiniHud.ShowNoAfflictions;
        set
        {
            MiniHud.ShowNoAfflictions = value;
            SaveAndRefreshMiniHud();
        }
    }

    public static bool ShowFreeMapNav
    {
        get => MiniHud.ShowFreeMapNav;
        set
        {
            MiniHud.ShowFreeMapNav = value;
            SaveAndRefreshMiniHud();
        }
    }

    public static bool ShowGameSpeed
    {
        get => MiniHud.ShowGameSpeed;
        set
        {
            MiniHud.ShowGameSpeed = value;
            SaveAndRefreshMiniHud();
        }
    }

    public static bool ShowEndlessLoop
    {
        get => MiniHud.ShowEndlessLoop;
        set
        {
            MiniHud.ShowEndlessLoop = value;
            SaveAndRefreshMiniHud();
        }
    }

    [ConfigButton("Reset Mini-HUD Position")]
    public static void ResetMiniHudPositionAction()
    {
        ModLogger.Verbose("AIOTweaksBaseLibConfig", "ResetMiniHudPositionAction clicked.");
        MiniHudOverlay.ResetPosition();
        ModLogger.Info("AIOTweaks: Mini-HUD position reset to default via BaseLib Mod Config.");
    }
}
