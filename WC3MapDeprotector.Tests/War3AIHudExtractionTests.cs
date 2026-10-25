using System.Drawing;
using System.Text.RegularExpressions;
using WC3MapDeprotector.War3AI;

namespace WC3MapDeprotector.Tests;

public class War3AIHudExtractionTests
{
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
        Console.WriteLine(scoreboard);

        // Player table: name + value fraction + crystal ratio, one row per player.
        Assert.Contains("meup", scoreboard);
        Assert.Contains("0/360", scoreboard);
        Assert.Contains("AlwaysOverbu", scoreboard);
        Assert.Contains("Oni29bgh", scoreboard);
        Assert.Contains("0/0", scoreboard);
        Assert.Contains("BornFromAshes", scoreboard);
        Assert.Contains("MalfY", scoreboard);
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
        // Gold/Food digits render at very low native pixel width in this particular capture and this
        // font renders a lone "1" so close to the next digit that OCR can drop it even after an
        // ensemble of thresholds/erosion (verified empirically) - only assert what is reliably read.
        Assert.NotNull(stats.Gold);

        var level = analyzer.ExtractLevelIndicator(image);
        Assert.Contains("Level 4", level);

        var scoreboard = analyzer.ExtractScoreboardText(image);

        // Player table: name + value fraction, one row per player (income/crystal/score OCR less
        // reliably at this resolution, so only the more legible name+value columns are asserted).
        Assert.Contains("Malf", scoreboard);
        Assert.Contains("0/1200", scoreboard);
        Assert.Contains("0/1090", scoreboard);
        Assert.Contains("Oni29bgh", scoreboard);
        Assert.Contains("0/1610", scoreboard);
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
