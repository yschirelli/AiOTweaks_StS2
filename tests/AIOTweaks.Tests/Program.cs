using System;
using System.Collections.Generic;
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
        c => c.AllowMultipleRelics = true
    };

    for (int i = 0; i < mutations.Length; i++)
    {
        var cfg = new PreRunTweaksConfig();
        mutations[i](cfg);
        AssertTrue(cfg.IsCustomRun(), $"Mutation #{i} should mark run as custom");
    }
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
    AssertEqual(true, clone.EndlessMode.Enabled);
    AssertEqual(2.5f, clone.EndlessMode.EnemyScalingMultiplier);
    AssertEqual(2.0f, clone.MapNodeDistribution.EliteWeightMultiplier);
    AssertEqual(3.0f, clone.MapNodeDistribution.TreasureRoomMultiplier);

    clone.EndlessMode.Enabled = false;
    clone.MapNodeDistribution.TreasureRoomMultiplier = 1.0f;
    AssertEqual(true, original.EndlessMode.Enabled);
    AssertEqual(3.0f, original.MapNodeDistribution.TreasureRoomMultiplier);
});

Console.WriteLine($"\nSummary: {passed} passed, {failed} failed.");
return failed == 0 ? 0 : 1;
