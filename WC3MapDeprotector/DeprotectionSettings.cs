namespace WC3MapDeprotector;

public class DeprotectionSettings
{
    public bool BruteForceUnknowns { get; set; }
    public bool ExportUnitExcel { get; set; }
    public bool ExportOnlyMapUnits { get; set; }
    public bool AutoLaunchGame { get; set; } = true;
    public bool SkipExternalEditorAutomation { get; set; }
    public CancellationTokenSource BruteForceCancellationToken { get; } = new CancellationTokenSource();
}