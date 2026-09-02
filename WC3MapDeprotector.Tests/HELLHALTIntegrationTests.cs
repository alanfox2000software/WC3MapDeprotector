using ClosedXML.Excel;

namespace WC3MapDeprotector.Tests;

[Collection("Map integration")]
public class HELLHALTIntegrationTests : IClassFixture<HELLHALTIntegrationFixture>
{
    private static readonly string[] ExpectedUnitNames =
    {
        "Seraphim", "Apparition", "Captain", "Dark Priest", "Mines", "SteamRoller", "Troll Fighter", "Bowman",
        "Aqua Spirit", "Archer", "Carrion Spitter", "Constrained Spirit", "Furbolg", "Ghoul", "Giant Spider",
        "Hatchling", "Hawk", "Lord of Death", "Medicine Man", "Necromancer", "Peasant", "Peewee",
        "Proton", "Sea Giant", "Tribesman", "Tuskarr Spearman", "Watcher", "Boar", "Colt", "Deploy Furbolg",
        "Flying Machine", "GateGuard", "Gnoll Warrior", "Goblin Mechanic", "Goblin Scientist", "Grizzly",
        "Guardian of death", "Halfbreed", "Harpy", "Ice Troll", "Infantry", "Komodo", "Meat wagon", "Mermaid",
        "Moon Guard", "Mudman", "NeoTank", "NightMare", "Nightsaber", "Ogre Basher", "Orc Warlock", "Orc Warrior",
        "Phantom", "Polar Bear", "Priest", "Raider", "Ranger", "Sentry", "Servant", "Skeleton", "Spawn of dragon",
        "Sprite", "Tempest", "Wanderer", "Wyvern", "Yggdrasil", "Helicopter", "Bone Warrior", "Archmage", "Death Knight",
        "Priestess of the Moon", "Dark Ranger", "Death Dragon", "Warden", "Destroyer", "Zeus", "Trident", "Admiral",
        "Pyro", "Dragon aspect", "Tribeshunter", "Alpha Male"
    }; // HedgeDog ??

    private readonly HELLHALTIntegrationFixture _fixture;

    public HELLHALTIntegrationTests(HELLHALTIntegrationFixture fixture) => _fixture = fixture;

    [Fact]
    public void Creates_deprotected_map_and_excel_without_game_client()
    {
        Assert.True(File.Exists(_fixture.OutputMapPath));
        Assert.True(File.Exists(_fixture.OutputExcelPath));
        Assert.DoesNotContain(_fixture.Result.WarningMessages, warning => warning.Contains("Unable to launch Live Game Scanner", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Names_unit_sheet_for_HellHalt()
    {
        using var workbook = _fixture.OpenWorkbook();

        Assert.NotNull(workbook.Worksheet("HellHalt Td units"));
    }

    [Fact]
    public void Exports_expected_abilities()
    {
        using var workbook = _fixture.OpenWorkbook();
        var abilityRows = workbook.Worksheet("Abilities").RowsUsed()
            .Skip(1)
            .Select(row => string.Join(" | ", row.CellsUsed().Select(cell => cell.GetString())))
            .ToList();
        var soulTransferRows = abilityRows.Where(row => row.Contains("Soul Transfer", StringComparison.OrdinalIgnoreCase)).ToArray();
        Assert.True(soulTransferRows.Any(row => row.Contains("Transfer Soul to Seraphim", StringComparison.OrdinalIgnoreCase)), $"Soul Transfer rows: {string.Join(" || ", soulTransferRows)}");
        Assert.Contains(abilityRows, row => row.Contains("Sell", StringComparison.OrdinalIgnoreCase) && row.Contains("50%", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Detects_expected_units()
    {
        using var workbook = _fixture.OpenWorkbook();
        var values = workbook.Worksheets
            .Where(sheet => sheet.Name is "UnitDefinitions" or "HellHalt Td units" or "PlacedUnits")
            .SelectMany(sheet => sheet.CellsUsed().Select(cell => cell.GetString()))
            .ToList();
        var missingUnits = ExpectedUnitNames
            .Where(expectedName => !values.Any(value => value.Contains(expectedName, StringComparison.OrdinalIgnoreCase)))
            .ToArray();
        Assert.True(missingUnits.Length == 0, $"Missing unit names: {string.Join(", ", missingUnits)}");
    }
}

[CollectionDefinition("Map integration", DisableParallelization = true)]
public sealed class MapIntegrationCollection
{
}
