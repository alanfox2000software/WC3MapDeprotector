using ClosedXML.Excel;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using War3Net.Build;
using War3Net.Build.Object;
using War3Net.Build.Widget;
using War3Net.Drawing.Blp;
using System.Globalization;
using System.Text.RegularExpressions;

namespace WC3MapDeprotector;

public static class UnitExcelExporter
{
    private const int IconSize = 64;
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

    public static void Export(string fileName, ObjectEditor objectEditor, Map map, bool onlyMapUnits = false, IEnumerable<string> assetRoots = null)
    {
        using var workbook = new XLWorkbook();
        var unitDefinitions = (onlyMapUnits ? GetUnitDefinitionsForMap(objectEditor, map) : objectEditor.GetEffectiveUnitDefinitions()).ToList();
        var iconResolver = new IconResolver(assetRoots);
        var definitions = workbook.Worksheets.Add("UnitDefinitions");
        var definitionHeaders = RequestedFields.Select(x => x.Header).Concat(new[] { "Unit ID", "Parent", "Icon", "Raw Properties" }).ToArray();
        WriteHeaders(definitions, definitionHeaders);

        var row = 2;
        foreach (var (id, data) in unitDefinitions)
        {
            var values = RequestedFields.Select(field => GetDisplayValue(data, field.Id)).ToList();
            values[7] = CalculateAverageDamage(data);
            values.Add(id.ToString());
            values.Add(data.Parent?.ToString() ?? "");
            values.Add("");
            values.Add(string.Join("; ", data.GetPropertyNames().OrderBy(x => x.ToString()).Select(x => $"{x}={GetDisplayValue(data, x.ToString())}")));
            WriteRow(definitions, row++, values);
            AddIcon(definitions, row - 1, iconResolver.Resolve(data));
        }

        var units = workbook.Worksheets.Add("HellHalt Td units");
        WriteHeaders(units, headers: new[] { "Unit Name", "Icon", "Gold Cost", "Damage", "Range", "Armor", "Armor Type", "Damage Type", "Abilities" });
        row = 2;
        var exportedAbilities = new Dictionary<string, (string Id, string Name, string Tooltip, string Description, string Area)>(StringComparer.InvariantCultureIgnoreCase);
        var abilityCache = new Dictionary<string, (string Id, string Name, string Tooltip, string Description, string Area)>(StringComparer.InvariantCultureIgnoreCase);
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
                if (!abilityCache.TryGetValue(abilityId, out var ability))
                {
                    ability = GetAbilityDescription(objectEditor, abilityId);
                    abilityCache[abilityId] = ability;
                }
                exportedAbilities[ability.Id] = ability;
                if (!IgnoredAbilityIds.Contains(abilityId))
                {
                    abilityDescriptions.Add(FormatAbilitySummary(ability));
                }
            }

            var attackSplash = FormatAttackSplash(data);
            if (!string.IsNullOrWhiteSpace(attackSplash))
            {
                abilityDescriptions.Add($"Attack splash: {attackSplash}");
            }

            WriteRow(units, row++, new[]
            {
                GetDisplayValue(data, "unam"), "", FormatNumber(goldCost), damageRange,
                GetDisplayValue(data, "ua1r"), GetDisplayValue(data, "udef"), GetDisplayValue(data, "udty"),
                GetDisplayValue(data, "ua1t"), string.Join(Environment.NewLine, abilityDescriptions)
            });
            AddIcon(units, row - 1, iconResolver.Resolve(data), 2);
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
        return UnitExcelFormatting.GetDisplayValue(data, propertyId);
    }

    private static IEnumerable<(FourCC Id, GenericObjectData<FourCC> Data)> GetUnitDefinitionsForMap(ObjectEditor objectEditor, Map map)
    {
        var mapUnitIds = new HashSet<string>(StringComparer.InvariantCultureIgnoreCase);
        foreach (var unit in map?.Units?.Units ?? new List<UnitData>())
        {
            var unitId = ReadProperty(unit, "TypeId");
            if (!string.IsNullOrWhiteSpace(unitId))
            {
                mapUnitIds.Add(unitId);
            }
        }

        foreach (var (id, _) in objectEditor.GetMapUnitDefinitions())
        {
            mapUnitIds.Add(id.ToString());
        }

        return objectEditor.GetEffectiveUnitDefinitions()
            .Where(x => mapUnitIds.Contains(x.Id.ToString()));
    }

    private static string CalculateAverageDamage(GenericObjectData<FourCC> data)
    {
        if (!double.TryParse(GetDisplayValue(data, "ua1d"), out var dice) || !double.TryParse(GetDisplayValue(data, "ua1s"), out var sides) || !double.TryParse(GetDisplayValue(data, "ua1b"), out var bonus)) return "";
        return (dice * (sides + 1) / 2 + bonus).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string CalculateDamageRange(GenericObjectData<FourCC> data)
    {
        return UnitExcelFormatting.CalculateDamageRange(data);
    }

    private static bool TryGetNumber(GenericObjectData<FourCC> data, string propertyId, out double value)
    {
        return UnitExcelFormatting.TryGetNumber(data, propertyId, out value);
    }

    private static string FormatNumber(double value) => UnitExcelFormatting.FormatNumber(value);

    private static List<string> GetAbilityIds(GenericObjectData<FourCC> data)
    {
        return UnitExcelFormatting.GetAbilityIds(data);
    }

    private static (string Id, string Name, string Tooltip, string Description, string Area) GetAbilityDescription(ObjectEditor objectEditor, string abilityId)
    {
        var data = objectEditor.GetObjectDataForID_ReadOnly((FourCC)abilityId);
        var name = CleanText(GetDisplayValue(data, "anam"));
        var tooltip = NormalizeOptionalText(CleanText(GetDisplayValue(data, "atp1")));
        var description = NormalizeOptionalText(CleanText(GetDisplayValue(data, "aub1")));
        var area = UnitExcelFormatting.NormalizeOptionalText(GetDisplayValue(data, "aare"));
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
        return UnitExcelFormatting.FormatAttackSplash(data);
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

    private static void AddIcon(IXLWorksheet sheet, int row, string iconPath, int column = 16)
    {
        if (string.IsNullOrWhiteSpace(iconPath) || !File.Exists(iconPath)) return;
        try
        {
            var extension = Path.GetExtension(iconPath);
            if (string.Equals(extension, ".blp", StringComparison.InvariantCultureIgnoreCase))
            {
                using var pngStream = ConvertBlpToPng(iconPath);
                sheet.AddPicture(pngStream, Path.GetFileNameWithoutExtension(iconPath)).MoveTo(sheet.Cell(row, column)).WithSize(IconSize, IconSize);
            }
            else if (new[] { ".png", ".jpg", ".jpeg" }.Contains(extension, StringComparer.InvariantCultureIgnoreCase))
            {
                sheet.AddPicture(iconPath).MoveTo(sheet.Cell(row, column)).WithSize(IconSize, IconSize);
            }
            else
            {
                return;
            }
            sheet.Row(row).Height = Math.Max(sheet.Row(row).Height, 52);
        }
        catch
        {
            // Keep the textual icon reference when the image codec is unavailable.
        }
    }

    private static MemoryStream ConvertBlpToPng(string iconPath)
    {
        using var blpStream = File.OpenRead(iconPath);
        using var blpFile = new BlpFile(blpStream);
        var pixels = blpFile.GetPixels(0, out var width, out var height);
        using var image = Image.LoadPixelData<Bgra32>(pixels, width, height);
        var pngStream = new MemoryStream();
        image.SaveAsPng(pngStream);
        pngStream.Position = 0;
        return pngStream;
    }

    private sealed class IconResolver
    {
        private readonly List<string> _roots;
        private readonly Dictionary<string, string> _cache = new(StringComparer.InvariantCultureIgnoreCase);

        public IconResolver(IEnumerable<string> roots)
        {
            _roots = (roots ?? Enumerable.Empty<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x) && Directory.Exists(x))
                .Select(Path.GetFullPath)
                .Distinct(StringComparer.InvariantCultureIgnoreCase)
                .ToList();
        }

        public string Resolve(GenericObjectData<FourCC> data)
        {
            var reference = UnitExcelFormatting.GetDisplayValue(data, "uico").Trim();
            if (string.IsNullOrWhiteSpace(reference)) return "";
            if (_cache.TryGetValue(reference, out var cached)) return cached;

            var normalized = reference.Trim('"').Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            var fileNames = Path.HasExtension(normalized)
                ? new[] { normalized }
                : new[] { normalized + ".blp", normalized + ".tga", normalized + ".png", normalized + ".jpg" };

            foreach (var root in _roots)
            {
                foreach (var candidateName in fileNames)
                {
                    var directPath = Path.Combine(root, candidateName);
                    if (File.Exists(directPath)) return _cache[reference] = directPath;

                    var fileName = Path.GetFileName(candidateName);
                    var discovered = Directory.EnumerateFiles(root, fileName, SearchOption.AllDirectories).FirstOrDefault();
                    if (discovered != null) return _cache[reference] = discovered;
                }
            }

            return _cache[reference] = "";
        }
    }
}
