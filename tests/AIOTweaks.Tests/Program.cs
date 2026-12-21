using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using AIOTweaks.Core;
using AIOTweaks.Core.Config;

var jsonOptions = new JsonSerializerOptions
{
    WriteIndented = true,
    PropertyNameCaseInsensitive = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true
};

int passed = 0;
int failed = 0;

void Run(string name, Action test)
{
    try
    {
        test();
        passed++;
        Console.WriteLine($"[PASS] {name}");
    }
    catch (Exception ex)
    {
        failed++;
        Console.Error.WriteLine($"[FAIL] {name}: {ex.Message}");
    }
}

void AssertEqual<T>(T expected, T actual, string? msg = null)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
    {
        throw new Exception($"{msg ?? "Assertion failed"}: expected '{expected}', got '{actual}'");
    }
}

void AssertTrue(bool condition, string msg)
{
    if (!condition)
    {
        throw new Exception(msg);
    }
}

Run("ModConfig: editing consoleHotkey is not overwritten by legacy toggleOverlayKey", () =>
{
    string json = """
    {
      "general": {
        "consoleHotkey": "F2",
        "toggleOverlayKey": "F1"
      }
    }
    """;
    var cfg = JsonSerializer.Deserialize<ModConfig>(json, jsonOptions)!;
    AssertEqual("F2", cfg.General.ConsoleHotkey);

    string resaved = JsonSerializer.Serialize(cfg, jsonOptions);
    AssertTrue(!resaved.Contains("toggleOverlayKey"), "Saved config should omit legacy toggleOverlayKey");
});

Run("ModConfig: editing consoleHotkey back to default F1 is not overwritten by old toggleOverlayKey", () =>
{
    string json = """
    {
      "general": {
        "consoleHotkey": "F1",
        "toggleOverlayKey": "F9"
      }
    }
    """;
    var cfg = JsonSerializer.Deserialize<ModConfig>(json, jsonOptions)!;
    AssertEqual("F1", cfg.General.ConsoleHotkey);
});

Run("ModConfig: legacy file with only toggleOverlayKey migrates into ConsoleHotkey", () =>
{
    string json = """
    {
      "general": {
        "toggleOverlayKey": "F6"
      }
    }
    """;
    var cfg = JsonSerializer.Deserialize<ModConfig>(json, jsonOptions)!;
    AssertEqual("F6", cfg.General.ConsoleHotkey);
});

Run("ModConfig: ignores removed legacy keys without error and clamps MapRoomCount", () =>
{
    string json = """
    {
      "general": { "enabled": true, "debugLogging": true },
      "preRunTweaks": { "mapRoomCount": 999 },
      "combatSandbox": { "maxHandSizeOverride": 12 },
      "ui": { "overlayScale": 1.5, "overlayOpacity": 0.8, "enableAudioCues": false }
    }
    """;
    var cfg = JsonSerializer.Deserialize<ModConfig>(json, jsonOptions)!;
    AssertEqual(50, cfg.PreRunTweaks.MapRoomCount);
    cfg.PreRunTweaks.MapRoomCount = 3;
    AssertEqual(15, cfg.PreRunTweaks.MapRoomCount);
});

Run("ModMath: CalculateTreasureRows vanilla 15 floors uses row 8", () =>
{
    var rows = ModMath.CalculateTreasureRows(15, 1.0f);
    AssertEqual(1, rows.Count);
    AssertEqual(8, rows[0]);
});

Run("ModMath: CalculateTreasureRows zero multiplier returns empty and large maps stay in bounds", () =>
{
    AssertEqual(0, ModMath.CalculateTreasureRows(15, 0.0f).Count);
    AssertEqual(0, ModMath.CalculateTreasureRows(3, 1.0f).Count);

    var large = ModMath.CalculateTreasureRows(50, 5.0f);
    AssertTrue(large.Count > 1, "Expected multiple treasure rows on 50-floor 5x map");
    for (int i = 0; i < large.Count; i++)
    {
        AssertTrue(large[i] >= 2 && large[i] <= 48, $"Row {large[i]} out of [2, 48]");
        if (i > 0) AssertTrue(large[i] > large[i - 1], "Treasure rows must be strictly increasing");
    }
});

Run("ModMath: ComputeEndlessMultiplier scales per loop and respects bounds", () =>
{
    AssertEqual(1.0f, ModMath.ComputeEndlessMultiplier(1.0f, false, 2.0f, 5, 0.01f));
    AssertEqual(1.0f, ModMath.ComputeEndlessMultiplier(1.0f, true, 2.0f, 0, 0.01f));
    AssertEqual(8.0f, ModMath.ComputeEndlessMultiplier(1.0f, true, 2.0f, 3, 0.01f));
    AssertEqual(0.01f, ModMath.ComputeEndlessMultiplier(0.0f, true, 2.0f, 2, 0.01f));
});

Run("ModMath: ComputeOneHitKillDamage kills high-HP Endless enemies", () =>
{
    AssertEqual(0, ModMath.ComputeOneHitKillDamage(0, 500));
    AssertEqual(99999, ModMath.ComputeOneHitKillDamage(6, 50));
    AssertEqual(250000, ModMath.ComputeOneHitKillDamage(6, 250000));
    AssertEqual(500000, ModMath.ComputeOneHitKillDamage(500000, 250000));
});

Run("ModMath: ComputeGoldDrop and ComputeShopPrice", () =>
{
    AssertEqual(50, ModMath.ComputeGoldDrop(25, 2.0f));
    AssertEqual(777, ModMath.ComputeGoldDrop(25, 2.0f, forcedAmount: 777));
    AssertEqual(1, ModMath.ComputeShopPrice(5, 0.05f));
    AssertEqual(50, ModMath.ComputeShopPrice(100, 0.5f));
});

Run("TextFormatting: FormatBbCodeForGodot maps colors, strips anim tags, sizes img", () =>
{
    string input = " [jitter][gold]Deal 6[/gold][/jitter] [img]res://icon.png[/img] ";
    string formatted = TextFormatting.FormatBbCodeForGodot(input);
    AssertEqual("[color=#EFC851]Deal 6[/color] [img=18x18]res://icon.png[/img]", formatted);
});

Run("TextFormatting: CleanBbCode converts icons and removes tags", () =>
{
    string input = "[gold]Gain[/gold] [img=18x18]res://energy_icon.png[/img] and [img]res://star_icon.png[/img]\n\n\nEnd";
    string cleaned = TextFormatting.CleanBbCode(input);
    AssertEqual("Gain Energy and Stars\n\nEnd", cleaned);
});

Run("TextFormatting: ResolveDynamicVariables handles plurals, icons, and vars", () =>
{
    var vars = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
    {
        ["Damage"] = 12,
        ["Cards"] = 1,
        ["Energy"] = 2
    };
    string input = "Deal {Damage:diff()} damage, draw {Cards} {Cards:plural:card|cards}, gain {Energy:energyIcons()}.";
    string resolved = TextFormatting.ResolveDynamicVariables(input, vars);
    AssertEqual("Deal 12 damage, draw 1 card, gain 2 [img=18x18]res://images/packed/sprite_fonts/colorless_energy_icon.png[/img].", resolved);
});

Run("PreRunTweaksConfig: default is non-custom and every tweak flips IsCustomRun", () =>
{
    var defaults = new PreRunTweaksConfig();
    AssertTrue(!defaults.IsMapTweakModified(), "Defaults should not mark map tweaks modified");
    AssertTrue(!defaults.IsCustomRun(), "Defaults should not mark run as custom");

    var mutations = new Action<PreRunTweaksConfig>[]
    {
        c => c.CustomSeed = "SEED123",
        c => c.MapRoomCount = 20,
        c => c.FreeMapNavigation = true,
        c => c.EndlessMode.Enabled = true,
        c => c.MapNodeDistribution.EliteWeightMultiplier = 2.0f,
        c => c.MapNodeDistribution.ShopWeightMultiplier = 0.5f,
        c => c.MapNodeDistribution.EventWeightMultiplier = 1.5f,
        c => c.MapNodeDistribution.RestSiteWeightMultiplier = 1.5f,
        c => c.MapNodeDistribution.CombatWeightMultiplier = 1.5f,
        c => c.MapNodeDistribution.TreasureRoomMultiplier = 2.0f,
        c => c.GoldRewardMultiplier = 1.5f,
        c => c.ShopDiscountMultiplier = 0.5f,
        c => c.CardRewardCount = 5,
        c => c.StartingGoldBonus = 100,
        c => c.StartingMaxHpBonus = 10,
        c => c.PlayerDamageMultiplier = 2.0f,
        c => c.PlayerDefendMultiplier = 2.0f,
        c => c.MaxEnergy = 4,
        c => c.EnemyHealthMultiplier = 2.0f,
        c => c.EnemyDamageMultiplier = 2.0f,
        c => c.EnemyDefendMultiplier = 2.0f,
        c => c.PotionSlots = 5,
        c => c.AllowMultipleRelics = true,
        c => c.OrbValueMultiplier = 2.0f,
        c => c.BonusOrbPassiveTriggers = 1,
        c => c.SummonAmountMultiplier = 2.0f,
        c => c.BonusCardPlayCount = 1,
        c => c.BonusXValue = 2,
        c => c.RestSiteHealMultiplier = 1.5f,
        c => c.CardUpgradeChanceMultiplier = 2.0f,
        c => c.GuaranteedPotionDrops = true,
        c => c.CardRewardPickCount = 2,
        c => c.UnlimitedShopCardRemoval = true,
        c => c.AutoRefillShop = true,
        c => c.UnlimitedCardUpgrades = true
    };

    for (int i = 0; i < mutations.Length; i++)
    {
        var cfg = new PreRunTweaksConfig();
        mutations[i](cfg);
        AssertTrue(cfg.IsCustomRun(), $"Mutation #{i} should mark run as custom");
    }

    var speedOnly = new PreRunTweaksConfig { GameSpeedMultiplier = 2.5f };
    AssertTrue(!speedOnly.IsCustomRun(), "GameSpeedMultiplier is QoL and should not mark run as custom");
});

Run("PreRunTweaksConfig: Clone deep-copies all fields without sharing nested objects", () =>
{
    var original = new PreRunTweaksConfig
    {
        CustomSeed = "ABC",
        BypassTutorialAndDiscoveryLocks = false,
        GoldRewardMultiplier = 2.5f,
        ShopDiscountMultiplier = 0.5f,
        CardRewardCount = 5,
        StartingGoldBonus = 150,
        StartingMaxHpBonus = 20,
        ForceNeowBonus = false,
        MapRoomCount = 30,
        PlayerDamageMultiplier = 1.5f,
        PlayerDefendMultiplier = 1.25f,
        MaxEnergy = 4,
        EnemyHealthMultiplier = 3.0f,
        EnemyDamageMultiplier = 2.0f,
        EnemyDefendMultiplier = 1.5f,
        AllowMultipleRelics = true,
        PotionSlots = 5,
        FreeMapNavigation = true,
        OrbValueMultiplier = 2.5f,
        BonusOrbPassiveTriggers = 2,
        SummonAmountMultiplier = 1.75f,
        BonusCardPlayCount = 1,
        BonusXValue = 3,
        RestSiteHealMultiplier = 2.0f,
        CardUpgradeChanceMultiplier = 3.0f,
        GuaranteedPotionDrops = true,
        CardRewardPickCount = 3,
        UnlimitedShopCardRemoval = true,
        AutoRefillShop = true,
        UnlimitedCardUpgrades = true,
        GameSpeedMultiplier = 2.25f,
        EndlessMode = new EndlessModeConfig { Enabled = true, EnemyScalingMultiplier = 2.5f },
        MapNodeDistribution = new MapNodeDistributionConfig
        {
            EliteWeightMultiplier = 2.0f,
            ShopWeightMultiplier = 1.5f,
            EventWeightMultiplier = 0.5f,
            RestSiteWeightMultiplier = 1.2f,
            CombatWeightMultiplier = 0.8f,
            TreasureRoomMultiplier = 3.0f
        }
    };

    var clone = original.Clone();
    AssertEqual("ABC", clone.CustomSeed);
    AssertEqual(false, clone.BypassTutorialAndDiscoveryLocks);
    AssertEqual(2.5f, clone.GoldRewardMultiplier);
    AssertEqual(0.5f, clone.ShopDiscountMultiplier);
    AssertEqual(5, clone.CardRewardCount);
    AssertEqual(150, clone.StartingGoldBonus);
    AssertEqual(20, clone.StartingMaxHpBonus);
    AssertEqual(false, clone.ForceNeowBonus);
    AssertEqual(30, clone.MapRoomCount);
    AssertEqual(1.5f, clone.PlayerDamageMultiplier);
    AssertEqual(1.25f, clone.PlayerDefendMultiplier);
    AssertEqual(4, clone.MaxEnergy);
    AssertEqual(3.0f, clone.EnemyHealthMultiplier);
    AssertEqual(2.0f, clone.EnemyDamageMultiplier);
    AssertEqual(1.5f, clone.EnemyDefendMultiplier);
    AssertEqual(true, clone.AllowMultipleRelics);
    AssertEqual(5, clone.PotionSlots);
    AssertEqual(true, clone.FreeMapNavigation);
    AssertEqual(2.5f, clone.OrbValueMultiplier);
    AssertEqual(2, clone.BonusOrbPassiveTriggers);
    AssertEqual(1.75f, clone.SummonAmountMultiplier);
    AssertEqual(1, clone.BonusCardPlayCount);
    AssertEqual(3, clone.BonusXValue);
    AssertEqual(2.0f, clone.RestSiteHealMultiplier);
    AssertEqual(3.0f, clone.CardUpgradeChanceMultiplier);
    AssertEqual(true, clone.GuaranteedPotionDrops);
    AssertEqual(3, clone.CardRewardPickCount);
    AssertEqual(true, clone.UnlimitedShopCardRemoval);
    AssertEqual(true, clone.AutoRefillShop);
    AssertEqual(true, clone.UnlimitedCardUpgrades);
    AssertEqual(2.25f, clone.GameSpeedMultiplier);
    AssertEqual(true, clone.EndlessMode.Enabled);
    AssertEqual(2.5f, clone.EndlessMode.EnemyScalingMultiplier);
    AssertEqual(2.0f, clone.MapNodeDistribution.EliteWeightMultiplier);
    AssertEqual(3.0f, clone.MapNodeDistribution.TreasureRoomMultiplier);

    clone.EndlessMode.Enabled = false;
    clone.MapNodeDistribution.TreasureRoomMultiplier = 1.0f;
    AssertEqual(true, original.EndlessMode.Enabled);
    AssertEqual(3.0f, original.MapNodeDistribution.TreasureRoomMultiplier);
});

Run("PreRunTweaksConfig: clamps CardRewardPickCount (1..5) and GameSpeedMultiplier (0.5..4.0)", () =>
{
    var cfg = new PreRunTweaksConfig();
    AssertEqual(1, cfg.CardRewardPickCount);
    AssertEqual(1.0f, cfg.GameSpeedMultiplier);

    cfg.CardRewardPickCount = 0;
    AssertEqual(1, cfg.CardRewardPickCount);
    cfg.CardRewardPickCount = 99;
    AssertEqual(5, cfg.CardRewardPickCount);

    cfg.GameSpeedMultiplier = 0.1f;
    AssertEqual(0.5f, cfg.GameSpeedMultiplier);
    cfg.GameSpeedMultiplier = 10.0f;
    AssertEqual(4.0f, cfg.GameSpeedMultiplier);
});

Run("GeneralConfig & CombatSandboxConfig: new defaults, JSON roundtrip, and CombatSandbox.Clone", () =>
{
    var cfg = new ModConfig();
    AssertEqual("", cfg.General.QuickInfiniteEnergyKey);
    AssertEqual("", cfg.General.QuickOneHitKillKey);
    AssertEqual("", cfg.General.QuickFreeMapNavKey);
    AssertEqual("", cfg.General.QuickEndTurnKey);
    AssertEqual("", cfg.General.QuickGameSpeedKey);

    AssertEqual(false, cfg.CombatSandbox.InfiniteStars);
    AssertEqual(false, cfg.CombatSandbox.KeepBlockBetweenTurns);
    AssertEqual(false, cfg.CombatSandbox.NoEtherealExhaust);
    AssertEqual(false, cfg.CombatSandbox.NoCardAfflictions);

    cfg.General.QuickGameSpeedKey = "F8";
    cfg.CombatSandbox.InfiniteStars = true;
    cfg.CombatSandbox.KeepBlockBetweenTurns = true;
    cfg.CombatSandbox.NoEtherealExhaust = true;
    cfg.CombatSandbox.NoCardAfflictions = true;

    string json = JsonSerializer.Serialize(cfg, jsonOptions);
    var roundTripped = JsonSerializer.Deserialize<ModConfig>(json, jsonOptions)!;
    AssertEqual("F8", roundTripped.General.QuickGameSpeedKey);
    AssertEqual(true, roundTripped.CombatSandbox.InfiniteStars);
    AssertEqual(true, roundTripped.CombatSandbox.KeepBlockBetweenTurns);
    AssertEqual(true, roundTripped.CombatSandbox.NoEtherealExhaust);
    AssertEqual(true, roundTripped.CombatSandbox.NoCardAfflictions);

    var sandboxClone = cfg.CombatSandbox.Clone();
    sandboxClone.InfiniteStars = false;
    AssertEqual(true, cfg.CombatSandbox.InfiniteStars);
});

Run("ModMath: decimal scaling and upgrade odds scaling", () =>
{
    AssertEqual(8m, ModMath.ScaleDecimal(8m, 1.0f));
    AssertEqual(16m, ModMath.ScaleDecimal(8m, 2.0f));
    AssertEqual(0m, ModMath.ScaleDecimal(8m, -1.0f));

    AssertEqual(10m, ModMath.ScaleDecimal(10m, 1.0f));
    AssertEqual(15m, ModMath.ScaleDecimal(10m, 1.5f));
    AssertEqual(0m, ModMath.ScaleDecimal(10m, 0.0f));

    AssertEqual(24m, ModMath.ScaleDecimal(24m, 1.0f));
    AssertEqual(36m, ModMath.ScaleDecimal(24m, 1.5f));
    AssertEqual(0m, ModMath.ScaleDecimal(24m, 0.0f));

    AssertEqual(0.25m, ModMath.ComputeCardUpgradeOdds(0.25m, 1.0f));
    AssertEqual(0.50m, ModMath.ComputeCardUpgradeOdds(0.25m, 2.0f));
    AssertEqual(1.0m, ModMath.ComputeCardUpgradeOdds(0.25m, 10.0f));
    AssertEqual(0.0m, ModMath.ComputeCardUpgradeOdds(0.50m, 0.0f));
});

Run("ConsoleHelper: FilterLogEntries and AlwaysVisible entries", () =>
{
    var entries = new[]
    {
        new ConsoleHelper.ConsoleLogEntry("[color=white]Loaded config[/color]", "Loaded config", false),
        new ConsoleHelper.ConsoleLogEntry("[color=yellow]Warn: missing relic[/color]", "Warn: missing relic", true),
        new ConsoleHelper.ConsoleLogEntry("[color=red]Error: failed patch[/color]", "Error: failed patch", true),
        new ConsoleHelper.ConsoleLogEntry("[color=cyan][System][/color]", "[System]", false, AlwaysVisible: true)
    };

    var allRelic = System.Linq.Enumerable.ToList(ConsoleHelper.FilterLogEntries(entries, false, "RELIC"));
    AssertEqual(2, allRelic.Count);
    AssertEqual("Warn: missing relic", allRelic[0].PlainText);
    AssertEqual("[System]", allRelic[1].PlainText);

    var warnOnly = System.Linq.Enumerable.ToList(ConsoleHelper.FilterLogEntries(entries, true, null));
    AssertEqual(3, warnOnly.Count);

    var warnSearch = System.Linq.Enumerable.ToList(ConsoleHelper.FilterLogEntries(entries, true, "patch"));
    AssertEqual(2, warnSearch.Count);
    AssertEqual("Error: failed patch", warnSearch[0].PlainText);
    AssertEqual("[System]", warnSearch[1].PlainText);
});

Run("ConsoleHelper: EscapeBbCode and CreateColoredEntries escape brackets and split multi-line logs", () =>
{
    AssertEqual("[lb]AIOTweaks] [lb]WARN] test", ConsoleHelper.EscapeBbCode("[AIOTweaks] [WARN] test"));
    AssertEqual("", ConsoleHelper.EscapeBbCode(null));

    var colored = System.Linq.Enumerable.ToList(
        ConsoleHelper.CreateColoredEntries("line1 [tag]\r\nline2 [other]", "yellow", true));
    AssertEqual(2, colored.Count);
    AssertEqual("[color=yellow]line1 [lb]tag][/color]", colored[0].Bbcode);
    AssertEqual("line1 [tag]", colored[0].PlainText);
    AssertEqual(true, colored[0].IsWarnOrError);
    AssertEqual("[color=yellow]line2 [lb]other][/color]", colored[1].Bbcode);
    AssertEqual("line2 [other]", colored[1].PlainText);
    AssertEqual(true, colored[1].IsWarnOrError);
});

Run("ModConfig: applying preset tweaks and sandbox never affects hotkeys", () =>
{
    var modConfig = new ModConfig();
    modConfig.General.ConsoleHotkey = "F9";
    modConfig.General.GuiOverlayHotkey = "F4";
    modConfig.General.QuickGodModeKey = "F6";

    var presetTweaks = new PreRunTweaksConfig
    {
        EndlessMode = new EndlessModeConfig { Enabled = true, EnemyScalingMultiplier = 1.5f },
        FreeMapNavigation = true,
        MapRoomCount = 22
    };
    var presetSandbox = new CombatSandboxConfig
    {
        GodMode = true,
        InfiniteEnergy = true
    };

    modConfig.PreRunTweaks = presetTweaks.Clone();
    modConfig.CombatSandbox = presetSandbox.Clone();

    AssertEqual("F9", modConfig.General.ConsoleHotkey);
    AssertEqual("F4", modConfig.General.GuiOverlayHotkey);
    AssertEqual("F6", modConfig.General.QuickGodModeKey);
    AssertEqual(true, modConfig.CombatSandbox.GodMode);
});

Run("PresetStore: save, list, clone get, overwrite, delete, and corrupt-JSON refusal", () =>
{
    string tempDir = Path.Combine(Path.GetTempPath(), $"aiotweaks_test_{Guid.NewGuid():N}");
    Directory.CreateDirectory(tempDir);
    try
    {
        string presetsPath = Path.Combine(tempDir, "presets.json");
        var preRun1 = new PreRunTweaksConfig { MapRoomCount = 24, GoldRewardMultiplier = 1.75f };
        var sandbox1 = new CombatSandboxConfig { GodMode = true, BonusDrawPerTurn = 2 };

        AssertEqual(true, PresetStore.Save(presetsPath, "beta", preRun1, sandbox1));
        AssertEqual(true, PresetStore.Save(presetsPath, "Alpha", new PreRunTweaksConfig { MaxEnergy = 5 }, new CombatSandboxConfig()));

        var names = PresetStore.List(presetsPath);
        AssertEqual(2, names.Count);
        AssertEqual("Alpha", names[0]);
        AssertEqual("beta", names[1]);

        AssertEqual(true, PresetStore.Exists(presetsPath, "BETA"));
        var loaded = PresetStore.Get(presetsPath, "BETA");
        AssertTrue(loaded != null, "Expected preset 'BETA' to exist");
        AssertEqual(24, loaded!.PreRunTweaks.MapRoomCount);
        AssertEqual(true, loaded.CombatSandbox.GodMode);

        // Verify returned preset is a deep clone
        loaded.PreRunTweaks.MapRoomCount = 99;
        var loadedAgain = PresetStore.Get(presetsPath, "beta");
        AssertEqual(24, loadedAgain!.PreRunTweaks.MapRoomCount);

        // Case-insensitive overwrite
        AssertEqual(true, PresetStore.Save(presetsPath, "BETA", new PreRunTweaksConfig { MapRoomCount = 18 }, new CombatSandboxConfig { InfiniteEnergy = true }));
        var overwritten = PresetStore.Get(presetsPath, "beta");
        AssertEqual(18, overwritten!.PreRunTweaks.MapRoomCount);
        AssertEqual(true, overwritten.CombatSandbox.InfiniteEnergy);

        // Delete
        AssertEqual(true, PresetStore.Delete(presetsPath, "Alpha"));
        AssertEqual(false, PresetStore.Exists(presetsPath, "Alpha"));
        AssertEqual(1, PresetStore.List(presetsPath).Count);

        // Corrupt JSON refusal must preserve original bytes
        const string corruptPayload = "{ bad json";
        File.WriteAllText(presetsPath, corruptPayload);
        string? errMsg = null;
        AssertEqual(false, PresetStore.Save(presetsPath, "Gamma", new PreRunTweaksConfig(), new CombatSandboxConfig(), (m, _) => errMsg = m));
        AssertTrue(errMsg != null, "Expected error callback on corrupt JSON save");
        AssertEqual(false, PresetStore.Delete(presetsPath, "beta"));
        AssertEqual(corruptPayload, File.ReadAllText(presetsPath));
    }
    finally
    {
        if (Directory.Exists(tempDir))
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
});

Run("TextFormatting: PascalCase and snake_case identifier formatting", () =>
{
    AssertEqual("IRONCLAD", TextFormatting.ConvertPascalToScreamingSnake("Ironclad"));
    AssertEqual("STRIKE_RED", TextFormatting.ConvertPascalToScreamingSnake("StrikeRed"));
    AssertEqual("ALREADY_SNAKE", TextFormatting.ConvertPascalToScreamingSnake("ALREADY_SNAKE"));
    AssertEqual("", TextFormatting.ConvertPascalToScreamingSnake("  "));

    AssertEqual("Strike Red", TextFormatting.FormatPascalOrSnakeToWords("StrikeRed"));
    AssertEqual("Gremlin Nob", TextFormatting.FormatPascalOrSnakeToWords("GREMLIN_NOB"));
    AssertEqual("", TextFormatting.FormatPascalOrSnakeToWords(""));
});

Run("PreRunTweaksConfig: resetting all modified fields restores IsCustomRun == false", () =>
{
    var t = new PreRunTweaksConfig
    {
        CustomSeed = "ABC123",
        GoldRewardMultiplier = 2.0f,
        ShopDiscountMultiplier = 0.5f,
        CardRewardCount = 5,
        StartingGoldBonus = 100,
        StartingMaxHpBonus = 20,
        MapRoomCount = 25,
        PlayerDamageMultiplier = 2.0f,
        PlayerDefendMultiplier = 2.0f,
        MaxEnergy = 5,
        EnemyHealthMultiplier = 2.0f,
        EnemyDamageMultiplier = 2.0f,
        EnemyDefendMultiplier = 2.0f,
        AllowMultipleRelics = true,
        PotionSlots = 5,
        FreeMapNavigation = true,
        OrbValueMultiplier = 2.0f,
        BonusOrbPassiveTriggers = 2,
        SummonAmountMultiplier = 2.0f,
        BonusCardPlayCount = 1,
        BonusXValue = 1,
        RestSiteHealMultiplier = 2.0f,
        CardUpgradeChanceMultiplier = 2.0f,
        GuaranteedPotionDrops = true,
        CardRewardPickCount = 3,
        UnlimitedShopCardRemoval = true,
        AutoRefillShop = true,
        UnlimitedCardUpgrades = true,
        EndlessMode = new EndlessModeConfig { Enabled = true, EnemyScalingMultiplier = 3.0f },
        MapNodeDistribution = new MapNodeDistributionConfig
        {
            EliteWeightMultiplier = 2.0f,
            ShopWeightMultiplier = 2.0f,
            EventWeightMultiplier = 2.0f,
            RestSiteWeightMultiplier = 2.0f,
            CombatWeightMultiplier = 2.0f,
            TreasureRoomMultiplier = 2.0f
        }
    };
    AssertEqual(true, t.IsCustomRun());

    // Reset all fields to defaults
    t.CustomSeed = "";
    t.GoldRewardMultiplier = 1.0f;
    t.ShopDiscountMultiplier = 1.0f;
    t.CardRewardCount = 3;
    t.StartingGoldBonus = 0;
    t.StartingMaxHpBonus = 0;
    t.MapRoomCount = 15;
    t.PlayerDamageMultiplier = 1.0f;
    t.PlayerDefendMultiplier = 1.0f;
    t.MaxEnergy = 3;
    t.EnemyHealthMultiplier = 1.0f;
    t.EnemyDamageMultiplier = 1.0f;
    t.EnemyDefendMultiplier = 1.0f;
    t.AllowMultipleRelics = false;
    t.PotionSlots = 3;
    t.FreeMapNavigation = false;
    t.OrbValueMultiplier = 1.0f;
    t.BonusOrbPassiveTriggers = 0;
    t.SummonAmountMultiplier = 1.0f;
    t.BonusCardPlayCount = 0;
    t.BonusXValue = 0;
    t.RestSiteHealMultiplier = 1.0f;
    t.CardUpgradeChanceMultiplier = 1.0f;
    t.GuaranteedPotionDrops = false;
    t.CardRewardPickCount = 1;
    t.UnlimitedShopCardRemoval = false;
    t.AutoRefillShop = false;
    t.UnlimitedCardUpgrades = false;
    t.EndlessMode.Enabled = false;
    t.EndlessMode.EnemyScalingMultiplier = 2.0f;
    t.MapNodeDistribution.EliteWeightMultiplier = 1.0f;
    t.MapNodeDistribution.ShopWeightMultiplier = 1.0f;
    t.MapNodeDistribution.EventWeightMultiplier = 1.0f;
    t.MapNodeDistribution.RestSiteWeightMultiplier = 1.0f;
    t.MapNodeDistribution.CombatWeightMultiplier = 1.0f;
    t.MapNodeDistribution.TreasureRoomMultiplier = 1.0f;

    AssertEqual(false, t.IsCustomRun());
    AssertEqual(false, t.IsMapTweakModified());
});

Run("PresetStore: handles duplicate-cased JSON keys and updates key casing on overwrite", () =>
{
    string tempDir = Path.Combine(Path.GetTempPath(), $"aiotweaks_case_test_{Guid.NewGuid():N}");
    Directory.CreateDirectory(tempDir);
    try
    {
        string presetsPath = Path.Combine(tempDir, "presets.json");
        File.WriteAllText(presetsPath, "{\"Farm\":{\"name\":\"Farm\",\"preRunTweaks\":{\"goldRewardMultiplier\":2.0}},\"farm\":{\"name\":\"farm\",\"preRunTweaks\":{\"goldRewardMultiplier\":3.0}}}");

        var names = PresetStore.List(presetsPath);
        AssertEqual(1, names.Count);

        AssertEqual(true, PresetStore.Save(presetsPath, "FARM", new PreRunTweaksConfig { GoldRewardMultiplier = 4.0f }, new CombatSandboxConfig()));
        var updatedNames = PresetStore.List(presetsPath);
        AssertEqual(1, updatedNames.Count);
        AssertEqual("FARM", updatedNames[0]);
        var loaded = PresetStore.Get(presetsPath, "farm");
        AssertTrue(loaded != null, "Expected case-insensitive lookup to find 'FARM'");
        AssertEqual(4.0f, loaded!.PreRunTweaks.GoldRewardMultiplier);
    }
    finally
    {
        if (Directory.Exists(tempDir))
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
});

Run("CardCostOverrideEntry: JSON roundtrip preserves deckIndex, cardType, and cost", () =>
{
    var list = new List<CardCostOverrideEntry>
    {
        new() { DeckIndex = 3, CardType = "StrikeRed", Cost = 0 },
        new() { DeckIndex = 7, CardType = "Bash", Cost = 5 }
    };
    string json = JsonSerializer.Serialize(list, jsonOptions);
    var roundTripped = JsonSerializer.Deserialize<List<CardCostOverrideEntry>>(json, jsonOptions)!;
    AssertEqual(2, roundTripped.Count);
    AssertEqual(3, roundTripped[0].DeckIndex);
    AssertEqual("StrikeRed", roundTripped[0].CardType);
    AssertEqual(0, roundTripped[0].Cost);
    AssertEqual(7, roundTripped[1].DeckIndex);
    AssertEqual("Bash", roundTripped[1].CardType);
    AssertEqual(5, roundTripped[1].Cost);
});

Run("ConsoleHelper: GetSuggestions and ApplySuggestion handle commands, multi-args, and exact matches", () =>
{
    var cmds = new[] { "relic", "rmrelic", "god", "enchant", "attr" };
    IEnumerable<string> ArgProvider(string cmd, int argIndex) => (cmd.ToLowerInvariant(), argIndex) switch
    {
        ("relic", 0) => new[] { "Akabeko", "Vajra", "Anchor", "BagOfPrep" },
        ("enchant", 0) => new[] { "Strike", "Bash" },
        ("enchant", 1) => new[] { "Sharp", "Nimble", "Adroit" },
        ("attr", 2) => new[] { "add", "remove", "toggle" },
        _ => Array.Empty<string>()
    };

    var empty = ConsoleHelper.GetSuggestions("   ", cmds, ArgProvider);
    AssertEqual(0, empty.Matches.Count);

    var cmdPartial = ConsoleHelper.GetSuggestions("rel", cmds, ArgProvider);
    AssertEqual(true, cmdPartial.IsCommand);
    AssertEqual("relic", cmdPartial.Matches[0]);
    AssertEqual("rmrelic", cmdPartial.Matches[1]);
    AssertEqual("relic ", ConsoleHelper.ApplySuggestion(cmdPartial, cmdPartial.Matches[0]));

    var cmdExact = ConsoleHelper.GetSuggestions("god", cmds, ArgProvider);
    AssertEqual(0, cmdExact.Matches.Count);

    var arg0Empty = ConsoleHelper.GetSuggestions("relic ", cmds, ArgProvider);
    AssertEqual(false, arg0Empty.IsCommand);
    AssertEqual(4, arg0Empty.Matches.Count);
    AssertEqual("Akabeko", arg0Empty.Matches[0]);
    AssertEqual("relic Vajra", ConsoleHelper.ApplySuggestion(arg0Empty, "Vajra"));

    var arg0Sub = ConsoleHelper.GetSuggestions("relic prep", cmds, ArgProvider);
    AssertEqual(1, arg0Sub.Matches.Count);
    AssertEqual("BagOfPrep", arg0Sub.Matches[0]);

    var arg1 = ConsoleHelper.GetSuggestions("enchant Strike s", cmds, ArgProvider);
    AssertEqual("enchant Strike ", arg1.Prefix);
    AssertEqual(1, arg1.Matches.Count);
    AssertEqual("Sharp", arg1.Matches[0]);
    AssertEqual("enchant Strike Sharp", ConsoleHelper.ApplySuggestion(arg1, arg1.Matches[0]));

    var arg2 = ConsoleHelper.GetSuggestions("attr Strike Exhaust r", cmds, ArgProvider);
    AssertEqual(1, arg2.Matches.Count);
    AssertEqual("attr Strike Exhaust remove", ConsoleHelper.ApplySuggestion(arg2, arg2.Matches[0]));
});

Run("ModMath: ComputeEffectiveMaxUpgradeLevel respects un-upgradable cards, bypass, tweak, and overleveled titles", () =>
{
    AssertEqual(0, ModMath.ComputeEffectiveMaxUpgradeLevel(0, 0, bypassActive: true, unlimitedTweak: true));
    AssertEqual(-1, ModMath.ComputeEffectiveMaxUpgradeLevel(-1, 0, bypassActive: true, unlimitedTweak: true));
    AssertEqual(1, ModMath.ComputeEffectiveMaxUpgradeLevel(1, 0, bypassActive: false, unlimitedTweak: false));
    AssertEqual(ModMath.UnlimitedMaxUpgradeLevel, ModMath.ComputeEffectiveMaxUpgradeLevel(1, 0, bypassActive: true, unlimitedTweak: false));
    AssertEqual(ModMath.UnlimitedMaxUpgradeLevel, ModMath.ComputeEffectiveMaxUpgradeLevel(1, 0, bypassActive: false, unlimitedTweak: true));
    AssertEqual(3, ModMath.ComputeEffectiveMaxUpgradeLevel(1, 3, bypassActive: false, unlimitedTweak: false));
});

Run("ModMath: ComputeCountdownRawValue inverts remaining uses against base total", () =>
{
    AssertEqual(0, ModMath.ComputeCountdownRawValue(3, 3));
    AssertEqual(3, ModMath.ComputeCountdownRawValue(3, 0));
    AssertEqual(-2, ModMath.ComputeCountdownRawValue(3, 5));
    AssertEqual(3, ModMath.ComputeCountdownRawValue(5, 2));
    AssertEqual(3, ModMath.ComputeCountdownRawValue(3, -4));
});

Run("PresetStore: UpdateFavoritesOnly updates only Favorites and refuses corrupt JSON", () =>
{
    string tempDir = Path.Combine(Path.GetTempPath(), $"aiotweaks_fav_test_{Guid.NewGuid():N}");
    Directory.CreateDirectory(tempDir);
    try
    {
        string presetsPath = Path.Combine(tempDir, "presets.json");
        var initialTweaks = new PreRunTweaksConfig { MapRoomCount = 24, GoldRewardMultiplier = 1.75f, CustomSeed = "KEEPME" };
        var initialSandbox = new CombatSandboxConfig { GodMode = true, BonusDrawPerTurn = 2 };
        var initialFavs = new FavoritesConfig
        {
            Cards = new List<string> { "StrikeRed" },
            Relics = new List<string> { "Vajra" }
        };

        AssertEqual(true, PresetStore.Save(presetsPath, "MyPreset", initialTweaks, initialSandbox, null, initialFavs));

        // Mutate in-memory tweaks/sandbox to verify UpdateFavoritesOnly ignores them and only persists Favorites
        initialTweaks.MapRoomCount = 40;
        initialTweaks.GoldRewardMultiplier = 9.0f;
        initialSandbox.GodMode = false;
        initialSandbox.InfiniteEnergy = true;

        var updatedFavs = new FavoritesConfig
        {
            Cards = new List<string> { "Bash", "PommelStrike" },
            Potions = new List<string> { "FirePotion" },
            Statuses = new List<string> { "VulnerablePower" }
        };

        AssertEqual(true, PresetStore.UpdateFavoritesOnly(presetsPath, "mypreset", updatedFavs));

        // Mutate updatedFavs after call to verify deep clone was persisted
        updatedFavs.Cards.Add("ShouldNotAppear");

        var loaded = PresetStore.Get(presetsPath, "MyPreset");
        AssertTrue(loaded != null, "Expected preset 'MyPreset' to exist");
        AssertEqual(24, loaded!.PreRunTweaks.MapRoomCount);
        AssertEqual(1.75f, loaded.PreRunTweaks.GoldRewardMultiplier);
        AssertEqual("KEEPME", loaded.PreRunTweaks.CustomSeed);
        AssertEqual(true, loaded.CombatSandbox.GodMode);
        AssertEqual(2, loaded.CombatSandbox.BonusDrawPerTurn);
        AssertEqual(false, loaded.CombatSandbox.InfiniteEnergy);

        AssertEqual(2, loaded.Favorites.Cards.Count);
        AssertTrue(loaded.Favorites.Contains("cards", "Bash"), "Expected Bash in updated favorites");
        AssertTrue(loaded.Favorites.Contains("cards", "PommelStrike"), "Expected PommelStrike in updated favorites");
        AssertTrue(!loaded.Favorites.Contains("cards", "StrikeRed"), "Old card favorite should be replaced");
        AssertEqual(0, loaded.Favorites.Relics.Count);
        AssertTrue(loaded.Favorites.Contains("potions", "FirePotion"), "Expected FirePotion in updated favorites");
        AssertTrue(loaded.Favorites.Contains("statuses", "VulnerablePower"), "Expected VulnerablePower in updated favorites");

        // Unknown preset returns false
        AssertEqual(false, PresetStore.UpdateFavoritesOnly(presetsPath, "DoesNotExist", new FavoritesConfig()));

        // Corrupt JSON refusal preserves original bytes
        const string corruptPayload = "{ invalid json :::";
        File.WriteAllText(presetsPath, corruptPayload);
        string? errMsg = null;
        AssertEqual(false, PresetStore.UpdateFavoritesOnly(presetsPath, "MyPreset", new FavoritesConfig(), (m, _) => errMsg = m));
        AssertTrue(errMsg != null, "Expected error callback on corrupt JSON UpdateFavoritesOnly");
        AssertEqual(corruptPayload, File.ReadAllText(presetsPath));
    }
    finally
    {
        if (Directory.Exists(tempDir))
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
});

Run("PreRunTweaksConfig: GetModifiedCustomTweaks returns descriptive labels and excludes QoL flags", () =>
{
    var defaults = new PreRunTweaksConfig();
    AssertEqual(0, defaults.GetModifiedCustomTweaks().Count);
    AssertEqual(false, defaults.IsCustomRun());

    // QoL / non-custom flags must NOT appear or flip IsCustomRun
    var qolOnly = new PreRunTweaksConfig
    {
        GameSpeedMultiplier = 2.5f,
        BypassTutorialAndDiscoveryLocks = false,
        ForceNeowBonus = false
    };
    AssertEqual(0, qolOnly.GetModifiedCustomTweaks().Count);
    AssertEqual(false, qolOnly.IsCustomRun());

    var custom = new PreRunTweaksConfig
    {
        CustomSeed = " TEST42 ",
        MapRoomCount = 22,
        FreeMapNavigation = true,
        EndlessMode = new EndlessModeConfig { Enabled = true, EnemyScalingMultiplier = 3.0f },
        MapNodeDistribution = new MapNodeDistributionConfig
        {
            EliteWeightMultiplier = 2.0f,
            TreasureRoomMultiplier = 1.5f
        },
        GoldRewardMultiplier = 1.5f,
        StartingGoldBonus = 100,
        MaxEnergy = 4,
        EnemyHealthMultiplier = 2.5f,
        GuaranteedPotionDrops = true,
        UnlimitedCardUpgrades = true
    };
    AssertEqual(true, custom.IsCustomRun());
    var labels = custom.GetModifiedCustomTweaks();
    AssertEqual(12, labels.Count);
    AssertTrue(labels.Contains("Elite Weight: 2x"), "Expected Elite Weight label");
    AssertTrue(labels.Contains("Treasure Weight: 1.5x"), "Expected Treasure Weight label");
    AssertTrue(labels.Contains("Map Rooms: 22"), "Expected Map Rooms label");
    AssertTrue(labels.Contains("Free Map Navigation"), "Expected Free Map Navigation label");
    AssertTrue(labels.Contains("Endless Mode"), "Expected Endless Mode label");
    AssertTrue(labels.Contains("Custom Seed: TEST42"), "Expected trimmed Custom Seed label");
    AssertTrue(labels.Contains("Gold Reward: 1.5x"), "Expected Gold Reward label");
    AssertTrue(labels.Contains("Starting Gold: +100"), "Expected Starting Gold label");
    AssertTrue(labels.Contains("Max Energy: 4"), "Expected Max Energy label");
    AssertTrue(labels.Contains("Enemy HP: 2.5x"), "Expected Enemy HP label");
    AssertTrue(labels.Contains("Guaranteed Potion Drops"), "Expected Guaranteed Potion Drops label");
    AssertTrue(labels.Contains("Unlimited Card Upgrades"), "Expected Unlimited Card Upgrades label");
});

Run("LoadoutStore: save, list, get, exists, delete round-trip and corrupt-JSON refusal", () =>
{
    string tempDir = Path.Combine(Path.GetTempPath(), $"aiotweaks_loadout_test_{Guid.NewGuid():N}");
    Directory.CreateDirectory(tempDir);
    try
    {
        string loadoutsPath = Path.Combine(tempDir, "loadouts.json");
        var loadout1 = new BuildLoadout
        {
            Name = "IroncladStrength",
            CharacterId = "Ironclad",
            Gold = 320,
            CurrentHp = 65,
            MaxHp = 80,
            MaxPotionSlots = 4,
            Cards = new List<LoadoutCardEntry>
            {
                new() { Id = "Bash", UpgradeLevel = 2, EnergyCost = 1 }
            },
            Relics = new List<LoadoutRelicEntry>
            {
                new() { Id = "Vajra" },
                new() { Id = "PenNib", Counter = 7 }
            },
            Potions = new List<string> { "StrengthPotion" }
        };
        var loadout2 = new BuildLoadout { Name = "AlphaDeck", CharacterId = "Silent", Gold = 99 };

        AssertEqual(true, LoadoutStore.Save(loadoutsPath, "IroncladStrength", loadout1));
        AssertEqual(true, LoadoutStore.Save(loadoutsPath, "AlphaDeck", loadout2));

        var names = LoadoutStore.List(loadoutsPath);
        AssertEqual(2, names.Count);
        AssertEqual("AlphaDeck", names[0]);
        AssertEqual("IroncladStrength", names[1]);

        AssertEqual(true, LoadoutStore.Exists(loadoutsPath, "ironcladstrength"));
        var loaded = LoadoutStore.Get(loadoutsPath, "IRONCLADSTRENGTH");
        AssertTrue(loaded != null, "Expected loadout to be found case-insensitively");
        AssertEqual("Ironclad", loaded!.CharacterId);
        AssertEqual(320, loaded.Gold);
        AssertEqual(65, loaded.CurrentHp);
        AssertEqual(80, loaded.MaxHp);
        AssertEqual(4, loaded.MaxPotionSlots);
        AssertEqual(1, loaded.Cards.Count);
        AssertEqual(2, loaded.Cards[0].UpgradeLevel);
        AssertEqual(1, loaded.Cards[0].EnergyCost);
        AssertEqual(2, loaded.Relics.Count);
        AssertEqual(null, loaded.Relics[0].Counter);
        AssertEqual(7, loaded.Relics[1].Counter);
        AssertEqual(1, loaded.Potions.Count);
        AssertEqual("StrengthPotion", loaded.Potions[0]);

        // Verify returned loadout is a deep clone
        loaded.Gold = 0;
        loaded.Cards.Clear();
        loaded.Potions.Clear();
        var reloaded = LoadoutStore.Get(loadoutsPath, "IroncladStrength");
        AssertEqual(320, reloaded!.Gold);
        AssertEqual(1, reloaded.Cards.Count);
        AssertEqual(1, reloaded.Potions.Count);

        // Delete
        AssertEqual(true, LoadoutStore.Delete(loadoutsPath, "AlphaDeck"));
        AssertEqual(false, LoadoutStore.Exists(loadoutsPath, "AlphaDeck"));
        AssertEqual(false, LoadoutStore.Delete(loadoutsPath, "DoesNotExist"));
        AssertEqual(1, LoadoutStore.List(loadoutsPath).Count);

        // Corrupt JSON refusal must preserve original bytes
        const string corruptPayload = "{ broken loadouts json";
        File.WriteAllText(loadoutsPath, corruptPayload);
        string? errMsg = null;
        AssertEqual(false, LoadoutStore.Save(loadoutsPath, "Gamma", loadout2, (m, _) => errMsg = m));
        AssertTrue(errMsg != null, "Expected error callback on corrupt JSON save");
        AssertEqual(false, LoadoutStore.Delete(loadoutsPath, "IroncladStrength"));
        AssertEqual(corruptPayload, File.ReadAllText(loadoutsPath));
    }
    finally
    {
        if (Directory.Exists(tempDir))
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
});

Run("LoadoutCodec: AIOT1 encode/decode round-trip and validation rejections", () =>
{
    var original = new BuildLoadout
    {
        SchemaVersion = BuildLoadout.CurrentSchemaVersion,
        Name = "FullRoundTrip",
        CharacterId = "Ironclad",
        Gold = 777,
        CurrentHp = 42,
        MaxHp = 95,
        MaxPotionSlots = 5,
        Cards = new List<LoadoutCardEntry>
        {
            new()
            {
                Id = "StrikeRed",
                UpgradeLevel = 3,
                EnergyCost = 0,
                EnchantmentId = "Sharp",
                EnchantmentAmount = 4m,
                AddedKeywords = new List<string> { "Retain", "Innate" },
                RemovedKeywords = new List<string> { "Exhaust" }
            },
            new()
            {
                Id = "Bash",
                UpgradeLevel = 0
            }
        },
        Relics = new List<LoadoutRelicEntry>
        {
            new() { Id = "Anchor" },
            new() { Id = "IncenseBurner", Counter = 4 }
        },
        Potions = new List<string> { "FirePotion", "BlockPotion" }
    };

    string encoded = LoadoutCodec.Encode(original);
    AssertTrue(encoded.StartsWith(LoadoutCodec.Prefix, StringComparison.Ordinal), "Encoded string must start with AIOT1:");

    AssertEqual(true, LoadoutCodec.TryDecode(encoded, out var decoded, out string okErr));
    AssertTrue(decoded != null, $"Expected successful decode, got error: {okErr}");
    AssertEqual(BuildLoadout.CurrentSchemaVersion, decoded!.SchemaVersion);
    AssertEqual("FullRoundTrip", decoded.Name);
    AssertEqual("Ironclad", decoded.CharacterId);
    AssertEqual(777, decoded.Gold);
    AssertEqual(42, decoded.CurrentHp);
    AssertEqual(95, decoded.MaxHp);
    AssertEqual(5, decoded.MaxPotionSlots);

    AssertEqual(2, decoded.Cards.Count);
    AssertEqual("StrikeRed", decoded.Cards[0].Id);
    AssertEqual(3, decoded.Cards[0].UpgradeLevel);
    AssertEqual(0, decoded.Cards[0].EnergyCost);
    AssertEqual("Sharp", decoded.Cards[0].EnchantmentId);
    AssertEqual(4m, decoded.Cards[0].EnchantmentAmount);
    AssertEqual(2, decoded.Cards[0].AddedKeywords!.Count);
    AssertEqual("Retain", decoded.Cards[0].AddedKeywords![0]);
    AssertEqual("Innate", decoded.Cards[0].AddedKeywords![1]);
    AssertEqual(1, decoded.Cards[0].RemovedKeywords!.Count);
    AssertEqual("Exhaust", decoded.Cards[0].RemovedKeywords![0]);
    AssertEqual("Bash", decoded.Cards[1].Id);
    AssertEqual(null, decoded.Cards[1].EnergyCost);

    AssertEqual(2, decoded.Relics.Count);
    AssertEqual("Anchor", decoded.Relics[0].Id);
    AssertEqual(null, decoded.Relics[0].Counter);
    AssertEqual("IncenseBurner", decoded.Relics[1].Id);
    AssertEqual(4, decoded.Relics[1].Counter);

    AssertEqual(2, decoded.Potions.Count);
    AssertEqual("FirePotion", decoded.Potions[0]);
    AssertEqual("BlockPotion", decoded.Potions[1]);

    // Empty / invalid prefix rejection
    AssertEqual(false, LoadoutCodec.TryDecode("   ", out _, out _));
    AssertEqual(false, LoadoutCodec.TryDecode("AIOT2:abc", out _, out string prefixErr));
    AssertTrue(prefixErr.Contains("prefix", StringComparison.OrdinalIgnoreCase), $"Expected prefix error, got '{prefixErr}'");

    // Empty payload rejection
    AssertEqual(false, LoadoutCodec.TryDecode(LoadoutCodec.Prefix, out _, out _));

    // Oversized input rejection (> MaxEncodedLength)
    string oversized = LoadoutCodec.Prefix + new string('A', LoadoutCodec.MaxEncodedLength);
    AssertEqual(false, LoadoutCodec.TryDecode(oversized, out _, out string sizeErr));
    AssertTrue(sizeErr.Contains("length", StringComparison.OrdinalIgnoreCase), $"Expected length error, got '{sizeErr}'");

    // Invalid Base64Url rejection
    AssertEqual(false, LoadoutCodec.TryDecode(LoadoutCodec.Prefix + "!!!invalid_base64!!!", out _, out _));
    AssertEqual(false, LoadoutCodec.TryDecode(LoadoutCodec.Prefix + "A", out _, out _));

    // Valid Base64Url but invalid GZip rejection
    string badGzip = LoadoutCodec.Prefix + Convert.ToBase64String(new byte[] { 1, 2, 3, 4, 5, 6 }).TrimEnd('=');
    AssertEqual(false, LoadoutCodec.TryDecode(badGzip, out _, out string gzipErr));
    AssertTrue(gzipErr.Contains("decompress", StringComparison.OrdinalIgnoreCase), $"Expected decompress error, got '{gzipErr}'");

    // Wrong SchemaVersion rejection
    var badVersion = original.Clone();
    badVersion.SchemaVersion = 99;
    string badVersionEncoded = LoadoutCodec.Encode(badVersion);
    AssertEqual(false, LoadoutCodec.TryDecode(badVersionEncoded, out _, out string versionErr));
    AssertTrue(versionErr.Contains("schema version", StringComparison.OrdinalIgnoreCase), $"Expected schema version error, got '{versionErr}'");
});

Console.WriteLine($"\nSummary: {passed} passed, {failed} failed.");
return failed == 0 ? 0 : 1;
