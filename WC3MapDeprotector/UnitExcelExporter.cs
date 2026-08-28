using ClosedXML.Excel;
using War3Net.Build;
using War3Net.Build.Object;
using War3Net.Build.Widget;
using System.Globalization;
using System.Text.RegularExpressions;

namespace WC3MapDeprotector;

public static class UnitExcelExporter
{
    private static readonly HashSet<string> IgnoredAbilityIds = new(StringComparer.InvariantCultureIgnoreCase)
    {
        "A774",
        "A008"
    };

    private static readonly (string Header, string Id)[] RequestedFields =
    {
        ("Name", "unam"),
        ("HP", "uhpm"),
        ("Mana", "umpm"),
        ("Damage Type", "ua1t"),
        ("Damage Bonus", "ua1b"),
        ("Damage Dice", "ua1d"),
        ("Damage Sides", "ua1s"),
        ("Average Damage", ""),
        ("Armor", "udef"),
        ("Armor Type", "udty"),
        ("Gold Cost", "ugol"),
        ("Lumber Cost", "ulum"),
        ("Abilities", "uabi"),
    };

    public static void Export(string fileName, ObjectEditor objectEditor, Map map, bool onlyMapUnits = false)
    {
        using var workbook = new XLWorkbook();
        var definitions = workbook.Worksheets.Add("UnitDefinitions");
        var definitionHeaders = RequestedFields.Select(x => x.Header).Concat(new[] { "Unit ID", "Parent", "Raw Properties" }).ToArray();
        WriteHeaders(definitions, definitionHeaders);

        var row = 2;
        var unitDefinitions = onlyMapUnits ? objectEditor.GetMapUnitDefinitions() : objectEditor.GetEffectiveUnitDefinitions();
        foreach (var (id, data) in unitDefinitions)
        {
            var values = RequestedFields.Select(field => GetDisplayValue(data, field.Id)).ToList();
            values[7] = CalculateAverageDamage(data);
            values.Add(id.ToString());
            values.Add(data.Parent?.ToString() ?? "");
            values.Add(string.Join("; ", data.GetPropertyNames().OrderBy(x => x.ToString()).Select(x => $"{x}={GetDisplayValue(data, x.ToString())}")));
            WriteRow(definitions, row++, values);
        }

        var units = workbook.Worksheets.Add("Simplified Units");
        WriteHeaders(units, headers: new[] { "Unit Name", "Gold Cost", "Damage", "Range", "Armor", "Armor Type", "Damage Type", "Abilities" });
        row = 2;
        var exportedAbilities = new Dictionary<string, (string Id, string Name, string Tooltip, string Description, string Area)>(StringComparer.InvariantCultureIgnoreCase);
        unitDefinitions = onlyMapUnits ? objectEditor.GetMapUnitDefinitions() : objectEditor.GetEffectiveUnitDefinitions();
        foreach (var (id, data) in unitDefinitions)
        {
            if (!TryGetNumber(data, "ugol", out var goldCost) || goldCost <= 0)
            {
                continue;
            }

            var damageRange = CalculateDamageRange(data);
            if (string.IsNullOrWhiteSpace(damageRange))
            {
                continue;
            }

            var abilityIds = GetAbilityIds(data);
            var abilityDescriptions = new List<string>();
            foreach (var abilityId in abilityIds)
            {
                if (IgnoredAbilityIds.Contains(abilityId))
                {
                    continue;
                }

                var ability = GetAbilityDescription(objectEditor, abilityId);
                exportedAbilities[ability.Id] = ability;
                abilityDescriptions.Add(FormatAbilitySummary(ability));
            }

            var attackSplash = FormatAttackSplash(data);
            if (!string.IsNullOrWhiteSpace(attackSplash))
            {
                abilityDescriptions.Add($"Attack splash: {attackSplash}");
            }

            WriteRow(units, row++, new[]
            {
                GetDisplayValue(data, "unam"), FormatNumber(goldCost), damageRange,
                GetDisplayValue(data, "ua1r"), GetDisplayValue(data, "udef"), GetDisplayValue(data, "udty"),
                GetDisplayValue(data, "ua1t"), string.Join(Environment.NewLine, abilityDescriptions)
            });
        }

        var abilities = workbook.Worksheets.Add("Abilities");
        WriteHeaders(abilities, new[] { "Ability ID", "Ability Name", "Tooltip", "Description", "Area of Effect" });
        row = 2;
        foreach (var ability in exportedAbilities.Values.OrderBy(x => x.Id, StringComparer.InvariantCultureIgnoreCase))
        {
            WriteRow(abilities, row++, new[] { ability.Id, ability.Name, ability.Tooltip, ability.Description, ability.Area });
        }

        var placed = workbook.Worksheets.Add("PlacedUnits");
        WriteHeaders(placed, new[] { "Creation Number", "Unit ID", "Skin ID", "Owner", "Position", "HP", "Mana", "Hero Level", "Gold Amount", "Abilities" });
        row = 2;
        foreach (var unit in map?.Units?.Units ?? new List<UnitData>())
        {
            WriteRow(placed, row++, new[]
            {
                ReadProperty(unit, "CreationNumber"), ReadProperty(unit, "TypeId"), ReadProperty(unit, "SkinId"),
                ReadProperty(unit, "OwnerId"), ReadProperty(unit, "Position"), ReadProperty(unit, "HP"),
                ReadProperty(unit, "MP"), ReadProperty(unit, "HeroLevel"), ReadProperty(unit, "GoldAmount"),
                ReadProperty(unit, "AbilityData")
            });
        }

        foreach (var sheet in workbook.Worksheets)
        {
            sheet.Row(1).Style.Font.Bold = true;
            sheet.SheetView.FreezeRows(1);
            sheet.Columns().AdjustToContents();
        }

        workbook.SaveAs(fileName);
    }

    private static string GetDisplayValue(GenericObjectData<FourCC> data, string propertyId)
    {
        if (data == null)
        {
            return "";
        }

        return string.Join(", ", Enumerable.Range(1, data.GetLevelCount((FourCC)propertyId)).Select(level => data.GetValue((FourCC)propertyId, level)?.ToString() ?? ""));
    }

    private static string CalculateAverageDamage(GenericObjectData<FourCC> data)
    {
        if (!double.TryParse(GetDisplayValue(data, "ua1d"), out var dice) || !double.TryParse(GetDisplayValue(data, "ua1s"), out var sides) || !double.TryParse(GetDisplayValue(data, "ua1b"), out var bonus)) return "";
        return (dice * (sides + 1) / 2 + bonus).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string CalculateDamageRange(GenericObjectData<FourCC> data)
    {
        if (!TryGetNumber(data, "ua1d", out var dice) || !TryGetNumber(data, "ua1s", out var sides) || !TryGetNumber(data, "ua1b", out var bonus)) return "";
        return $"{FormatNumber(bonus + dice)}-{FormatNumber(bonus + dice * sides)}";
    }

    private static bool TryGetNumber(GenericObjectData<FourCC> data, string propertyId, out double value)
    {
        return double.TryParse(GetDisplayValue(data, propertyId), NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
            double.TryParse(GetDisplayValue(data, propertyId), NumberStyles.Float, CultureInfo.CurrentCulture, out value);
    }

    private static string FormatNumber(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static List<string> GetAbilityIds(GenericObjectData<FourCC> data)
    {
        return new[] { GetDisplayValue(data, "uabi"), GetDisplayValue(data, "uhab") }
            .SelectMany(x => x.Split(',', ';', StringSplitOptions.RemoveEmptyEntries))
            .Select(x => x.Trim())
            .Where(x => x.Length == 4 && x != "_")
            .Distinct(StringComparer.InvariantCultureIgnoreCase)
            .ToList();
    }

    private static (string Id, string Name, string Tooltip, string Description, string Area) GetAbilityDescription(ObjectEditor objectEditor, string abilityId)
    {
        var data = objectEditor.GetObjectDataForID_ReadOnly((FourCC)abilityId);
        var name = CleanText(GetDisplayValue(data, "anam"));
        var tooltip = NormalizeOptionalText(CleanText(GetDisplayValue(data, "atp1")));
        var description = NormalizeOptionalText(CleanText(GetDisplayValue(data, "aub1")));
        var area = NormalizeOptionalText(GetDisplayValue(data, "aare"));
        return (abilityId, string.IsNullOrWhiteSpace(name) ? abilityId : name, tooltip, description, area);
    }

    private static string FormatAbilitySummary((string Id, string Name, string Tooltip, string Description, string Area) ability)
    {
        var description = NormalizeOptionalText(ability.Description);
        var area = NormalizeOptionalText(ability.Area);
        return $"{ability.Name} ({ability.Id}) — Description: {description} | AoE: {area}";
    }

    private static string FormatAttackSplash(GenericObjectData<FourCC> data)
    {
        var full = GetDisplayValue(data, "ua1f");
        var medium = GetDisplayValue(data, "ua1h");
        var small = GetDisplayValue(data, "ua1q");
        var radius = GetDisplayValue(data, "usr1");
        var targets = GetDisplayValue(data, "ua1p");
        if (!HasNumericValue(full) && !HasNumericValue(medium) && !HasNumericValue(small) && !HasNumericValue(radius) && !HasTargetValue(targets))
        {
            return "";
        }

        return $"Full: {full}; Medium: {medium}; Small: {small}; Radius: {radius}; Targets: {targets}";
    }

    private static bool HasNumericValue(string value)
    {
        return double.TryParse(value?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && number != 0;
    }

    private static bool HasTargetValue(string value)
    {
        return !string.IsNullOrWhiteSpace(value) && value.Trim() != "_" && value.Trim() != "-";
    }

    private static string NormalizeOptionalText(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "N/A";
        var values = value.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToList();
        return values.Count == 0 || values.All(x => string.IsNullOrWhiteSpace(x) || x == "-") ? "N/A" : value;
    }

    private static string CleanText(string value)
    {
        value = Regex.Replace(value ?? "", @"\|c[0-9A-Fa-f]{8}|\|r|\|n", " ");
        return Regex.Replace(value, @"\s+", " ").Trim();
    }

    private static string ReadProperty(object value, string propertyName) => value?.GetType().GetProperty(propertyName)?.GetValue(value)?.ToString() ?? "";

    private static void WriteHeaders(IXLWorksheet sheet, IEnumerable<string> headers)
    {
        var column = 1;
        foreach (var header in headers) sheet.Cell(1, column++).Value = header;
    }

    private static void WriteRow(IXLWorksheet sheet, int row, IEnumerable<string> values)
    {
        var column = 1;
        foreach (var value in values) sheet.Cell(row, column++).Value = value ?? "";
    }
}
