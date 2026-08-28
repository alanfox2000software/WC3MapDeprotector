namespace WC3MapDeprotector;

public class DeprotectionSettings
{
    public bool BruteForceUnknowns { get; set; }
    public bool ExportUnitExcel { get; set; }
    public CancellationTokenSource BruteForceCancellationToken { get; } = new CancellationTokenSource();
}