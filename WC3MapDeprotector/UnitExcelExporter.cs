using ClosedXML.Excel;
using War3Net.Build;
using War3Net.Build.Object;
using War3Net.Build.Widget;

namespace WC3MapDeprotector;

public static class UnitExcelExporter
{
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

    public static void Export(string fileName, ObjectEditor objectEditor, Map map)
    {
        using var workbook = new XLWorkbook();
        var definitions = workbook.Worksheets.Add("UnitDefinitions");
        var definitionHeaders = RequestedFields.Select(x => x.Header).Concat(new[] { "Unit ID", "Parent", "Raw Properties" }).ToArray();
        WriteHeaders(definitions, definitionHeaders);

        var row = 2;
        foreach (var (id, data) in objectEditor.GetEffectiveUnitDefinitions())
        {
            var values = RequestedFields.Select(field => GetDisplayValue(data, field.Id)).ToList();
            values[7] = CalculateAverageDamage(data);
            values.Add(id.ToString());
            values.Add(data.Parent?.ToString() ?? "");
            values.Add(string.Join("; ", data.GetPropertyNames().OrderBy(x => x.ToString()).Select(x => $"{x}={GetDisplayValue(data, x.ToString())}")));
            WriteRow(definitions, row++, values);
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
        return string.Join(", ", Enumerable.Range(1, data.GetLevelCount((FourCC)propertyId)).Select(level => data.GetValue((FourCC)propertyId, level)?.ToString() ?? ""));
    }

    private static string CalculateAverageDamage(GenericObjectData<FourCC> data)
    {
        if (!double.TryParse(GetDisplayValue(data, "ua1d"), out var dice) || !double.TryParse(GetDisplayValue(data, "ua1s"), out var sides) || !double.TryParse(GetDisplayValue(data, "ua1b"), out var bonus)) return "";
        return (dice * (sides + 1) / 2 + bonus).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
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
