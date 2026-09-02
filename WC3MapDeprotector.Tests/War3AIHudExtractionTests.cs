using System.Drawing;
using WC3MapDeprotector.War3AI;

namespace WC3MapDeprotector.Tests;

public class War3AIHudExtractionTests
{
    private static Bitmap LoadTestScreenshot(string fileName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "TestData", "War3AI", fileName);
        return new Bitmap(path);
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
}
