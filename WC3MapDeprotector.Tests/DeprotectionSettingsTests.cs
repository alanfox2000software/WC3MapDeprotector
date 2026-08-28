namespace WC3MapDeprotector.Tests;

public class DeprotectionSettingsTests
{
    [Fact]
    public void Defaults_are_safe()
    {
        var settings = new DeprotectionSettings();

        Assert.False(settings.BruteForceUnknowns);
        Assert.False(settings.ExportUnitExcel);
        Assert.False(settings.ExportOnlyMapUnits);
        Assert.True(settings.AutoLaunchGame);
        Assert.False(settings.BruteForceCancellationToken.IsCancellationRequested);
    }

    [Fact]
    public void Cancellation_sources_are_independent()
    {
        var first = new DeprotectionSettings();
        var second = new DeprotectionSettings();

        first.BruteForceCancellationToken.Cancel();

        Assert.True(first.BruteForceCancellationToken.IsCancellationRequested);
        Assert.False(second.BruteForceCancellationToken.IsCancellationRequested);
    }
}
