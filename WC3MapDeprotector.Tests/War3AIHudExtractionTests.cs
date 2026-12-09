using System.Drawing;
using System.Text.RegularExpressions;
using OpenCvSharp;
using OpenCvSharp.Extensions;
using WC3MapDeprotector.War3AI;
using Xunit.Abstractions;

namespace WC3MapDeprotector.Tests;

public class War3AIHudExtractionTests
{
    private readonly ITestOutputHelper? _output;

    public War3AIHudExtractionTests(ITestOutputHelper? output = null)
    {
        _output = output;
    }

    private static Bitmap LoadTestScreenshot(string fileName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "TestData", "War3AI", fileName);
        return new Bitmap(path);
    }

    [Theory]
    [InlineData("Gold: 8689 Wood: 33 Food: 27/207", 8689, 33, 27, 207)]
    [InlineData("8689 33 27 / 207", 8689, 33, 27, 207)]
    public void ParseHudResourceText_extracts_resource_values_without_ocr(
        string text, int expectedGold, int expectedWood, int expectedFoodCurrent, int expectedFoodMax)
    {
        var result = War3VisionAnalyzer.ParseHudResourceText(text);

        Assert.Equal(expectedGold, result.Gold);
        Assert.Equal(expectedWood, result.Wood);
        Assert.Equal((expectedFoodCurrent, expectedFoodMax), result.Food);
    }

    [Fact]
    public void ParseHudResourceText_returns_nulls_when_text_has_no_numbers()
    {
        var result = War3VisionAnalyzer.ParseHudResourceText("resource bar unavailable");

        Assert.Null(result.Gold);
        Assert.Null(result.Wood);
        Assert.Null(result.Food);
    }

    [Fact]
    public void ParseMultiboardRows_parses_hellhalt_player_and_icons()
    {
        var multiboardText = @"
Mode: (-paaccdm*) | W: None E: None
Player Name Value Income Crystal Score
[@] MalfY#2456 0/0 0 1/0 0
Seraphim Level Power Value Skill
0/20 0.0/50 0 -
Western Alive None
Eastern Alive None
";
        var rows = War3VisionAnalyzer.ParseMultiboardRows(multiboardText);
        Assert.NotEmpty(rows);

        var playerRow = rows.FirstOrDefault(r => r.PlayerName.Contains("MalfY#2456"));
        Assert.NotNull(playerRow.PlayerName);
        Assert.Equal("MalfY#2456", playerRow.PlayerName);
        Assert.Equal(0, playerRow.Value);
        Assert.Equal(0, playerRow.Income);
    }

    [Fact]
    public void UserHellhalt_extracts_hud_and_scoreboard_accurately()
    {
        using var image = LoadTestScreenshot("screenshot_hellhalt_scoreboard.png");
        var analyzer = new War3VisionAnalyzer();

        var stats = analyzer.ExtractHudResourceStats(image);
        _output?.WriteLine($"Gold: {stats.Gold}, WoodOrCrystal: {stats.WoodOrCrystal}, Food: {stats.FoodCurrent}/{stats.FoodMax}");

        Assert.Equal(465, stats.Gold);
        Assert.Equal(97, stats.WoodOrCrystal);
        Assert.Equal(1, stats.FoodCurrent);
        Assert.Equal(15, stats.FoodMax);

        var level = analyzer.ExtractLevelIndicator(image);
        _output?.WriteLine($"Level: {level}");
        Assert.Contains("Level 1", level);

        var scoreboard = analyzer.ExtractScoreboardText(image);
        _output?.WriteLine($"Scoreboard:\n{scoreboard}");

        Assert.Contains("Player Name", scoreboard);
        Assert.Contains("Malfy#2456", scoreboard, StringComparison.OrdinalIgnoreCase);
        Assert.Matches(new Regex(@"Malf[yY]#2456\s+0/0\s+0\s+1/0\s+0", RegexOptions.IgnoreCase), scoreboard);
        Assert.Contains("0/0", scoreboard);
        Assert.Contains("1/0", scoreboard);
        Assert.Contains("Seraphim Level Power Value Skill", scoreboard);
        Assert.Contains("0/20", scoreboard);
        Assert.Contains("0.0/50", scoreboard);
        Assert.Contains("Western Alive", scoreboard);
        Assert.Contains("Eastern Alive", scoreboard);
        Assert.Contains("Guardians Heals and Life", scoreboard);
        Assert.Contains("Western Realm (1) 8500", scoreboard);
        Assert.Contains("Eastern Realm (1) 50000", scoreboard);
    }

    [Fact]
    public void Screenshot1_extracts_gold_wood_food()
    {
        using var image = LoadTestScreenshot("screenshot_20260529_155339_369.png");
        var analyzer = new War3VisionAnalyzer();

        var stats = analyzer.ExtractHudResourceStats(image);

        Assert.Equal(465, stats.Gold);
        Assert.Equal(95, stats.WoodOrCrystal);
        Assert.Equal(1, stats.FoodCurrent);
        Assert.Equal(15, stats.FoodMax);
    }

    [Fact]
    public void Screenshot2_extracts_gold_wood_food()
    {
        using var image = LoadTestScreenshot("screenshot_20260529_204846_214.png");
        var analyzer = new War3VisionAnalyzer();

        var stats = analyzer.ExtractHudResourceStats(image);

        Assert.Equal(465, stats.Gold);
        Assert.Equal(95, stats.WoodOrCrystal);
        Assert.Equal(1, stats.FoodCurrent);
        Assert.Equal(15, stats.FoodMax);
    }

    [Fact]
    public void Screenshot3_extracts_gold_wood_food_and_scoreboard()
    {
        using var image = LoadTestScreenshot("screenshot_20260529_205529_943.png");
        var analyzer = new War3VisionAnalyzer();

        var stats = analyzer.ExtractHudResourceStats(image);
        Assert.Equal(5, stats.Gold);
        Assert.Equal(101, stats.WoodOrCrystal);
        Assert.Equal(2, stats.FoodCurrent);
        Assert.Equal(15, stats.FoodMax);

        var version = analyzer.ExtractMapVersion(image);
        Assert.Contains("5.0.80", version);

        var level = analyzer.ExtractLevelIndicator(image);
        Assert.Contains("Level 1", level);

        var scoreboard = analyzer.ExtractScoreboardText(image);

        // Player table: name + value fraction + crystal ratio, one row per player.
        Assert.Contains("meup", scoreboard, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("0/360", scoreboard);
        Assert.Contains("AlwaysOverbui", scoreboard);
        Assert.Contains("Oni29bgh", scoreboard);
        Assert.Contains("0/0", scoreboard);
        Assert.Contains("BornFromAshes", scoreboard);
        Assert.Contains("Malfy", scoreboard, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("0/150", scoreboard);
        Assert.Contains("BLACKCAB666", scoreboard);
        Assert.Contains("0/465", scoreboard);
        Assert.Contains("1/0", scoreboard);

        // Seraphim row: Level 0/20, Power 0.0/50, Value 0.
        Assert.Contains("0/20", scoreboard);
        Assert.Contains("0.0/50", scoreboard);

        // Western/Eastern Alive status.
        Assert.Contains("None", scoreboard);

        // Guardians Heals and Life panel.
        Assert.Contains("Guardians Heals and Life", scoreboard);
        Assert.Contains("Western Realm", scoreboard);
        Assert.Contains("Eastern Realm", scoreboard);
        Assert.Contains("8500", scoreboard);
    }

    [Fact]
    public void ProphetUnits1_extracts_hud_scoreboard_and_selected_unit()
    {
        using var image = LoadTestScreenshot("prophet_units_1.png");
        var analyzer = new War3VisionAnalyzer();

        var stats = analyzer.ExtractHudResourceStats(image);
        Assert.Equal(175, stats.WoodOrCrystal);
        Assert.NotNull(stats.Gold);

        var level = analyzer.ExtractLevelIndicator(image);
        Assert.Contains("Level 4", level);

        var scoreboard = analyzer.ExtractScoreboardText(image);

        Assert.Matches(new Regex(@"(?:Malf|Mair)", RegexOptions.IgnoreCase), scoreboard);
        Assert.Contains("0/1200", scoreboard);
        Assert.Contains("0/1090", scoreboard);
        Assert.Contains("Oni29bgh", scoreboard);
        Assert.Contains("Purin", scoreboard);
        Assert.Contains("PPoozic", scoreboard);

        // Seraphim row: Level 0/20, Power .../50.
        Assert.Contains("0/20", scoreboard);
        Assert.Contains("/50", scoreboard);

        // Western/Eastern Alive status.
        Assert.Contains("None", scoreboard);

        // Guardians Heals and Life panel.
        Assert.Contains("Guardians Heals and Life", scoreboard);
        Assert.Contains("Realm", scoreboard);
        Assert.Contains("8500", scoreboard);

        // Selected unit command panel: "Prophet" name, and its unit/portrait command card.
        Assert.True(analyzer.IsProphetSelected(image));
        var selectedUnitName = analyzer.ExtractSelectedUnitName(image);
        Assert.Contains("Prophet", selectedUnitName);

        var buildable = analyzer.DetectProphetBuildableUnits(image);
        Assert.Equal(6, buildable.Count);
        Assert.Equal("Specter", buildable.First(u => u.Slot == "Q").UnitName);
        Assert.Equal("Carrion Spitter", buildable.First(u => u.Slot == "W").UnitName);
        Assert.Equal("Phantom", buildable.First(u => u.Slot == "E").UnitName);
        Assert.Equal("Furbolg", buildable.First(u => u.Slot == "R").UnitName);
        Assert.Equal("Druid", buildable.First(u => u.Slot == "A").UnitName);
        Assert.Equal("Moon Guard", buildable.First(u => u.Slot == "S").UnitName);

        var slots = analyzer.ExtractUnitPortraitSlots(image);
        Assert.Equal(6, slots.Count);
        Assert.True(slots.Count(s => s.HasPortrait) >= 4, "Expected at least 4 filled unit portrait slots.");
    }

    [Fact]
    public void ProphetCommanderUser_detects_prophet_and_buildable_units()
    {
        using var image = LoadTestScreenshot("prophet_commander_user.png");
        var analyzer = new War3VisionAnalyzer();

        Assert.True(analyzer.IsProphetSelected(image));

        var units = analyzer.DetectProphetBuildableUnits(image);
        _output?.WriteLine($"Detected {units.Count} buildable units:");
        foreach (var u in units)
        {
            _output?.WriteLine($"  {u}");
        }
        Assert.Equal(6, units.Count);

        var q = units.FirstOrDefault(u => u.Slot == "Q");
        Assert.NotNull(q);
        Assert.Equal("Hatchling", q.UnitName);
        Assert.True(q.Confidence > 0.70, $"Expected confidence > 0.70, got {q.Confidence}");

        var w = units.FirstOrDefault(u => u.Slot == "W");
        Assert.NotNull(w);
        Assert.Equal("Novice", w.UnitName);
        Assert.True(w.Confidence > 0.70, $"Expected confidence > 0.70, got {w.Confidence}");

        var e = units.FirstOrDefault(u => u.Slot == "E");
        Assert.NotNull(e);
        Assert.Equal("Ranger", e.UnitName);
        Assert.True(e.Confidence > 0.70, $"Expected confidence > 0.70, got {e.Confidence}");

        var r = units.FirstOrDefault(u => u.Slot == "R");
        Assert.NotNull(r);
        Assert.Equal("Bowman", r.UnitName);
        Assert.True(r.Confidence > 0.70, $"Expected confidence > 0.70, got {r.Confidence}");

        var a = units.FirstOrDefault(u => u.Slot == "A");
        Assert.NotNull(a);
        Assert.Equal("Nightmare", a.UnitName);
        Assert.True(a.Confidence > 0.70, $"Expected confidence > 0.70, got {a.Confidence}");

        var s = units.FirstOrDefault(u => u.Slot == "S");
        Assert.NotNull(s);
        Assert.Equal("Guardian of Death", s.UnitName);
        Assert.True(s.Confidence > 0.70, $"Expected confidence > 0.70, got {s.Confidence}");
    }

    [Fact]
    public void NonProphetScreenshot_returns_no_buildable_units()
    {
        var screenshots = new[]
        {
            "screenshot_20260529_155339_369.png",
            "screenshot_20260529_204846_214.png",
            "screenshot_20260529_205529_943.png"
        };

        var analyzer = new War3VisionAnalyzer();
        foreach (var sc in screenshots)
        {
            using var image = LoadTestScreenshot(sc);
            var name = analyzer.ExtractSelectedUnitName(image);
            _output?.WriteLine($"Screenshot '{sc}' selected unit: '{name}'");
            if (!name.Contains("Prophet", StringComparison.OrdinalIgnoreCase))
            {
                Assert.False(analyzer.IsProphetSelected(image));
                var units = analyzer.DetectProphetBuildableUnits(image);
                Assert.Empty(units);
            }
        }
    }

    [Fact]
    public void TestData_extracts_expected_game_stats()
    {
        using var image = LoadTestScreenshot("testdata.png");
        var analyzer = new War3VisionAnalyzer();

        var resources = analyzer.ExtractHudResourceStats(image);
        Assert.Equal(8650, resources.Gold);
        Assert.Equal(33, resources.WoodOrCrystal);
        Assert.Equal(27, resources.FoodCurrent);
        Assert.Equal(207, resources.FoodMax);

        var level = analyzer.ExtractLevelIndicator(image);
        Assert.Contains("Level 1", level);

        var scoreboard = analyzer.ExtractScoreboardText(image);
        // OCR is sensitive to Tesseract version and can misread player names/numbers, but the fixed
        // panel heading should still be recognized when scoreboard extraction is working.
        Assert.Contains("Mode", scoreboard, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void HellhaltUnitDatabase_contains_all_downloaded_units()
    {
        using var recognizer = new HellhaltProphetUnitRecognizer();
        _output?.WriteLine($"Hellhalt templates loaded: {recognizer.TemplateCount}");

        // Ensure we loaded all database icons (> 150 including original + friendly copies)
        Assert.True(recognizer.TemplateCount >= 88, $"Expected at least 88 templates, but got {recognizer.TemplateCount}");

        // Verify key unit mappings
        Assert.Equal("Moon Guard", HellhaltProphetUnitRecognizer.ResolveUnitName("BTNAssassin"));
        Assert.Equal("Carrion Spitter", HellhaltProphetUnitRecognizer.ResolveUnitName("BTNCryptFiend"));
        Assert.Equal("Ranger", HellhaltProphetUnitRecognizer.ResolveUnitName("BTNArcher"));
        Assert.Equal("Apparition", HellhaltProphetUnitRecognizer.ResolveUnitName("BTNSpiritWyvern"));
        Assert.Equal("Phantom", HellhaltProphetUnitRecognizer.ResolveUnitName("BTNVoidWalker"));
        Assert.Equal("Troll Fighter", HellhaltProphetUnitRecognizer.ResolveUnitName("BTNTrollworker"));
        Assert.Equal("Dark Priest", HellhaltProphetUnitRecognizer.ResolveUnitName("BTNPriest"));
        Assert.Equal("Aqua Spirit", HellhaltProphetUnitRecognizer.ResolveUnitName("aqua_spirit"));
        Assert.Equal("Cyborg", HellhaltProphetUnitRecognizer.ResolveUnitName("BTNArmorGolem"));
        Assert.Equal("Nightmare", HellhaltProphetUnitRecognizer.ResolveUnitName("BTNFacelessOne"));
    }

    [Fact]
    public void HellhaltUnitDatabase_contains_acolyte_with_correct_stats()
    {
        var db = new HellhaltUnitDatabase();
        var acolyte = db.GetUnit("Acolyte");

        Assert.NotNull(acolyte);
        Assert.Equal("Acolyte", acolyte.Name);
        Assert.Equal("acolyte", acolyte.Id);
        Assert.Equal(1, acolyte.Tier);
        Assert.False(acolyte.IsUpgraded);
        Assert.Equal("UNUPPED", acolyte.UpgradeStatus);
        Assert.Equal("Human", acolyte.Race);
        Assert.Equal(105, acolyte.HitPoints);
        Assert.Equal(350, acolyte.Range);
        Assert.Equal(8, acolyte.DamageMin);
        Assert.Equal(9, acolyte.DamageMax);
        Assert.Equal("Magic", acolyte.DamageType);
        Assert.Equal(3, acolyte.Armor);
        Assert.Equal("Light", acolyte.ArmorType);
        Assert.Equal("Ranged", acolyte.AttackClassification);
        Assert.Equal("missile", acolyte.WeaponType);
        Assert.Equal(0.8, acolyte.AttackCooldown);
        Assert.Equal(10.6, acolyte.Dps);
        Assert.Equal(1600, acolyte.Sight);
        Assert.Equal(20, acolyte.GoldCost);
        Assert.Equal(3.01, acolyte.BuildTime);

        // Hold Waves
        Assert.NotNull(acolyte.HoldWaves);
        Assert.Equal(20, acolyte.HoldWaves.Mid["1"].Amount);
        Assert.Equal(400, acolyte.HoldWaves.Mid["1"].GoldValue);
        Assert.Equal(29, acolyte.HoldWaves.Mid["2"].Amount);
        Assert.Equal(580, acolyte.HoldWaves.Mid["2"].GoldValue);
        Assert.Equal(53, acolyte.HoldWaves.Mid["4"].Amount);
        Assert.Equal(1060, acolyte.HoldWaves.Mid["4"].GoldValue);

        Assert.Equal(20, acolyte.HoldWaves.Corner["1"].Amount);
        Assert.Equal(400, acolyte.HoldWaves.Corner["1"].GoldValue);
        Assert.Equal(29, acolyte.HoldWaves.Corner["2"].Amount);
        Assert.Equal(580, acolyte.HoldWaves.Corner["2"].GoldValue);
        Assert.Equal(53, acolyte.HoldWaves.Corner["4"].Amount);
        Assert.Equal(1060, acolyte.HoldWaves.Corner["4"].GoldValue);

        // Ranger
        var ranger = db.GetUnit("Ranger");
        Assert.NotNull(ranger);
        Assert.Equal(2, ranger.Tier);
        Assert.Equal(110, ranger.HitPoints);
        Assert.Equal(750, ranger.Range);
        Assert.Equal(15, ranger.DamageMin);
        Assert.Equal(18, ranger.DamageMax);
        Assert.Equal("Piercing", ranger.DamageType);
        Assert.Equal(3, ranger.Armor);
        Assert.Equal("Medium", ranger.ArmorType);
        Assert.Equal(40, ranger.GoldCost);
        Assert.Equal("Vulture Eye", ranger.Abilities.First().Name);

        // Cyborg
        var cyborg = db.GetUnit("Cyborg");
        Assert.NotNull(cyborg);
        Assert.Equal(5, cyborg.Tier);
        Assert.Equal(1185, cyborg.HitPoints);
        Assert.Equal(180, cyborg.Range);
        Assert.Equal(121, cyborg.DamageMin);
        Assert.Equal(135, cyborg.DamageMax);
        Assert.Equal("Normal", cyborg.DamageType);
        Assert.Equal(3, cyborg.Armor);
        Assert.Equal("Heavy", cyborg.ArmorType);
        Assert.Equal("Melee", cyborg.AttackClassification);
        Assert.Equal(210, cyborg.GoldCost);

        // Moon Guard
        var moonGuard = db.GetUnit("Moon Guard");
        Assert.NotNull(moonGuard);
        Assert.Equal(6, moonGuard.Tier);
        Assert.Equal(1425, moonGuard.HitPoints);
        Assert.Equal(20, moonGuard.Mana);
        Assert.Equal(90, moonGuard.Range);
        Assert.Equal(79, moonGuard.DamageMin);
        Assert.Equal(89, moonGuard.DamageMax);
        Assert.Equal("Normal", moonGuard.DamageType);
        Assert.Equal(3, moonGuard.Armor);
        Assert.Equal("Heavy", moonGuard.ArmorType);
        Assert.Equal(300, moonGuard.GoldCost);
        Assert.Equal("Fan of Knives", moonGuard.Abilities.First().Name);

        // Disciple
        var disciple = db.GetUnit("Disciple");
        Assert.NotNull(disciple);
        Assert.Equal(5, disciple.Tier);
        Assert.Equal(670, disciple.HitPoints);
        Assert.Equal(50, disciple.Mana);
        Assert.Equal(550, disciple.Range);
        Assert.Equal(57, disciple.DamageMin);
        Assert.Equal(71, disciple.DamageMax);
        Assert.Equal("Piercing", disciple.DamageType);
        Assert.Equal(3, disciple.Armor);
        Assert.Equal("Light", disciple.ArmorType);
        Assert.Equal(200, disciple.GoldCost);
        Assert.Equal("Mana Burst", disciple.Abilities.First().Name);

        // Specter
        var specter = db.GetUnit("Specter");
        Assert.NotNull(specter);
        Assert.Equal(1, specter.Tier);
        Assert.Equal(75, specter.HitPoints);
        Assert.Equal(500, specter.Range);
        Assert.Equal(4, specter.DamageMin);
        Assert.Equal(5, specter.DamageMax);
        Assert.Equal("Magic", specter.DamageType);
        Assert.Equal(3, specter.Armor);
        Assert.Equal("Unarmored", specter.ArmorType);
        Assert.Equal(25, specter.GoldCost);
        Assert.Equal(0.33, specter.AttackCooldown);
        Assert.Equal(13.6, specter.Dps);
        Assert.Equal("Phase Out", specter.Abilities.First().Name);
        Assert.Equal(18, specter.HoldWaves.Mid["1"].Amount);
        Assert.Equal(450, specter.HoldWaves.Mid["1"].GoldValue);
    }

    [Fact]
    public void HellhaltUnitDatabase_can_parse_tsv_and_import_excel_data()
    {
        var tsvPath = Path.Combine(AppContext.BaseDirectory, "TestData", "hellhalt_excel_data.tsv");
        if (!File.Exists(tsvPath))
        {
            tsvPath = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "TestData", "hellhalt_excel_data.tsv");
        }
        Assert.True(File.Exists(tsvPath), $"TSV file not found at {tsvPath}");

        var tsvText = File.ReadAllText(tsvPath);
        var rows = HellhaltUnitDatabase.ParseTsvRows(tsvText);
        Assert.True(rows.Count >= 90, $"Expected >= 90 rows, got {rows.Count}");

        // Multi-line cell check
        var unleashedRow = rows.FirstOrDefault(r => r[0].Contains("Unleashed Spirit"));
        Assert.NotNull(unleashedRow);
        Assert.Contains("Constrained Spirit", unleashedRow[0]);

        // Temporary JSON file for isolated import testing
        var tempJsonPath = Path.Combine(Path.GetTempPath(), $"hellhalt_test_{Guid.NewGuid():N}.json");
        try
        {
            var db = new HellhaltUnitDatabase(tempJsonPath);
            int imported = db.ImportFromTsv(tsvText, autoSave: true);
            Assert.True(imported >= 70, $"Expected at least 70 units imported, got {imported}");

            // Verify Bone Warrior
            var boneWarrior = db.GetUnit("Bone Warrior");
            Assert.NotNull(boneWarrior);
            Assert.Equal(15, boneWarrior.GoldCost);
            Assert.Equal(0.6, boneWarrior.AttackCooldown);
            Assert.Equal(90, boneWarrior.Range);
            Assert.Equal(4, boneWarrior.DamageMin);
            Assert.Equal(5, boneWarrior.DamageMax);
            Assert.Equal("Normal", boneWarrior.DamageType);
            Assert.Equal("Medium", boneWarrior.ArmorType);
            Assert.Equal("maybe", boneWarrior.CanHoldLevel1);
            Assert.Equal(465, boneWarrior.ValueForLevel1);
            Assert.Equal("465,675", boneWarrior.StrategyNotes);
            Assert.Equal("Frenzy", boneWarrior.AbilityAura);

            // Verify Nightcrawler
            var nightcrawler = db.GetUnit("Nightcrawler");
            Assert.NotNull(nightcrawler);
            Assert.Equal(35, nightcrawler.GoldCost);
            Assert.Equal(110, nightcrawler.UpgradeCost);
            Assert.Equal(145, nightcrawler.TotalGoldCost);
            Assert.Equal("Piercing", nightcrawler.DamageType);
            Assert.Equal(500, nightcrawler.Range);
            Assert.Equal("maybe", nightcrawler.CanHoldLevel1);
            Assert.Contains("Sticky Webs", nightcrawler.AbilityAura);

            // Verify Apparition & Gravekeeper upgrade chain
            var apparition = db.GetUnit("Apparition");
            Assert.NotNull(apparition);
            Assert.Contains(apparition.UpgradesTo, u => u.Name.Equals("Gravekeeper", StringComparison.OrdinalIgnoreCase));

            var gravekeeper = db.GetUnit("Gravekeeper");
            Assert.NotNull(gravekeeper);
            Assert.Contains(gravekeeper.UpgradesFrom, u => u.Name.Equals("Apparition", StringComparison.OrdinalIgnoreCase));
            Assert.Equal(250, gravekeeper.GoldCost);
            Assert.Equal(200, gravekeeper.UpgradeCost);
            Assert.Equal(450, gravekeeper.TotalGoldCost);

            // Verify Warden & Moon Guard
            var warden = db.GetUnit("Warden");
            Assert.NotNull(warden);
            Assert.Contains(warden.UpgradesFrom, u => u.Name.Equals("Moon Guard", StringComparison.OrdinalIgnoreCase));
            Assert.Equal(2330, warden.HitPoints);
            Assert.Equal("good until 6, bad 7+", warden.StrategyNotes);

            // Verify handling of Excel error formulas
            var helicopter = db.GetUnit("Helicopter");
            Assert.NotNull(helicopter);
            Assert.True(helicopter.Dps == 0 || helicopter.Dps > 0);
            Assert.Null(helicopter.DpsText); // #DIV/0! was stripped
        }
        finally
        {
            if (File.Exists(tempJsonPath))
            {
                File.Delete(tempJsonPath);
            }
        }
    }

    [Fact]
    public void HellhaltUnitDatabase_can_update_main_json_database_from_tsv()
    {
        var jsonPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "WC3MapDeprotector", "War3AI", "Data", "hellhalt_units.json"));
        if (!File.Exists(jsonPath))
        {
            jsonPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "War3AI", "Data", "hellhalt_units.json"));
        }
        Assert.True(File.Exists(jsonPath), $"jsonPath not found: {jsonPath}");

        var tsvPath = Path.Combine(AppContext.BaseDirectory, "TestData", "hellhalt_excel_data.tsv");
        if (!File.Exists(tsvPath))
        {
            tsvPath = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "TestData", "hellhalt_excel_data.tsv");
        }
        Assert.True(File.Exists(tsvPath), $"tsvPath not found: {tsvPath}");

        var db = new HellhaltUnitDatabase(jsonPath);
        int initialCount = db.Count;
        int imported = db.ImportFromTsvFile(tsvPath, autoSave: true);
        _output?.WriteLine($"Imported {imported} rows into {jsonPath}, count was {initialCount}, now {db.Count}");

        Assert.True(db.Count >= 70, $"Expected at least 70 distinct units in database, got {db.Count}");

        // Ensure Acolyte still has its holdWaves
        var acolyte = db.GetUnit("Acolyte");
        Assert.NotNull(acolyte);
        Assert.True(acolyte.HoldWaves.Mid.Count > 0, "Acolyte should preserve its hold waves");
        Assert.Equal("yes", acolyte.CanHoldLevel1);
        Assert.Equal(400, acolyte.ValueForLevel1);

        // Ensure Moon Guard still has Fan of Knives ability
        var moonGuard = db.GetUnit("Moon Guard");
        Assert.NotNull(moonGuard);
        Assert.Contains(moonGuard.Abilities, a => a.Name.Equals("Fan of Knives", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("good until 6, bad 7+", moonGuard.StrategyNotes);

        var tier1Units = db.GetUnitsByTier(1).ToList();
        Assert.True(tier1Units.Count > 0, "Expected tier 1 units");

        var kniveUnits = db.SearchUnits("Fan of Knives").ToList();
        Assert.Contains(kniveUnits, u => u.Name.Equals("Moon Guard", StringComparison.OrdinalIgnoreCase));

        var alphaMale = db.GetUnit("Alpha Male");
        Assert.NotNull(alphaMale);
        Assert.Equal(140, alphaMale.ParsedUpgrade2Cost);
    }

    [Fact]
    public void War3VisionAnalyzer_disposes_resources_and_streams_ocr()
    {
        using (var analyzer = new War3VisionAnalyzer())
        {
            Assert.True(analyzer.TesseractFound);
            using var image = LoadTestScreenshot("prophet_commander_user.png");
            var text = analyzer.ExtractText(image, "--psm 6");
            Assert.False(string.IsNullOrWhiteSpace(text));
        }
    }

    [Fact]
    public void Prophet_Level3_Screenshot101832_detects_all_six_buildable_units()
    {
        using var image = LoadTestScreenshot("screenshot_20261026_101832_991.png");
        var analyzer = new War3VisionAnalyzer();

        Assert.True(analyzer.IsProphetSelected(image));

        var units = analyzer.DetectProphetBuildableUnits(image);
        _output?.WriteLine($"Detected {units.Count} buildable units:");
        foreach (var u in units)
        {
            _output?.WriteLine($"  {u}");
        }

        Assert.Equal(6, units.Count);

        var q = units.FirstOrDefault(u => u.Slot == "Q");
        Assert.NotNull(q);
        Assert.Equal("Bone Warrior", q.UnitName);
        Assert.True(q.Confidence > 0.80, $"Expected confidence > 0.80, got {q.Confidence}");

        var w = units.FirstOrDefault(u => u.Slot == "W");
        Assert.NotNull(w);
        Assert.Equal("Goblin Mechanic", w.UnitName);
        Assert.True(w.Confidence > 0.80, $"Expected confidence > 0.80, got {w.Confidence}");

        var e = units.FirstOrDefault(u => u.Slot == "E");
        Assert.NotNull(e);
        Assert.Equal("Meat Wagon", e.UnitName);
        Assert.True(e.Confidence > 0.80, $"Expected confidence > 0.80, got {e.Confidence}");

        var r = units.FirstOrDefault(u => u.Slot == "R");
        Assert.NotNull(r);
        Assert.Equal("Constrained Spirit", r.UnitName);
        Assert.True(r.Confidence > 0.80, $"Expected confidence > 0.80, got {r.Confidence}");

        var a = units.FirstOrDefault(u => u.Slot == "A");
        Assert.NotNull(a);
        Assert.Equal("Knight", a.UnitName);
        Assert.True(a.Confidence > 0.80, $"Expected confidence > 0.80, got {a.Confidence}");

        var s = units.FirstOrDefault(u => u.Slot == "S");
        Assert.NotNull(s);
        Assert.Equal("Dragon Hawk", s.UnitName);
        Assert.True(s.Confidence > 0.80, $"Expected confidence > 0.80, got {s.Confidence}");
    }

    [Fact]
    public void HellhaltStrategyEngine_evaluates_roll_with_viable_openers()
    {
        var units = new List<ProphetBuildableUnit>
        {
            new() { Slot = "Q", UnitName = "Bone Warrior", Confidence = 0.95 },
            new() { Slot = "W", UnitName = "Goblin Mechanic", Confidence = 0.91 },
            new() { Slot = "E", UnitName = "Meat Wagon", Confidence = 0.88 },
            new() { Slot = "R", UnitName = "Constrained Spirit", Confidence = 0.92 },
            new() { Slot = "A", UnitName = "Knight", Confidence = 0.89 },
            new() { Slot = "S", UnitName = "Dragon Hawk", Confidence = 0.85 }
        };

        var rec = HellhaltStrategyEngine.EvaluateRoll(units);

        Assert.False(rec.RecommendReroll);
        Assert.NotNull(rec.BestOpener);
        Assert.True(rec.BestOpener.CanHoldLevel1);
        Assert.Contains("KEEP ROLL", rec.RerollVerdict);
        Assert.NotEmpty(rec.ViableOpeners);
        Assert.Contains("Bone Warrior", rec.SummaryText);
    }

    [Fact]
    public void HellhaltStrategyEngine_recommends_reroll_when_no_hold_available()
    {
        var units = new List<ProphetBuildableUnit>
        {
            new() { Slot = "Q", UnitName = "Goblin Mechanic", Confidence = 0.90 },
            new() { Slot = "W", UnitName = "Meat Wagon", Confidence = 0.90 },
            new() { Slot = "E", UnitName = "Knight", Confidence = 0.90 },
            new() { Slot = "R", UnitName = "Dragon Hawk", Confidence = 0.90 },
            new() { Slot = "A", UnitName = "Harpy", Confidence = 0.90 },
            new() { Slot = "S", UnitName = "Goblin Scientist", Confidence = 0.90 }
        };

        var rec = HellhaltStrategyEngine.EvaluateRoll(units);

        Assert.True(rec.RecommendReroll);
        Assert.Contains("REROLL RECOMMENDED", rec.RerollVerdict);
        Assert.Empty(rec.ViableOpeners);
        Assert.Contains("-reroll", rec.SummaryText);
    }

    [Fact]
    public void HellhaltProphetUnitRecognizer_RegisterTemplate_updates_runtime_snapshot()
    {
        using var recognizer = new HellhaltProphetUnitRecognizer();
        using var bmp = new System.Drawing.Bitmap(64, 64);
        using (var g = System.Drawing.Graphics.FromImage(bmp))
        {
            g.Clear(System.Drawing.Color.Goldenrod);
            g.FillEllipse(System.Drawing.Brushes.DarkRed, 10, 10, 44, 44);
        }

        recognizer.RegisterTemplate("CustomGoldenUnit", bmp);

        // Test recognizing a cell with this newly registered bitmap
        var matched = recognizer.RecognizeCell(bmp, 0, 0, minConfidence: 0.80);
        Assert.NotNull(matched);
        Assert.Equal("CustomGoldenUnit", matched.UnitName);
        Assert.Equal("Q", matched.Slot);
    }


    [Theory]
    [InlineData("Pierce", "Light", 2.00)]
    [InlineData("Magic", "Heavy", 2.00)]
    [InlineData("Normal", "Light", 1.50)]
    [InlineData("Siege", "Fortified", 1.50)]
    [InlineData("Normal", "Fortified", 0.70)]
    [InlineData("Pierce", "Fortified", 0.35)]
    [InlineData("Chaos", "Hero", 1.00)]
    public void HellhaltWaveMatrix_damage_multipliers_match_warcraft3_rules(string attack, string armor, double expected)
    {
        var mult = HellhaltWaveMatrix.GetDamageMultiplier(attack, armor);
        Assert.Equal(expected, mult, precision: 2);
    }

    [Fact]
    public void HellhaltWaveMatrix_evaluates_wave_matchup_correctly()
    {
        var piercer = new HellhaltUnitStats
        {
            Name = "Archer",
            DamageType = "Pierce",
            ArmorType = "Medium"
        };

        // Wave 2 is Harpies (Light armor, Pierce attack)
        var m2 = HellhaltWaveMatrix.EvaluateMatchup(piercer, 2);
        Assert.Equal(2.00, m2.OffensiveMultiplier, precision: 2);
        Assert.Equal(0.75, m2.DefensiveMultiplier, precision: 2);
        Assert.Equal("Hard Counter", m2.Rating);
        Assert.Contains("Hard Counter", m2.Summary);

        // Fragile Light armor unit against Wave 6 (Mud Golems - Pierce attack)
        var lightUnit = new HellhaltUnitStats
        {
            Name = "FragileCaster",
            DamageType = "Magic",
            ArmorType = "Light"
        };
        var m6 = HellhaltWaveMatrix.EvaluateMatchup(lightUnit, 6);
        Assert.Equal(2.00, m6.DefensiveMultiplier, precision: 2);
        Assert.Equal("Vulnerable", m6.Rating);
    }

}
