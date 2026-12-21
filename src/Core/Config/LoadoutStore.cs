using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace AIOTweaks.Core.Config;

/// <summary>
/// Pure C# storage engine for saved build loadouts (loadouts.json) with atomic writes
/// and refusal to overwrite corrupt JSON files.
/// </summary>
public static class LoadoutStore
{
    private static readonly object LoadoutsLock = new();

    private static readonly JsonSerializerOptions LoadoutsJsonOptions = new(LoadoutsJsonContext.Default.Options)
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static bool TryLoadDictionary(string loadoutsPath, out Dictionary<string, BuildLoadout> loadouts, Action<string, Exception?>? onError = null)
    {
        loadouts = new Dictionary<string, BuildLoadout>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (!File.Exists(loadoutsPath))
            {
                return true;
            }

            string json = File.ReadAllText(loadoutsPath);
            if (string.IsNullOrWhiteSpace(json))
            {
                return true;
            }

            var loaded = JsonSerializer.Deserialize<Dictionary<string, BuildLoadout>>(json, LoadoutsJsonOptions);
            if (loaded == null)
            {
                onError?.Invoke($"Loadouts file at '{loadoutsPath}' deserialized to null; refusing to overwrite existing data.", null);
                return false;
            }

            loadouts = new Dictionary<string, BuildLoadout>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in loaded)
            {
                loadouts[kv.Key] = kv.Value;
            }
            return true;
        }
        catch (Exception ex)
        {
            onError?.Invoke($"Failed to read loadouts file at '{loadoutsPath}'", ex);
            return false;
        }
    }

    public static bool SaveDictionary(string loadoutsPath, Dictionary<string, BuildLoadout> loadouts, Action<string, Exception?>? onError = null)
    {
        try
        {
            string? dir = Path.GetDirectoryName(loadoutsPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonSerializer.Serialize(loadouts, LoadoutsJsonContext.Default.DictionaryStringBuildLoadout);
            string tmpPath = loadoutsPath + ".tmp";
            File.WriteAllText(tmpPath, json);
            File.Move(tmpPath, loadoutsPath, overwrite: true);
            return true;
        }
        catch (Exception ex)
        {
            onError?.Invoke($"Failed to write loadouts file at '{loadoutsPath}'", ex);
            return false;
        }
    }

    public static List<string> List(string loadoutsPath, Action<string, Exception?>? onError = null)
    {
        lock (LoadoutsLock)
        {
            if (!TryLoadDictionary(loadoutsPath, out var loadouts, onError))
            {
                return new List<string>();
            }
            return loadouts.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList();
        }
    }

    public static BuildLoadout? Get(string loadoutsPath, string name, Action<string, Exception?>? onError = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        string trimmed = name.Trim();
        lock (LoadoutsLock)
        {
            if (!TryLoadDictionary(loadoutsPath, out var loadouts, onError) || !loadouts.TryGetValue(trimmed, out var loadout) || loadout == null)
            {
                return null;
            }

            var clone = loadout.Clone();
            clone.Name = string.IsNullOrWhiteSpace(clone.Name) ? trimmed : clone.Name;
            return clone;
        }
    }

    public static bool Exists(string loadoutsPath, string name, Action<string, Exception?>? onError = null)
    {
        return Get(loadoutsPath, name, onError) != null;
    }

    public static bool Save(string loadoutsPath, string name, BuildLoadout loadout, Action<string, Exception?>? onError = null)
    {
        if (string.IsNullOrWhiteSpace(name) || loadout == null)
        {
            return false;
        }

        string trimmed = name.Trim();
        lock (LoadoutsLock)
        {
            if (!TryLoadDictionary(loadoutsPath, out var loadouts, onError))
            {
                onError?.Invoke($"Aborted saving loadout '{trimmed}' because existing loadouts.json could not be parsed.", null);
                return false;
            }

            var clone = loadout.Clone();
            clone.SchemaVersion = BuildLoadout.CurrentSchemaVersion;
            clone.Name = trimmed;
            clone.SavedAtUtc = DateTime.UtcNow;

            loadouts.Remove(trimmed);
            loadouts[trimmed] = clone;

            return SaveDictionary(loadoutsPath, loadouts, onError);
        }
    }

    public static bool Delete(string loadoutsPath, string name, Action<string, Exception?>? onError = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        string trimmed = name.Trim();
        lock (LoadoutsLock)
        {
            if (!TryLoadDictionary(loadoutsPath, out var loadouts, onError))
            {
                onError?.Invoke($"Aborted deleting loadout '{trimmed}' because existing loadouts.json could not be parsed.", null);
                return false;
            }

            if (!loadouts.Remove(trimmed))
            {
                return false;
            }

            return SaveDictionary(loadoutsPath, loadouts, onError);
        }
    }
}

/// <summary>
/// Encodes and decodes BuildLoadout instances into compact shareable Base64Url + GZip strings.
/// </summary>
public static class LoadoutCodec
{
    public const string Prefix = "AIOT1:";
    public const int MaxEncodedLength = 32768;
    public const int MaxDecompressedBytes = 262144;

    public static string Encode(BuildLoadout loadout)
    {
        ArgumentNullException.ThrowIfNull(loadout);

        byte[] jsonBytes = JsonSerializer.SerializeToUtf8Bytes(loadout, LoadoutsCompactJsonContext.Default.BuildLoadout);
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            gzip.Write(jsonBytes, 0, jsonBytes.Length);
        }

        string base64Url = Convert.ToBase64String(output.ToArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        return Prefix + base64Url;
    }

    public static bool TryDecode(string? code, out BuildLoadout? loadout, out string error)
    {
        loadout = null;
        error = "";

        if (string.IsNullOrWhiteSpace(code))
        {
            error = "Loadout code is empty.";
            return false;
        }

        string trimmed = code.Trim();
        if (trimmed.Length > MaxEncodedLength)
        {
            error = $"Loadout code exceeds maximum allowed length of {MaxEncodedLength} characters.";
            return false;
        }

        if (!trimmed.StartsWith(Prefix, StringComparison.Ordinal))
        {
            error = $"Invalid loadout code prefix. Expected '{Prefix}'.";
            return false;
        }

        string payload = trimmed.Substring(Prefix.Length);
        if (string.IsNullOrEmpty(payload))
        {
            error = "Loadout code payload is empty.";
            return false;
        }

        byte[] compressedBytes;
        try
        {
            string base64 = payload.Replace('-', '+').Replace('_', '/');
            switch (base64.Length % 4)
            {
                case 0:
                    break;
                case 2:
                    base64 += "==";
                    break;
                case 3:
                    base64 += "=";
                    break;
                default:
                    error = "Loadout code contains invalid Base64Url length.";
                    return false;
            }

            compressedBytes = Convert.FromBase64String(base64);
        }
        catch (FormatException)
        {
            error = "Loadout code contains invalid Base64Url characters.";
            return false;
        }

        byte[] decompressedBytes;
        try
        {
            using var input = new MemoryStream(compressedBytes);
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            byte[] buffer = new byte[4096];
            int totalRead = 0;
            int read;
            while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
            {
                totalRead += read;
                if (totalRead > MaxDecompressedBytes)
                {
                    error = $"Decompressed loadout exceeds maximum allowed size of {MaxDecompressedBytes} bytes.";
                    return false;
                }
                output.Write(buffer, 0, read);
            }

            decompressedBytes = output.ToArray();
        }
        catch (Exception ex)
        {
            error = $"Failed to decompress loadout code: {ex.Message}";
            return false;
        }

        try
        {
            string json = Encoding.UTF8.GetString(decompressedBytes);
            var parsed = JsonSerializer.Deserialize(json, LoadoutsCompactJsonContext.Default.BuildLoadout);
            if (parsed == null)
            {
                error = "Loadout JSON deserialized to null.";
                return false;
            }

            if (parsed.SchemaVersion != BuildLoadout.CurrentSchemaVersion)
            {
                error = $"Unsupported loadout schema version '{parsed.SchemaVersion}'. Expected {BuildLoadout.CurrentSchemaVersion}.";
                return false;
            }

            parsed.Cards ??= new List<LoadoutCardEntry>();
            parsed.Relics ??= new List<LoadoutRelicEntry>();
            parsed.Potions ??= new List<string>();
            loadout = parsed;
            return true;
        }
        catch (JsonException ex)
        {
            error = $"Failed to parse loadout JSON: {ex.Message}";
            return false;
        }
        catch (Exception ex)
        {
            error = $"Failed to decode loadout: {ex.Message}";
            return false;
        }
    }
}
