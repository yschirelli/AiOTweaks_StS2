using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AIOTweaks.Core.Config;

[JsonSerializable(typeof(TweakPreset))]
[JsonSerializable(typeof(Dictionary<string, TweakPreset>))]
[JsonSerializable(typeof(FavoritesConfig))]
[JsonSerializable(typeof(List<string>))]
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

    [JsonPropertyName("favorites")]
    public FavoritesConfig Favorites { get; set; } = new();
}

/// <summary>
/// Pure C# storage engine for named tweak presets (presets.json) with atomic writes
/// and refusal to overwrite corrupt JSON files.
/// </summary>
public static class PresetStore
{
    private static readonly object PresetsLock = new();

    private static readonly JsonSerializerOptions PresetsJsonOptions = new(PresetsJsonContext.Default.Options)
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static bool TryLoadDictionary(string presetsPath, out Dictionary<string, TweakPreset> presets, Action<string, Exception?>? onError = null)
    {
        presets = new Dictionary<string, TweakPreset>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (!File.Exists(presetsPath))
            {
                return true;
            }

            string json = File.ReadAllText(presetsPath);
            if (string.IsNullOrWhiteSpace(json))
            {
                return true;
            }

            var loaded = JsonSerializer.Deserialize<Dictionary<string, TweakPreset>>(json, PresetsJsonOptions);
            if (loaded == null)
            {
                onError?.Invoke($"Presets file at '{presetsPath}' deserialized to null; refusing to overwrite existing data.", null);
                return false;
            }

            presets = new Dictionary<string, TweakPreset>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in loaded)
            {
                presets[kv.Key] = kv.Value;
            }
            return true;
        }
        catch (Exception ex)
        {
            onError?.Invoke($"Failed to read presets file at '{presetsPath}'", ex);
            return false;
        }
    }

    public static bool SaveDictionary(string presetsPath, Dictionary<string, TweakPreset> presets, Action<string, Exception?>? onError = null)
    {
        try
        {
            string? dir = Path.GetDirectoryName(presetsPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonSerializer.Serialize(presets, PresetsJsonContext.Default.DictionaryStringTweakPreset);
            string tmpPath = presetsPath + ".tmp";
            File.WriteAllText(tmpPath, json);
            File.Move(tmpPath, presetsPath, overwrite: true);
            return true;
        }
        catch (Exception ex)
        {
            onError?.Invoke($"Failed to write presets file at '{presetsPath}'", ex);
            return false;
        }
    }

    public static List<string> List(string presetsPath, Action<string, Exception?>? onError = null)
    {
        lock (PresetsLock)
        {
            if (!TryLoadDictionary(presetsPath, out var presets, onError))
            {
                return new List<string>();
            }
            return presets.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList();
        }
    }

    public static TweakPreset? Get(string presetsPath, string name, Action<string, Exception?>? onError = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        string trimmed = name.Trim();
        lock (PresetsLock)
        {
            if (!TryLoadDictionary(presetsPath, out var presets, onError) || !presets.TryGetValue(trimmed, out var preset) || preset == null)
            {
                return null;
            }

            return new TweakPreset
            {
                Name = string.IsNullOrWhiteSpace(preset.Name) ? trimmed : preset.Name,
                SavedAtUtc = preset.SavedAtUtc,
                PreRunTweaks = (preset.PreRunTweaks ?? new PreRunTweaksConfig()).Clone(),
                CombatSandbox = (preset.CombatSandbox ?? new CombatSandboxConfig()).Clone(),
                Favorites = (preset.Favorites ?? new FavoritesConfig()).Clone()
            };
        }
    }

    public static bool Exists(string presetsPath, string name, Action<string, Exception?>? onError = null)
    {
        return Get(presetsPath, name, onError) != null;
    }

    public static bool Save(string presetsPath, string name, PreRunTweaksConfig? preRunTweaks, CombatSandboxConfig? combatSandbox, Action<string, Exception?>? onError = null, FavoritesConfig? favorites = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        string trimmed = name.Trim();
        lock (PresetsLock)
        {
            if (!TryLoadDictionary(presetsPath, out var presets, onError))
            {
                onError?.Invoke($"Aborted saving preset '{trimmed}' because existing presets.json could not be parsed.", null);
                return false;
            }

            presets.Remove(trimmed);
            presets[trimmed] = new TweakPreset
            {
                Name = trimmed,
                SavedAtUtc = DateTime.UtcNow,
                PreRunTweaks = (preRunTweaks ?? new PreRunTweaksConfig()).Clone(),
                CombatSandbox = (combatSandbox ?? new CombatSandboxConfig()).Clone(),
                Favorites = (favorites ?? new FavoritesConfig()).Clone()
            };

            return SaveDictionary(presetsPath, presets, onError);
        }
    }

    public static bool UpdateFavoritesOnly(string presetsPath, string name, FavoritesConfig favorites, Action<string, Exception?>? onError = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        string trimmed = name.Trim();
        lock (PresetsLock)
        {
            if (!TryLoadDictionary(presetsPath, out var presets, onError))
            {
                return false;
            }

            if (!presets.TryGetValue(trimmed, out var preset) || preset == null)
            {
                return false;
            }

            preset.Favorites = (favorites ?? new FavoritesConfig()).Clone();
            return SaveDictionary(presetsPath, presets, onError);
        }
    }

    public static bool Delete(string presetsPath, string name, Action<string, Exception?>? onError = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        string trimmed = name.Trim();
        lock (PresetsLock)
        {
            if (!TryLoadDictionary(presetsPath, out var presets, onError))
            {
                onError?.Invoke($"Aborted deleting preset '{trimmed}' because existing presets.json could not be parsed.", null);
                return false;
            }

            if (!presets.Remove(trimmed))
            {
                return false;
            }

            return SaveDictionary(presetsPath, presets, onError);
        }
    }
}
