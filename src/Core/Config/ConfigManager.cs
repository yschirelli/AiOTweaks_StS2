using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using AIOTweaks.Core.Logging;
using AIOTweaks.Core.State;
using AIOTweaks.Hooks;
using Godot;

namespace AIOTweaks.Core.Config;

[JsonSerializable(typeof(TweakPreset))]
[JsonSerializable(typeof(Dictionary<string, TweakPreset>))]
[JsonSourceGenerationOptions(WriteIndented = true, PropertyNameCaseInsensitive = true)]
internal partial class PresetsJsonContext : JsonSerializerContext
{
}

public sealed class TweakPreset
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("savedAtUtc")]
    public DateTime SavedAtUtc { get; set; } = DateTime.UtcNow;

    [JsonPropertyName("preRunTweaks")]
    public PreRunTweaksConfig PreRunTweaks { get; set; } = new();

    [JsonPropertyName("combatSandbox")]
    public CombatSandboxConfig CombatSandbox { get; set; } = new();
}

/// <summary>
/// Manages reading, writing, caching, and fallback validation of AIOTweaks configuration.
/// Saves and loads settings directly from the mod root directory (config.json) so settings persist across game sessions.
/// </summary>
public static class ConfigManager
{
    public const string ConfigFileName = "config.json";
    public const string PresetsFileName = "presets.json";

    private static readonly object PresetsLock = new();

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private static readonly JsonSerializerOptions PresetsJsonOptions = new(PresetsJsonContext.Default.Options)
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
                    ModLogger.Info($"Loaded configuration successfully from root directory: {primaryPath} (MinimumLevel={ModLogger.MinimumLevel})");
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
                            ModLogger.Info($"Loaded configuration from fallback source: {fallbackPath}. Migrating/saving to root directory: {primaryPath}");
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

    public static void SaveConfig()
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
            ModLogger.Info($"Saved configuration ({json.Length} bytes) to root directory: {path}");
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to save configuration to root directory: {path}", ex);
        }
    }

    public static string GetPresetsFilePath()
    {
        string rootDir = ModLogger.GetModRootDirectory();
        return Path.Combine(rootDir, PresetsFileName);
    }

    private static bool TryLoadPresetsDictionary(out Dictionary<string, TweakPreset> presets)
    {
        presets = new Dictionary<string, TweakPreset>(StringComparer.OrdinalIgnoreCase);
        string path = GetPresetsFilePath();
        try
        {
            if (!File.Exists(path))
            {
                return true;
            }

            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
            {
                return true;
            }

            var loaded = JsonSerializer.Deserialize<Dictionary<string, TweakPreset>>(json, PresetsJsonOptions);
            if (loaded == null)
            {
                ModLogger.Error($"Presets file at '{path}' deserialized to null; refusing to overwrite existing data.");
                return false;
            }

            presets = new Dictionary<string, TweakPreset>(loaded, StringComparer.OrdinalIgnoreCase);
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to read presets file at '{path}'", ex);
            return false;
        }
    }

    private static bool SavePresetsDictionary(Dictionary<string, TweakPreset> presets)
    {
        string path = GetPresetsFilePath();
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonSerializer.Serialize(presets, PresetsJsonContext.Default.DictionaryStringTweakPreset);
            string tmpPath = path + ".tmp";
            File.WriteAllText(tmpPath, json);
            File.Move(tmpPath, path, overwrite: true);
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Error($"Failed to write presets file at '{path}'", ex);
            return false;
        }
    }

    public static List<string> ListPresets()
    {
        lock (PresetsLock)
        {
            if (!TryLoadPresetsDictionary(out var presets))
            {
                return new List<string>();
            }
            return presets.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList();
        }
    }

    public static bool SavePreset(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            ModLogger.Warn("Cannot save preset with empty name.");
            return false;
        }

        string trimmed = name.Trim();
        lock (PresetsLock)
        {
            if (!TryLoadPresetsDictionary(out var presets))
            {
                ModLogger.Error($"Aborted saving preset '{trimmed}' because existing presets.json could not be parsed.");
                return false;
            }

            presets[trimmed] = new TweakPreset
            {
                Name = trimmed,
                SavedAtUtc = DateTime.UtcNow,
                PreRunTweaks = (Current.PreRunTweaks ?? new PreRunTweaksConfig()).Clone(),
                CombatSandbox = (Current.CombatSandbox ?? new CombatSandboxConfig()).Clone()
            };

            if (SavePresetsDictionary(presets))
            {
                ModLogger.Info($"Saved tweak preset '{trimmed}' to {GetPresetsFilePath()}.");
                return true;
            }
            return false;
        }
    }

    public static bool LoadPreset(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            ModLogger.Warn("Cannot load preset with empty name.");
            return false;
        }

        string trimmed = name.Trim();
        TweakPreset? preset;
        lock (PresetsLock)
        {
            if (!TryLoadPresetsDictionary(out var presets))
            {
                return false;
            }
            if (!presets.TryGetValue(trimmed, out preset) || preset == null)
            {
                ModLogger.Warn($"Preset '{trimmed}' not found.");
                return false;
            }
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
        lock (PresetsLock)
        {
            if (!TryLoadPresetsDictionary(out var presets))
            {
                ModLogger.Error($"Aborted deleting preset '{trimmed}' because existing presets.json could not be parsed.");
                return false;
            }
            if (!presets.Remove(trimmed))
            {
                ModLogger.Warn($"Preset '{trimmed}' not found to delete.");
                return false;
            }

            if (SavePresetsDictionary(presets))
            {
                ModLogger.Info($"Deleted tweak preset '{trimmed}'.");
                return true;
            }
            return false;
        }
    }
}
