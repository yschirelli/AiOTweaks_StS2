using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Serialization;

namespace AIOTweaks.Core.Config;

/// <summary>
/// Root configuration schema for AIOTweaks mod.
/// </summary>
public sealed class ModConfig
{
    [JsonPropertyName("general")]
    public GeneralConfig General { get; set; } = new();

    [JsonPropertyName("preRunTweaks")]
    public PreRunTweaksConfig PreRunTweaks { get; set; } = new();

    [JsonPropertyName("combatSandbox")]
    public CombatSandboxConfig CombatSandbox { get; set; } = new();

    [JsonPropertyName("ui")]
    public UIConfig UI { get; set; } = new();
}

public sealed class GeneralConfig
{
    public const string DefaultConsoleHotkey = "F1";
    public const string DefaultGuiOverlayHotkey = "F3";

    private string _consoleHotkey = DefaultConsoleHotkey;
    private bool _consoleHotkeySet;

    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("consoleHotkey")]
    public string ConsoleHotkey
    {
        get => _consoleHotkey;
        set
        {
            _consoleHotkey = value;
            _consoleHotkeySet = true;
        }
    }

    [JsonPropertyName("guiOverlayHotkey")]
    public string GuiOverlayHotkey { get; set; } = DefaultGuiOverlayHotkey;

    [JsonPropertyName("toggleOverlayKey")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ToggleOverlayKey
    {
        get => null;
        set
        {
            if (!_consoleHotkeySet && !string.IsNullOrWhiteSpace(value))
            {
                _consoleHotkey = value;
            }
        }
    }

    [JsonPropertyName("quickGodModeKey")]
    public string QuickGodModeKey { get; set; } = "";

    [JsonPropertyName("quickKillEnemiesKey")]
    public string QuickKillEnemiesKey { get; set; } = "";

    [JsonPropertyName("quickOpenShopKey")]
    public string QuickOpenShopKey { get; set; } = "";

    [JsonPropertyName("quickInfiniteEnergyKey")]
    public string QuickInfiniteEnergyKey { get; set; } = "";

    [JsonPropertyName("quickOneHitKillKey")]
    public string QuickOneHitKillKey { get; set; } = "";

    [JsonPropertyName("quickFreeMapNavKey")]
    public string QuickFreeMapNavKey { get; set; } = "";

    [JsonPropertyName("quickEndTurnKey")]
    public string QuickEndTurnKey { get; set; } = "";

    [JsonPropertyName("quickGameSpeedKey")]
    public string QuickGameSpeedKey { get; set; } = "";
}

public sealed class PreRunTweaksConfig
{
    [JsonPropertyName("customSeed")]
    public string CustomSeed { get; set; } = "";

    [JsonPropertyName("bypassTutorialAndDiscoveryLocks")]
    public bool BypassTutorialAndDiscoveryLocks { get; set; } = true;

    [JsonPropertyName("goldRewardMultiplier")]
    public float GoldRewardMultiplier { get; set; } = 1.0f;

    [JsonPropertyName("shopDiscountMultiplier")]
    public float ShopDiscountMultiplier { get; set; } = 1.0f;

    [JsonPropertyName("cardRewardCount")]
    public int CardRewardCount { get; set; } = 3;

    [JsonPropertyName("startingGoldBonus")]
    public int StartingGoldBonus { get; set; } = 0;

    [JsonPropertyName("startingMaxHpBonus")]
    public int StartingMaxHpBonus { get; set; } = 0;

    [JsonPropertyName("forceNeowBonus")]
    public bool ForceNeowBonus { get; set; } = true;

    private int _mapRoomCount = 15;

    [JsonPropertyName("mapRoomCount")]
    public int MapRoomCount
    {
        get => Math.Clamp(_mapRoomCount, 15, 50);
        set => _mapRoomCount = Math.Clamp(value, 15, 50);
    }

    [JsonPropertyName("playerDamageMultiplier")]
    public float PlayerDamageMultiplier { get; set; } = 1.0f;

    [JsonPropertyName("playerDefendMultiplier")]
    public float PlayerDefendMultiplier { get; set; } = 1.0f;

    [JsonPropertyName("maxEnergy")]
    public int MaxEnergy { get; set; } = 3;

    [JsonPropertyName("enemyHealthMultiplier")]
    public float EnemyHealthMultiplier { get; set; } = 1.0f;

    [JsonPropertyName("enemyDamageMultiplier")]
    public float EnemyDamageMultiplier { get; set; } = 1.0f;

    [JsonPropertyName("enemyDefendMultiplier")]
    public float EnemyDefendMultiplier { get; set; } = 1.0f;

    [JsonPropertyName("allowMultipleRelics")]
    public bool AllowMultipleRelics { get; set; } = false;

    [JsonPropertyName("potionSlots")]
    public int PotionSlots { get; set; } = 3;

    [JsonPropertyName("freeMapNavigation")]
    public bool FreeMapNavigation { get; set; } = false;

    [JsonPropertyName("orbValueMultiplier")]
    public float OrbValueMultiplier { get; set; } = 1.0f;

    [JsonPropertyName("bonusOrbPassiveTriggers")]
    public int BonusOrbPassiveTriggers { get; set; } = 0;

    [JsonPropertyName("summonAmountMultiplier")]
    public float SummonAmountMultiplier { get; set; } = 1.0f;

    [JsonPropertyName("bonusCardPlayCount")]
    public int BonusCardPlayCount { get; set; } = 0;

    [JsonPropertyName("bonusXValue")]
    public int BonusXValue { get; set; } = 0;

    [JsonPropertyName("restSiteHealMultiplier")]
    public float RestSiteHealMultiplier { get; set; } = 1.0f;

    [JsonPropertyName("cardUpgradeChanceMultiplier")]
    public float CardUpgradeChanceMultiplier { get; set; } = 1.0f;

    [JsonPropertyName("guaranteedPotionDrops")]
    public bool GuaranteedPotionDrops { get; set; } = false;

    private int _cardRewardPickCount = 1;

    [JsonPropertyName("cardRewardPickCount")]
    public int CardRewardPickCount
    {
        get => Math.Clamp(_cardRewardPickCount, 1, 5);
        set => _cardRewardPickCount = Math.Clamp(value, 1, 5);
    }

    [JsonPropertyName("unlimitedShopCardRemoval")]
    public bool UnlimitedShopCardRemoval { get; set; } = false;

    [JsonPropertyName("autoRefillShop")]
    public bool AutoRefillShop { get; set; } = false;

    [JsonPropertyName("unlimitedCardUpgrades")]
    public bool UnlimitedCardUpgrades { get; set; } = false;

    private float _gameSpeedMultiplier = 1.0f;

    [JsonPropertyName("gameSpeedMultiplier")]
    public float GameSpeedMultiplier
    {
        get => Math.Clamp(_gameSpeedMultiplier, 0.5f, 4.0f);
        set => _gameSpeedMultiplier = Math.Clamp(value, 0.5f, 4.0f);
    }

    [JsonPropertyName("endlessMode")]
    public EndlessModeConfig EndlessMode { get; set; } = new();

    [JsonPropertyName("mapNodeDistribution")]
    public MapNodeDistributionConfig MapNodeDistribution { get; set; } = new();

    public PreRunTweaksConfig Clone()
    {
        return new PreRunTweaksConfig
        {
            CustomSeed = CustomSeed,
            BypassTutorialAndDiscoveryLocks = BypassTutorialAndDiscoveryLocks,
            GoldRewardMultiplier = GoldRewardMultiplier,
            ShopDiscountMultiplier = ShopDiscountMultiplier,
            CardRewardCount = CardRewardCount,
            StartingGoldBonus = StartingGoldBonus,
            StartingMaxHpBonus = StartingMaxHpBonus,
            ForceNeowBonus = ForceNeowBonus,
            MapRoomCount = MapRoomCount,
            PlayerDamageMultiplier = PlayerDamageMultiplier,
            PlayerDefendMultiplier = PlayerDefendMultiplier,
            MaxEnergy = MaxEnergy,
            EnemyHealthMultiplier = EnemyHealthMultiplier,
            EnemyDamageMultiplier = EnemyDamageMultiplier,
            EnemyDefendMultiplier = EnemyDefendMultiplier,
            AllowMultipleRelics = AllowMultipleRelics,
            PotionSlots = PotionSlots,
            FreeMapNavigation = FreeMapNavigation,
            OrbValueMultiplier = OrbValueMultiplier,
            BonusOrbPassiveTriggers = BonusOrbPassiveTriggers,
            SummonAmountMultiplier = SummonAmountMultiplier,
            BonusCardPlayCount = BonusCardPlayCount,
            BonusXValue = BonusXValue,
            RestSiteHealMultiplier = RestSiteHealMultiplier,
            CardUpgradeChanceMultiplier = CardUpgradeChanceMultiplier,
            GuaranteedPotionDrops = GuaranteedPotionDrops,
            CardRewardPickCount = CardRewardPickCount,
            UnlimitedShopCardRemoval = UnlimitedShopCardRemoval,
            AutoRefillShop = AutoRefillShop,
            UnlimitedCardUpgrades = UnlimitedCardUpgrades,
            GameSpeedMultiplier = GameSpeedMultiplier,
            EndlessMode = new EndlessModeConfig
            {
                Enabled = EndlessMode?.Enabled ?? false,
                EnemyScalingMultiplier = EndlessMode?.EnemyScalingMultiplier ?? 2.0f
            },
            MapNodeDistribution = new MapNodeDistributionConfig
            {
                EliteWeightMultiplier = MapNodeDistribution?.EliteWeightMultiplier ?? 1.0f,
                ShopWeightMultiplier = MapNodeDistribution?.ShopWeightMultiplier ?? 1.0f,
                EventWeightMultiplier = MapNodeDistribution?.EventWeightMultiplier ?? 1.0f,
                RestSiteWeightMultiplier = MapNodeDistribution?.RestSiteWeightMultiplier ?? 1.0f,
                CombatWeightMultiplier = MapNodeDistribution?.CombatWeightMultiplier ?? 1.0f,
                TreasureRoomMultiplier = MapNodeDistribution?.TreasureRoomMultiplier ?? 1.0f
            }
        };
    }

    public bool IsMapTweakModified()
    {
        var dist = MapNodeDistribution;
        if (dist != null && (
            Math.Abs(dist.EliteWeightMultiplier - 1.0f) > 0.001f ||
            Math.Abs(dist.ShopWeightMultiplier - 1.0f) > 0.001f ||
            Math.Abs(dist.EventWeightMultiplier - 1.0f) > 0.001f ||
            Math.Abs(dist.RestSiteWeightMultiplier - 1.0f) > 0.001f ||
            Math.Abs(dist.CombatWeightMultiplier - 1.0f) > 0.001f ||
            Math.Abs(dist.TreasureRoomMultiplier - 1.0f) > 0.001f))
        {
            return true;
        }

        return MapRoomCount != 15 ||
               FreeMapNavigation ||
               (EndlessMode?.Enabled == true);
    }

    public List<string> GetModifiedCustomTweaks()
    {
        var modified = new List<string>();
        var dist = MapNodeDistribution;
        if (dist != null)
        {
            if (Math.Abs(dist.EliteWeightMultiplier - 1.0f) > 0.001f)
                modified.Add($"Elite Weight: {dist.EliteWeightMultiplier.ToString("0.##", CultureInfo.InvariantCulture)}x");
            if (Math.Abs(dist.ShopWeightMultiplier - 1.0f) > 0.001f)
                modified.Add($"Shop Weight: {dist.ShopWeightMultiplier.ToString("0.##", CultureInfo.InvariantCulture)}x");
            if (Math.Abs(dist.EventWeightMultiplier - 1.0f) > 0.001f)
                modified.Add($"Event Weight: {dist.EventWeightMultiplier.ToString("0.##", CultureInfo.InvariantCulture)}x");
            if (Math.Abs(dist.RestSiteWeightMultiplier - 1.0f) > 0.001f)
                modified.Add($"Rest Site Weight: {dist.RestSiteWeightMultiplier.ToString("0.##", CultureInfo.InvariantCulture)}x");
            if (Math.Abs(dist.CombatWeightMultiplier - 1.0f) > 0.001f)
                modified.Add($"Combat Weight: {dist.CombatWeightMultiplier.ToString("0.##", CultureInfo.InvariantCulture)}x");
            if (Math.Abs(dist.TreasureRoomMultiplier - 1.0f) > 0.001f)
                modified.Add($"Treasure Weight: {dist.TreasureRoomMultiplier.ToString("0.##", CultureInfo.InvariantCulture)}x");
        }

        if (MapRoomCount != 15)
            modified.Add($"Map Rooms: {MapRoomCount}");
        if (FreeMapNavigation)
            modified.Add("Free Map Navigation");
        if (EndlessMode?.Enabled == true)
            modified.Add("Endless Mode");
        if (!string.IsNullOrWhiteSpace(CustomSeed))
            modified.Add($"Custom Seed: {CustomSeed.Trim()}");

        if (Math.Abs(GoldRewardMultiplier - 1.0f) > 0.001f)
            modified.Add($"Gold Reward: {GoldRewardMultiplier.ToString("0.##", CultureInfo.InvariantCulture)}x");
        if (Math.Abs(ShopDiscountMultiplier - 1.0f) > 0.001f)
            modified.Add($"Shop Prices: {ShopDiscountMultiplier.ToString("0.##", CultureInfo.InvariantCulture)}x");
        if (CardRewardCount != 3)
            modified.Add($"Card Reward Choices: {CardRewardCount}");
        if (StartingGoldBonus != 0)
            modified.Add($"Starting Gold: {(StartingGoldBonus > 0 ? "+" : "")}{StartingGoldBonus}");
        if (StartingMaxHpBonus != 0)
            modified.Add($"Starting Max HP: {(StartingMaxHpBonus > 0 ? "+" : "")}{StartingMaxHpBonus}");
        if (Math.Abs(PlayerDamageMultiplier - 1.0f) > 0.001f)
            modified.Add($"Player Damage: {PlayerDamageMultiplier.ToString("0.##", CultureInfo.InvariantCulture)}x");
        if (Math.Abs(PlayerDefendMultiplier - 1.0f) > 0.001f)
            modified.Add($"Player Block: {PlayerDefendMultiplier.ToString("0.##", CultureInfo.InvariantCulture)}x");
        if (MaxEnergy != 3)
            modified.Add($"Max Energy: {MaxEnergy}");
        if (Math.Abs(EnemyHealthMultiplier - 1.0f) > 0.001f)
            modified.Add($"Enemy HP: {EnemyHealthMultiplier.ToString("0.##", CultureInfo.InvariantCulture)}x");
        if (Math.Abs(EnemyDamageMultiplier - 1.0f) > 0.001f)
            modified.Add($"Enemy Damage: {EnemyDamageMultiplier.ToString("0.##", CultureInfo.InvariantCulture)}x");
        if (Math.Abs(EnemyDefendMultiplier - 1.0f) > 0.001f)
            modified.Add($"Enemy Block: {EnemyDefendMultiplier.ToString("0.##", CultureInfo.InvariantCulture)}x");
        if (PotionSlots != 3)
            modified.Add($"Potion Slots: {PotionSlots}");
        if (AllowMultipleRelics)
            modified.Add("Allow Duplicate Relics");
        if (Math.Abs(OrbValueMultiplier - 1.0f) > 0.001f)
            modified.Add($"Orb Value: {OrbValueMultiplier.ToString("0.##", CultureInfo.InvariantCulture)}x");
        if (BonusOrbPassiveTriggers != 0)
            modified.Add($"Bonus Orb Triggers: {(BonusOrbPassiveTriggers > 0 ? "+" : "")}{BonusOrbPassiveTriggers}");
        if (Math.Abs(SummonAmountMultiplier - 1.0f) > 0.001f)
            modified.Add($"Summon Amount: {SummonAmountMultiplier.ToString("0.##", CultureInfo.InvariantCulture)}x");
        if (BonusCardPlayCount != 0)
            modified.Add($"Bonus Card Plays: {(BonusCardPlayCount > 0 ? "+" : "")}{BonusCardPlayCount}");
        if (BonusXValue != 0)
            modified.Add($"Bonus X Value: {(BonusXValue > 0 ? "+" : "")}{BonusXValue}");
        if (Math.Abs(RestSiteHealMultiplier - 1.0f) > 0.001f)
            modified.Add($"Rest Site Heal: {RestSiteHealMultiplier.ToString("0.##", CultureInfo.InvariantCulture)}x");
        if (Math.Abs(CardUpgradeChanceMultiplier - 1.0f) > 0.001f)
            modified.Add($"Card Upgrade Chance: {CardUpgradeChanceMultiplier.ToString("0.##", CultureInfo.InvariantCulture)}x");
        if (GuaranteedPotionDrops)
            modified.Add("Guaranteed Potion Drops");
        if (CardRewardPickCount != 1)
            modified.Add($"Card Picks Per Reward: {CardRewardPickCount}");
        if (UnlimitedShopCardRemoval)
            modified.Add("Unlimited Shop Removals");
        if (AutoRefillShop)
            modified.Add("Auto-Refill Shop");
        if (UnlimitedCardUpgrades)
            modified.Add("Unlimited Card Upgrades");

        return modified;
    }

    public bool IsCustomRun() => GetModifiedCustomTweaks().Count > 0;
}

public sealed class EndlessModeConfig
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = false;

    [JsonPropertyName("enemyScalingMultiplier")]
    public float EnemyScalingMultiplier { get; set; } = 2.0f;
}

public sealed class MapNodeDistributionConfig
{
    [JsonPropertyName("eliteWeightMultiplier")]
    public float EliteWeightMultiplier { get; set; } = 1.0f;

    [JsonPropertyName("shopWeightMultiplier")]
    public float ShopWeightMultiplier { get; set; } = 1.0f;

    [JsonPropertyName("eventWeightMultiplier")]
    public float EventWeightMultiplier { get; set; } = 1.0f;

    [JsonPropertyName("restSiteWeightMultiplier")]
    public float RestSiteWeightMultiplier { get; set; } = 1.0f;

    [JsonPropertyName("combatWeightMultiplier")]
    public float CombatWeightMultiplier { get; set; } = 1.0f;

    [JsonPropertyName("treasureRoomMultiplier")]
    public float TreasureRoomMultiplier { get; set; } = 1.0f;
}

public sealed class CombatSandboxConfig
{
    [JsonPropertyName("godMode")]
    public bool GodMode { get; set; } = false;

    [JsonPropertyName("infiniteEnergy")]
    public bool InfiniteEnergy { get; set; } = false;

    [JsonPropertyName("oneHitKill")]
    public bool OneHitKill { get; set; } = false;

    [JsonPropertyName("bonusDrawPerTurn")]
    public int BonusDrawPerTurn { get; set; } = 0;

    [JsonPropertyName("infinitePotions")]
    public bool InfinitePotions { get; set; } = false;

    [JsonPropertyName("noCardExhaust")]
    public bool NoCardExhaust { get; set; } = false;

    [JsonPropertyName("infiniteStars")]
    public bool InfiniteStars { get; set; } = false;

    [JsonPropertyName("keepBlockBetweenTurns")]
    public bool KeepBlockBetweenTurns { get; set; } = false;

    [JsonPropertyName("noEtherealExhaust")]
    public bool NoEtherealExhaust { get; set; } = false;

    [JsonPropertyName("noCardAfflictions")]
    public bool NoCardAfflictions { get; set; } = false;

    public CombatSandboxConfig Clone()
    {
        return new CombatSandboxConfig
        {
            GodMode = GodMode,
            InfiniteEnergy = InfiniteEnergy,
            OneHitKill = OneHitKill,
            BonusDrawPerTurn = BonusDrawPerTurn,
            InfinitePotions = InfinitePotions,
            NoCardExhaust = NoCardExhaust,
            InfiniteStars = InfiniteStars,
            KeepBlockBetweenTurns = KeepBlockBetweenTurns,
            NoEtherealExhaust = NoEtherealExhaust,
            NoCardAfflictions = NoCardAfflictions
        };
    }
}

public sealed class FavoritesConfig
{
    [JsonPropertyName("cards")]
    public List<string> Cards { get; set; } = new();

    [JsonPropertyName("relics")]
    public List<string> Relics { get; set; } = new();

    [JsonPropertyName("potions")]
    public List<string> Potions { get; set; } = new();

    [JsonPropertyName("statuses")]
    public List<string> Statuses { get; set; } = new();

    public List<string> GetList(string category)
    {
        string normalized = category?.Trim().ToLowerInvariant() ?? "";
        return normalized switch
        {
            "cards" => Cards ??= new(),
            "relics" => Relics ??= new(),
            "potions" => Potions ??= new(),
            "statuses" => Statuses ??= new(),
            _ => throw new ArgumentException($"Unsupported favorites category: '{category}'.", nameof(category))
        };
    }

    public bool Contains(string category, string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        string trimmed = id.Trim();
        var list = GetList(category);
        return list.Any(item => string.Equals(item, trimmed, StringComparison.OrdinalIgnoreCase));
    }

    public bool Toggle(string category, string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        string trimmed = id.Trim();
        var list = GetList(category);
        int removed = list.RemoveAll(item => string.Equals(item, trimmed, StringComparison.OrdinalIgnoreCase));
        if (removed > 0)
        {
            return false;
        }

        list.Add(trimmed);
        return true;
    }

    public FavoritesConfig Clone()
    {
        return new FavoritesConfig
        {
            Cards = Cards != null ? new List<string>(Cards) : new List<string>(),
            Relics = Relics != null ? new List<string>(Relics) : new List<string>(),
            Potions = Potions != null ? new List<string>(Potions) : new List<string>(),
            Statuses = Statuses != null ? new List<string>(Statuses) : new List<string>()
        };
    }
}

public sealed class MiniHudConfig
{
    private float _opacity = 0.85f;

    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = false;

    [JsonPropertyName("posX")]
    public float? PosX { get; set; }

    [JsonPropertyName("posY")]
    public float? PosY { get; set; }

    [JsonPropertyName("opacity")]
    public float Opacity
    {
        get => Math.Clamp(_opacity, 0.3f, 1.0f);
        set => _opacity = Math.Clamp(value, 0.3f, 1.0f);
    }

    [JsonPropertyName("hideWhenIdle")]
    public bool HideWhenIdle { get; set; } = true;

    [JsonPropertyName("showGodMode")]
    public bool ShowGodMode { get; set; } = true;

    [JsonPropertyName("showInfiniteEnergy")]
    public bool ShowInfiniteEnergy { get; set; } = true;

    [JsonPropertyName("showOneHitKill")]
    public bool ShowOneHitKill { get; set; } = true;

    [JsonPropertyName("showInfinitePotions")]
    public bool ShowInfinitePotions { get; set; } = true;

    [JsonPropertyName("showNoExhaust")]
    public bool ShowNoExhaust { get; set; } = true;

    [JsonPropertyName("showInfiniteStars")]
    public bool ShowInfiniteStars { get; set; } = true;

    [JsonPropertyName("showKeepBlock")]
    public bool ShowKeepBlock { get; set; } = true;

    [JsonPropertyName("showKeepEthereal")]
    public bool ShowKeepEthereal { get; set; } = true;

    [JsonPropertyName("showNoAfflictions")]
    public bool ShowNoAfflictions { get; set; } = true;

    [JsonPropertyName("showFreeMapNav")]
    public bool ShowFreeMapNav { get; set; } = true;

    [JsonPropertyName("showGameSpeed")]
    public bool ShowGameSpeed { get; set; } = true;

    [JsonPropertyName("showEndlessLoop")]
    public bool ShowEndlessLoop { get; set; } = true;

    public MiniHudConfig Clone()
    {
        return new MiniHudConfig
        {
            Enabled = Enabled,
            PosX = PosX,
            PosY = PosY,
            Opacity = Opacity,
            HideWhenIdle = HideWhenIdle,
            ShowGodMode = ShowGodMode,
            ShowInfiniteEnergy = ShowInfiniteEnergy,
            ShowOneHitKill = ShowOneHitKill,
            ShowInfinitePotions = ShowInfinitePotions,
            ShowNoExhaust = ShowNoExhaust,
            ShowInfiniteStars = ShowInfiniteStars,
            ShowKeepBlock = ShowKeepBlock,
            ShowKeepEthereal = ShowKeepEthereal,
            ShowNoAfflictions = ShowNoAfflictions,
            ShowFreeMapNav = ShowFreeMapNav,
            ShowGameSpeed = ShowGameSpeed,
            ShowEndlessLoop = ShowEndlessLoop
        };
    }
}

public sealed class UIConfig
{
    [JsonPropertyName("showDebugConsoleOnStart")]
    public bool ShowDebugConsoleOnStart { get; set; } = false;

    [JsonPropertyName("menuPosX")]
    public float? MenuPosX { get; set; }

    [JsonPropertyName("menuPosY")]
    public float? MenuPosY { get; set; }

    [JsonPropertyName("menuWidth")]
    public float? MenuWidth { get; set; }

    [JsonPropertyName("menuHeight")]
    public float? MenuHeight { get; set; }

    [JsonPropertyName("favorites")]
    public FavoritesConfig Favorites { get; set; } = new();

    [JsonPropertyName("activePresetName")]
    public string ActivePresetName { get; set; } = "";

    [JsonPropertyName("miniHud")]
    public MiniHudConfig MiniHud { get; set; } = new();
}

public sealed class CardCostOverrideEntry
{
    [JsonPropertyName("deckIndex")]
    public int DeckIndex { get; set; }

    [JsonPropertyName("cardType")]
    public string CardType { get; set; } = "";

    [JsonPropertyName("cost")]
    public int Cost { get; set; }
}

