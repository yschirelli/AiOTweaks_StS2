using System;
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

    public bool IsCustomRun()
    {
        if (IsMapTweakModified()) return true;
        if (!string.IsNullOrWhiteSpace(CustomSeed)) return true;

        return Math.Abs(GoldRewardMultiplier - 1.0f) > 0.001f ||
               Math.Abs(ShopDiscountMultiplier - 1.0f) > 0.001f ||
               CardRewardCount != 3 ||
               StartingGoldBonus != 0 ||
               StartingMaxHpBonus != 0 ||
               Math.Abs(PlayerDamageMultiplier - 1.0f) > 0.001f ||
               Math.Abs(PlayerDefendMultiplier - 1.0f) > 0.001f ||
               MaxEnergy != 3 ||
               Math.Abs(EnemyHealthMultiplier - 1.0f) > 0.001f ||
               Math.Abs(EnemyDamageMultiplier - 1.0f) > 0.001f ||
               Math.Abs(EnemyDefendMultiplier - 1.0f) > 0.001f ||
               PotionSlots != 3 ||
               AllowMultipleRelics ||
               Math.Abs(OrbValueMultiplier - 1.0f) > 0.001f ||
               BonusOrbPassiveTriggers != 0 ||
               Math.Abs(SummonAmountMultiplier - 1.0f) > 0.001f ||
               BonusCardPlayCount != 0 ||
               BonusXValue != 0 ||
               Math.Abs(RestSiteHealMultiplier - 1.0f) > 0.001f ||
               Math.Abs(CardUpgradeChanceMultiplier - 1.0f) > 0.001f ||
               GuaranteedPotionDrops ||
               CardRewardPickCount != 1 ||
               UnlimitedShopCardRemoval ||
               AutoRefillShop ||
               UnlimitedCardUpgrades;
    }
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

