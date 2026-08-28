using ClosedXML.Excel;

namespace WC3MapDeprotector.Tests;

[Collection("Map integration")]
public class HELLHALTIntegrationTests
{
    private static readonly string[] ExpectedUnitNames =
    {
        "Seraphim", "Apparition", "Captain", "Dark Priest", "Mines", "SteamRoller", "Troll Fighter", "Bowman",
        "Aqua Spirit", "Archer", "Carrior spitter", "Constrained Spirit", "Furbolg", "Ghoul", "Giant Spider",
        "Hatchling", "Hawk", "HedgeDog", "Lord of Death", "Medicine Man", "Necromancer", "Peasant", "Peewee",
        "Proton", "Sea Giant", "Tribesman", "Tuskarr Spearman", "Watcher", "Boar", "Colt", "Deploy Furbolg",
        "Flying Machine", "GateGuard", "Gnoll Warrior", "Goblin Mechanic", "Goblin Scientist", "Grizzly",
        "Guardian of death", "Halfbreed", "Harpy", "Ice Troll", "Infantry", "Komodo", "Meat wagon", "Mermaid",
        "Moon Guard", "Mudman", "NeoTank", "NightMare", "Nightsaber", "Ogre Basher", "Orc Warlock", "Orc Warrior",
        "Phantom", "Polar Bear", "Priest", "Raider", "Ranger", "Sentry", "Servant", "Skeleton", "Spawn of dragon",
        "Sprite", "Tempest", "Wanderer", "Wyvern", "Yggdrasil", "Helicopter", "Bone Warrior", "Archmage", "Death Knight",
        "Priestess of the Moon", "Dark Ranger", "Death Dragon", "Warden", "Destroyer", "Zeus", "Tridents", "Admiral",
        "Pyro", "Dragon aspect", "Tribeshunter", "Alpha Male"
    };

    [Fact(Timeout = 180_000)]
    public async Task Deprotects_without_game_client_exports_excel_and_detects_expected_units()
    {
        var mapPath = Path.Combine(AppContext.BaseDirectory, "TestData", "HELLHALT--v5.0.80fix.w3x");
        Assert.True(File.Exists(mapPath), $"Test map was not found: {mapPath}");

        var outputDirectory = Path.Combine(Path.GetTempPath(), "WC3MapDeprotector.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputDirectory);
        var outputMapPath = Path.Combine(outputDirectory, "HELLHALT--v5.0.80fix_deprotected.w3x");
        var outputExcelPath = Path.ChangeExtension(outputMapPath, ".xlsx");
        var previousBulkMode = DebugSettings.BulkDeprotect;

        try
        {
            // Bulk mode skips LiveGameScanForUnknownFiles, so no Warcraft III client is launched.
            DebugSettings.BulkDeprotect = true;
            using var deprotector = new Deprotector(
                mapPath,
                outputMapPath,
                new DeprotectionSettings
                {
                    ExportUnitExcel = true,
                    ExportOnlyMapUnits = true,
                    SkipExternalEditorAutomation = true
                },
                _ => { });

            var result = await deprotector.Deprotect();

            Assert.True(File.Exists(outputMapPath), "The deprotected map was not created.");
            Assert.True(File.Exists(outputExcelPath), "The unit Excel file was not created.");
            Assert.DoesNotContain(result.WarningMessages, warning => warning.Contains("Unable to launch Live Game Scanner", StringComparison.OrdinalIgnoreCase));

            using var workbook = new XLWorkbook(outputExcelPath);
            var abilities = workbook.Worksheet("Abilities");
            var abilityRows = abilities.RowsUsed()
                .Skip(1)
                .Select(row => string.Join(" | ", row.CellsUsed().Select(cell => cell.GetString())))
                .ToList();
            Assert.Contains(abilityRows, row => row.Contains("Soul Transfer", StringComparison.OrdinalIgnoreCase) && row.Contains("Tranfer Soul to Seraphim", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(abilityRows, row => row.Contains("Sell", StringComparison.OrdinalIgnoreCase) && row.Contains("Sell a fighter for 50%", StringComparison.OrdinalIgnoreCase) && row.Contains("100%", StringComparison.OrdinalIgnoreCase));

            var values = workbook.Worksheets
                .Where(sheet => sheet.Name is "UnitDefinitions" or "Simplified Units" or "PlacedUnits")
                .SelectMany(sheet => sheet.CellsUsed().Select(cell => cell.GetString()))
                .ToList();
            var missingUnits = ExpectedUnitNames
                .Where(expectedName => !values.Any(value => value.Contains(expectedName, StringComparison.OrdinalIgnoreCase)))
                .ToArray();
            Assert.True(missingUnits.Length == 0, $"Missing unit names: {string.Join(", ", missingUnits)}");
        }
        finally
        {
            DebugSettings.BulkDeprotect = previousBulkMode;
            try
            {
                Directory.Delete(outputDirectory, recursive: true);
            }
            catch
            {
                // Keep test cleanup best-effort if an external process still holds a file.
            }
        }
    }
}

[CollectionDefinition("Map integration", DisableParallelization = true)]
public sealed class MapIntegrationCollection
{
}
