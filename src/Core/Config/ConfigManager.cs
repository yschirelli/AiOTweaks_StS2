using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using AIOTweaks.Core.Logging;
using AIOTweaks.Core.State;
using AIOTweaks.Hooks;
using Godot;

namespace AIOTweaks.Core.Config;

/// <summary>
/// Manages reading, writing, caching, and fallback validation of AIOTweaks configuration.
/// Saves and loads settings directly from the mod root directory (config.json) so settings persist across game sessions.
/// </summary>
public static class ConfigManager
{
    public const string ConfigFileName = "config.json";
    public const string PresetsFileName = "presets.json";

    private static readonly object ConfigLock = new();
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static ModConfig Current { get; private set; } = new();

    public static PreRunTweaksConfig GetEffectivePreRunTweaks() => RunTweaksSaveManager.GetEffectivePreRunTweaks();

    public static string GetConfigFilePath()
    {
        string rootDir = ModLogger.GetModRootDirectory();
        return Path.Combine(rootDir, ConfigFileName);
    }

    public static void Initialize()
    {
        ModLogger.Verbose("ConfigManager", "Initializing ConfigManager subsystem...");
        LoadConfig();
        RunTweaksSaveManager.Initialize();
    }

    public static void EnsureHotkeyFailsafes()
    {
        if (Current.General == null)
        {
            Current.General = new GeneralConfig();
        }
        if (string.IsNullOrWhiteSpace(Current.General.ConsoleHotkey) || Current.General.ConsoleHotkey.Equals("None", StringComparison.OrdinalIgnoreCase))
        {
            ModLogger.Verbose("ConfigManager", $"Console hotkey empty/None; defaulting to failsafe '{GeneralConfig.DefaultConsoleHotkey}'.");
            Current.General.ConsoleHotkey = GeneralConfig.DefaultConsoleHotkey;
        }
        if (string.IsNullOrWhiteSpace(Current.General.GuiOverlayHotkey) || Current.General.GuiOverlayHotkey.Equals("None", StringComparison.OrdinalIgnoreCase))
        {
            ModLogger.Verbose("ConfigManager", $"GUI overlay hotkey empty/None; defaulting to failsafe '{GeneralConfig.DefaultGuiOverlayHotkey}'.");
            Current.General.GuiOverlayHotkey = GeneralConfig.DefaultGuiOverlayHotkey;
        }
    }

    private static void ApplyDefaultLogSettings()
    {
#if DEBUG
        ModLogger.MinimumLevel = LogLevel.Debug;
        ModLogger.FileLoggingEnabled = true;
#else
        ModLogger.MinimumLevel = LogLevel.Info;
        ModLogger.FileLoggingEnabled = false;
#endif
    }

    public static void LoadConfig()
    {
        lock (ConfigLock)
        {
            string primaryPath = GetConfigFilePath();
            string rootDir = ModLogger.GetModRootDirectory();
            ModLogger.Verbose("ConfigManager", $"Attempting to load configuration from primary path: '{primaryPath}'");
            try
            {
                if (File.Exists(primaryPath))
                {
                    string json = File.ReadAllText(primaryPath);
                    ModLogger.Verbose("ConfigManager", $"Read {json.Length} bytes of JSON configuration from primary path.");
                    ModConfig? loaded = JsonSerializer.Deserialize<ModConfig>(json, JsonOptions);
                    if (loaded != null)
                    {
                        Current = loaded;
                        EnsureHotkeyFailsafes();
                        ApplyDefaultLogSettings();
                        ModLogger.Debug($"Loaded configuration successfully from root directory: {primaryPath} (MinimumLevel={ModLogger.MinimumLevel})");
                        return;
                    }
                }

                // Fallback checks if primary config.json in root does not exist yet:
                // Check config/config.json or config/default_config.json in mod root, or legacy user data dir
                string[] fallbackCandidates = new[]
                {
                    Path.Combine(rootDir, "config", "config.json"),
                    Path.Combine(rootDir, "config", "default_config.json"),
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config", "default_config.json"),
                    Path.Combine(OS.GetUserDataDir(), "AIOTweaks", "config.json")
                };

                foreach (string fallbackPath in fallbackCandidates)
                {
                    try
                    {
                        if (!string.IsNullOrEmpty(fallbackPath) && File.Exists(fallbackPath))
                        {
                            ModLogger.Verbose("ConfigManager", $"Checking fallback configuration at: '{fallbackPath}'");
                            string json = File.ReadAllText(fallbackPath);
                            ModConfig? loaded = JsonSerializer.Deserialize<ModConfig>(json, JsonOptions);
                            if (loaded != null)
                            {
                                Current = loaded;
                                EnsureHotkeyFailsafes();
                                ApplyDefaultLogSettings();
                                ModLogger.Debug($"Loaded configuration from fallback source: {fallbackPath}. Migrating/saving to root directory: {primaryPath}");
                                SaveConfig();
                                return;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        ModLogger.Debug($"ConfigManager fallback check note for '{fallbackPath}': {ex.Message}");
                    }
                }

                ModLogger.Warn($"Configuration file not found. Generating default configuration at root directory: {primaryPath}");
                Current = new ModConfig();
                EnsureHotkeyFailsafes();
                ApplyDefaultLogSettings();
                SaveConfig();
            }
            catch (Exception ex)
            {
                ModLogger.Error($"Failed to parse configuration file at {primaryPath}. Reverting to safe defaults.", ex);
                Current = new ModConfig();
                EnsureHotkeyFailsafes();
                ApplyDefaultLogSettings();
            }
        }
    }

    public static void SaveConfig()
    {
        lock (ConfigLock)
        {
            EnsureHotkeyFailsafes();
            string path = GetConfigFilePath();
            ModLogger.Verbose("ConfigManager", $"Saving configuration to root directory: '{path}'");
            try
            {
                string? dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string json = JsonSerializer.Serialize(Current, JsonOptions);
                string tmpPath = path + ".tmp";
                File.WriteAllText(tmpPath, json);
                File.Move(tmpPath, path, overwrite: true);
                ModLogger.Debug($"Saved configuration ({json.Length} bytes) to root directory: {path}");
            }
            catch (Exception ex)
            {
                ModLogger.Error($"Failed to save configuration to root directory: {path}", ex);
            }
        }
    }

    public static string GetPresetsFilePath()
    {
        string rootDir = ModLogger.GetModRootDirectory();
        return Path.Combine(rootDir, PresetsFileName);
    }

    public static List<string> ListPresets()
    {
        return PresetStore.List(GetPresetsFilePath(), ModLogger.Error);
    }

    public static TweakPreset? GetPreset(string name)
    {
        return PresetStore.Get(GetPresetsFilePath(), name, ModLogger.Error);
    }

    public static bool PresetExists(string name) => PresetStore.Exists(GetPresetsFilePath(), name, ModLogger.Error);

    public static bool SavePreset(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            ModLogger.Warn("Cannot save preset with empty name.");
            return false;
        }

        string trimmed = name.Trim();
        string path = GetPresetsFilePath();
        if (PresetStore.Save(path, trimmed, Current.PreRunTweaks, Current.CombatSandbox, ModLogger.Error))
        {
            ModLogger.Info($"Saved tweak preset '{trimmed}' to {path}.");
            return true;
        }
        return false;
    }

    public static bool LoadPreset(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            ModLogger.Warn("Cannot load preset with empty name.");
            return false;
        }

        string trimmed = name.Trim();
        var preset = PresetStore.Get(GetPresetsFilePath(), trimmed, ModLogger.Error);
        if (preset == null)
        {
            ModLogger.Warn($"Preset '{trimmed}' not found.");
            return false;
        }

        Current.PreRunTweaks = (preset.PreRunTweaks ?? new PreRunTweaksConfig()).Clone();
        Current.CombatSandbox = (preset.CombatSandbox ?? new CombatSandboxConfig()).Clone();
        SaveConfig();
        RuntimeStateManager.SetGameSpeed(Current.PreRunTweaks.GameSpeedMultiplier);
        ModLogger.Info($"Loaded tweak preset '{trimmed}'.");
        return true;
    }

    public static bool DeletePreset(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        string trimmed = name.Trim();
        if (PresetStore.Delete(GetPresetsFilePath(), trimmed, ModLogger.Error))
        {
            ModLogger.Info($"Deleted tweak preset '{trimmed}'.");
            return true;
        }

        ModLogger.Warn($"Preset '{trimmed}' not found or could not be deleted.");
        return false;
    }
}
