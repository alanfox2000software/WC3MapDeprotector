using System.Globalization;
using System.Text.RegularExpressions;

namespace WC3MapDeprotector;

internal static class UnitExcelFormatting
{
    internal static string CalculateDamageRange(GenericObjectData<FourCC> data)
    {
        if (!TryGetNumber(data, "ua1d", out var dice) || !TryGetNumber(data, "ua1s", out var sides) || !TryGetNumber(data, "ua1b", out var bonus)) return "";
        return $"{FormatNumber(bonus + dice)}-{FormatNumber(bonus + dice * sides)}";
    }

    internal static List<string> GetAbilityIds(GenericObjectData<FourCC> data)
    {
        return new[] { GetDisplayValue(data, "uabi"), GetDisplayValue(data, "uhab") }
            .SelectMany(x => Regex.Matches(x ?? "", @"[A-Za-z0-9_]{4}").Select(match => match.Value))
            .Where(x => x != "____")
            .Distinct(StringComparer.InvariantCultureIgnoreCase)
            .ToList();
    }

    internal static string FormatAttackSplash(GenericObjectData<FourCC> data)
    {
        var full = GetDisplayValue(data, "ua1f");
        var medium = GetDisplayValue(data, "ua1h");
        var small = GetDisplayValue(data, "ua1q");
        var radius = GetDisplayValue(data, "usr1");
        var targets = GetDisplayValue(data, "ua1p");
        if (!HasNumericValue(full) && !HasNumericValue(medium) && !HasNumericValue(small) && !HasNumericValue(radius) && !HasTargetValue(targets)) return "";
        return $"Full: {full}; Medium: {medium}; Small: {small}; Radius: {radius}; Targets: {targets}";
    }

    internal static string NormalizeOptionalText(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "N/A";
        var values = value.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToList();
        return values.Count == 0 || values.All(x => string.IsNullOrWhiteSpace(x) || x == "-") ? "N/A" : value;
    }

    internal static string CleanText(string value)
    {
        value = Regex.Replace(value ?? "", @"\|c[0-9A-Fa-f]{8}|\|r|\|n", " ", RegexOptions.IgnoreCase);
        return Regex.Replace(value, @"\s+", " ").Trim();
    }

    internal static string GetDisplayValue(GenericObjectData<FourCC> data, string propertyId)
    {
        if (data == null) return "";
        return string.Join(", ", Enumerable.Range(1, data.GetLevelCount((FourCC)propertyId)).Select(level => data.GetValue((FourCC)propertyId, level)?.ToString() ?? ""));
    }

    internal static bool TryGetNumber(GenericObjectData<FourCC> data, string propertyId, out double value)
    {
        return double.TryParse(GetDisplayValue(data, propertyId), NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
            double.TryParse(GetDisplayValue(data, propertyId), NumberStyles.Float, CultureInfo.CurrentCulture, out value);
    }

    internal static string FormatNumber(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static bool HasNumericValue(string value) => double.TryParse(value?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && number != 0;

    private static bool HasTargetValue(string value) => !string.IsNullOrWhiteSpace(value) && value.Trim() != "_" && value.Trim() != "-";
}
