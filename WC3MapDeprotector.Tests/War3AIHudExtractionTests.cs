using System.Drawing;
using System.Text.RegularExpressions;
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
        var selectedUnitName = analyzer.ExtractSelectedUnitName(image);
        Assert.Contains("Prophet", selectedUnitName);

        var slots = analyzer.ExtractUnitPortraitSlots(image);
        Assert.Equal(6, slots.Count);
        Assert.True(slots.Count(s => s.HasPortrait) >= 4, "Expected at least 4 filled unit portrait slots.");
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
        Assert.Matches(new Regex(@"(?:WorldEdit|foridEdit)\s+9935/9935",
            RegexOptions.IgnoreCase | RegexOptions.Singleline), scoreboard);
    }
}
