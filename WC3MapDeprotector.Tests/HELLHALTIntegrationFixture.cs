using ClosedXML.Excel;

namespace WC3MapDeprotector.Tests;

public sealed class HELLHALTIntegrationFixture : IAsyncLifetime
{
    public string OutputMapPath { get; private set; } = "";
    public string OutputExcelPath { get; private set; } = "";
    public DeprotectionResult Result { get; private set; } = new();

    public async Task InitializeAsync()
    {
        var mapPath = Path.Combine(AppContext.BaseDirectory, "TestData", "HELLHALT--v5.0.80fix.w3x");
        Assert.True(File.Exists(mapPath), $"Test map was not found: {mapPath}");

        var outputDirectory = Path.Combine(Path.GetTempPath(), "WC3MapDeprotector.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputDirectory);
        OutputMapPath = Path.Combine(outputDirectory, "HELLHALT--v5.0.80fix_deprotected.w3x");
        OutputExcelPath = Path.ChangeExtension(OutputMapPath, ".xlsx");

        var previousBulkMode = DebugSettings.BulkDeprotect;
        try
        {
            // Bulk mode skips LiveGameScanForUnknownFiles, so no Warcraft III client is launched.
            DebugSettings.BulkDeprotect = true;
            using var deprotector = new Deprotector(
                mapPath,
                OutputMapPath,
                new DeprotectionSettings
                {
                    ExportUnitExcel = true,
                    ExportOnlyMapUnits = true,
                    SkipExternalEditorAutomation = true
                },
                _ => { });

            Result = await deprotector.Deprotect();
        }
        finally
        {
            DebugSettings.BulkDeprotect = previousBulkMode;
        }
    }

    public Task DisposeAsync()
    {
        var outputDirectory = Path.GetDirectoryName(OutputMapPath);
        if (!string.IsNullOrWhiteSpace(outputDirectory))
        {
            try { Directory.Delete(outputDirectory, recursive: true); }
            catch { }
        }

        return Task.CompletedTask;
    }

    public XLWorkbook OpenWorkbook() => new(OutputExcelPath);
}
