using WC3MapDeprotector.War3AI;

namespace WC3MapDeprotector.Tests;

public class War3AIGameStatsTest
{
    [Theory]
    [InlineData("GOLD: 1200", "gold", "1200")]
    [InlineData("WOOD: 350", "wood", "350")]
    [InlineData("Food: 50", "food", "50")]
    [InlineData("Population: 100", "population", "100")]
    [InlineData("Supply: 45", "supply", "45")]
    public void ParseGameStats_handles_case_insensitive_stats(string input, string expectedKey, string expectedValue)
    {
        var stats = War3VisionAnalyzer.ParseGameStats(input);

        Assert.True(stats.ContainsKey(expectedKey));
        Assert.Equal(expectedValue, stats[expectedKey]);
    }

    [Fact]
    public void ParseGameStats_multiple_stats_in_same_text()
    {
        var text = "Player 1 - Gold: 500 Wood: 120 Food: 30/100";
        var stats = War3VisionAnalyzer.ParseGameStats(text);

        Assert.Equal("500", stats["gold"]);
        Assert.Equal("120", stats["wood"]);
        Assert.Equal("30", stats["food"]);
    }

    [Fact]
    public void ParseNumbers_mixed_content_with_decimals()
    {
        var text = "Score: 1234.5, Kills: 17, Time: 45.2";
        var numbers = War3VisionAnalyzer.ParseNumbers(text);

        Assert.Equal(new[] { "1234.5", "17", "45.2" }, numbers);
    }

    [Fact]
    public void ParseHudResourceText_handles_variations()
    {
        var text = "Gold: 1000 Wood: 200 Food: 15 / 50";
        var parsed = War3VisionAnalyzer.ParseHudResourceText(text);

        Assert.Equal(1000, parsed.Gold);
        Assert.Equal(200, parsed.Wood);
        Assert.Equal((15, 50), parsed.Food);
    }

    [Fact]
    public void ParseHudResourceText_handles_raw_numbers()
    {
        var text = "450 75 12 / 30";
        var parsed = War3VisionAnalyzer.ParseHudResourceText(text);

        Assert.Equal(450, parsed.Gold);
        Assert.Equal(75, parsed.Wood);
        Assert.Equal((12, 30), parsed.Food);
    }

    [Fact]
    public void War3ProcessDetector_IsRunning_without_process_returns_false()
    {
        var detector = new War3ProcessDetector("non_existent_process_123");
        Assert.False(detector.IsRunning());
        Assert.Null(detector.GetProcessInfo());
    }
}
