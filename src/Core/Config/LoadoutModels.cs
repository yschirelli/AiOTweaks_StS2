using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace AIOTweaks.Core.Config;

[JsonSerializable(typeof(BuildLoadout))]
[JsonSerializable(typeof(Dictionary<string, BuildLoadout>))]
[JsonSerializable(typeof(LoadoutCardEntry))]
[JsonSerializable(typeof(LoadoutRelicEntry))]
[JsonSerializable(typeof(List<LoadoutCardEntry>))]
[JsonSerializable(typeof(List<LoadoutRelicEntry>))]
[JsonSerializable(typeof(List<string>))]
[JsonSourceGenerationOptions(WriteIndented = true, PropertyNameCaseInsensitive = true)]
internal partial class LoadoutsJsonContext : JsonSerializerContext
{
}

[JsonSerializable(typeof(BuildLoadout))]
[JsonSerializable(typeof(LoadoutCardEntry))]
[JsonSerializable(typeof(LoadoutRelicEntry))]
[JsonSerializable(typeof(List<LoadoutCardEntry>))]
[JsonSerializable(typeof(List<LoadoutRelicEntry>))]
[JsonSerializable(typeof(List<string>))]
[JsonSourceGenerationOptions(WriteIndented = false, PropertyNameCaseInsensitive = true)]
internal partial class LoadoutsCompactJsonContext : JsonSerializerContext
{
}

public sealed class BuildLoadout
{
    public const int CurrentSchemaVersion = 1;

    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("savedAtUtc")]
    public DateTime SavedAtUtc { get; set; } = DateTime.UtcNow;

    [JsonPropertyName("characterId")]
    public string CharacterId { get; set; } = "";

    [JsonPropertyName("gold")]
    public int Gold { get; set; }

    [JsonPropertyName("currentHp")]
    public int CurrentHp { get; set; }

    [JsonPropertyName("maxHp")]
    public int MaxHp { get; set; }

    [JsonPropertyName("maxPotionSlots")]
    public int MaxPotionSlots { get; set; } = 3;

    [JsonPropertyName("cards")]
    public List<LoadoutCardEntry> Cards { get; set; } = new();

    [JsonPropertyName("relics")]
    public List<LoadoutRelicEntry> Relics { get; set; } = new();

    [JsonPropertyName("potions")]
    public List<string> Potions { get; set; } = new();

    public BuildLoadout Clone()
    {
        return new BuildLoadout
        {
            SchemaVersion = SchemaVersion,
            Name = Name ?? "",
            SavedAtUtc = SavedAtUtc,
            CharacterId = CharacterId ?? "",
            Gold = Gold,
            CurrentHp = CurrentHp,
            MaxHp = MaxHp,
            MaxPotionSlots = MaxPotionSlots,
            Cards = Cards?.Select(c => c.Clone()).ToList() ?? new List<LoadoutCardEntry>(),
            Relics = Relics?.Select(r => r.Clone()).ToList() ?? new List<LoadoutRelicEntry>(),
            Potions = Potions != null ? new List<string>(Potions) : new List<string>()
        };
    }
}

public sealed class LoadoutCardEntry
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("upgradeLevel")]
    public int UpgradeLevel { get; set; }

    [JsonPropertyName("energyCost")]
    public int? EnergyCost { get; set; }

    [JsonPropertyName("enchantmentId")]
    public string? EnchantmentId { get; set; }

    [JsonPropertyName("enchantmentAmount")]
    public decimal EnchantmentAmount { get; set; }

    [JsonPropertyName("addedKeywords")]
    public List<string>? AddedKeywords { get; set; }

    [JsonPropertyName("removedKeywords")]
    public List<string>? RemovedKeywords { get; set; }

    public LoadoutCardEntry Clone()
    {
        return new LoadoutCardEntry
        {
            Id = Id ?? "",
            UpgradeLevel = UpgradeLevel,
            EnergyCost = EnergyCost,
            EnchantmentId = EnchantmentId,
            EnchantmentAmount = EnchantmentAmount,
            AddedKeywords = AddedKeywords != null ? new List<string>(AddedKeywords) : null,
            RemovedKeywords = RemovedKeywords != null ? new List<string>(RemovedKeywords) : null
        };
    }
}

public sealed class LoadoutRelicEntry
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("counter")]
    public int? Counter { get; set; }

    public LoadoutRelicEntry Clone()
    {
        return new LoadoutRelicEntry
        {
            Id = Id ?? "",
            Counter = Counter
        };
    }
}

public sealed class LoadoutApplyOptions
{
    public bool ReplaceExisting { get; set; } = true;
    public bool ApplyDeck { get; set; } = true;
    public bool ApplyRelics { get; set; } = true;
    public bool ApplyPotions { get; set; } = true;
    public bool ApplyVitalsAndGold { get; set; } = true;
}
