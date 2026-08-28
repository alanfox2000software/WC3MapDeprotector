using System.Globalization;

namespace WC3MapDeprotector.Tests;

public class UnitExcelFormattingTests
{
    private static GenericObjectData<FourCC> Unit(params (string Id, object Value)[] values)
    {
        var data = new GenericObjectData<FourCC>(ObjectDataType.Unit);
        foreach (var (id, value) in values) data.SetValue((FourCC)id, value);
        return data;
    }

    [Fact]
    public void Damage_range_uses_bonus_plus_dice_for_min_and_sides_for_max()
    {
        var unit = Unit(("ua1b", 5), ("ua1d", 2), ("ua1s", 6));

        Assert.Equal("7-17", UnitExcelFormatting.CalculateDamageRange(unit));
    }

    [Fact]
    public void Missing_damage_returns_empty_range()
    {
        var unit = Unit(("ua1b", 5), ("ua1d", 2));

        Assert.Equal("", UnitExcelFormatting.CalculateDamageRange(unit));
    }

    [Fact]
    public void Ability_ids_include_normal_and_hero_lists_without_duplicates()
    {
        var unit = Unit(("uabi", "A001,A002,A001"), ("uhab", "A002;A003"));

        Assert.Equal(new[] { "A001", "A002", "A003" }, UnitExcelFormatting.GetAbilityIds(unit));
    }

    [Fact]
    public void Warcraft_markup_is_cleaned()
    {
        Assert.Equal("Red text next line", UnitExcelFormatting.CleanText("|cffff0000Red text|r|nnext line"));
    }

    [Fact]
    public void Empty_or_dash_optional_values_are_NA()
    {
        Assert.Equal("N/A", UnitExcelFormatting.NormalizeOptionalText("-, -, -"));
        Assert.Equal("N/A", UnitExcelFormatting.NormalizeOptionalText(""));
        Assert.Equal("Value", UnitExcelFormatting.NormalizeOptionalText("Value"));
    }

    [Fact]
    public void Zero_splash_is_empty()
    {
        var unit = Unit(("ua1f", 0), ("ua1h", 0), ("ua1q", 0), ("usr1", 0), ("ua1p", "_"));

        Assert.Equal("", UnitExcelFormatting.FormatAttackSplash(unit));
    }

    [Fact]
    public void Nonzero_splash_is_described()
    {
        var unit = Unit(("ua1f", 100), ("ua1h", 50), ("ua1q", 25), ("usr1", 200), ("ua1p", "ground"));

        Assert.Contains("Full: 100", UnitExcelFormatting.FormatAttackSplash(unit));
        Assert.Contains("Radius: 200", UnitExcelFormatting.FormatAttackSplash(unit));
    }
}
