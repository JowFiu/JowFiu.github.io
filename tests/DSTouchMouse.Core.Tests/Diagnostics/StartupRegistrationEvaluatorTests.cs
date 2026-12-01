using DSTouchMouse.Core.Diagnostics;
using Xunit;

namespace DSTouchMouse.Core.Tests.Diagnostics;

public sealed class StartupRegistrationEvaluatorTests
{
    [Theory]
    [InlineData("\"C:\\Apps\\DSTouchMouse\\DSTouchMouse.exe\"", @"C:\Apps\DSTouchMouse\DSTouchMouse.exe")]
    [InlineData("\"C:\\Users\\Joao Silva\\Downloads\\DSTouchMouse (2).exe\" --silent", @"C:\Users\Joao Silva\Downloads\DSTouchMouse (2).exe")]
    [InlineData(@"C:\Apps\DSTouchMouse.exe", @"C:\Apps\DSTouchMouse.exe")]
    [InlineData(@"C:\My Apps\DSTouchMouse.exe --minimized", @"C:\My Apps\DSTouchMouse.exe")]
    [InlineData("   \"\"   ", null)]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void ExtractExecutablePath_ParsesQuotedAndUnquotedRegistryCommands(string? command, string? expected)
    {
        Assert.Equal(expected, StartupRegistrationEvaluator.ExtractExecutablePath(command));
    }

    [Fact]
    public void IsStartupApproved_TreatsMissingOrEvenFirstByteAsApprovedAndOddAsDisabled()
    {
        Assert.True(StartupRegistrationEvaluator.IsStartupApproved([]));
        Assert.True(StartupRegistrationEvaluator.IsStartupApproved([0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00]));
        Assert.True(StartupRegistrationEvaluator.IsStartupApproved([0x06, 0x00, 0x00, 0x00]));
        Assert.False(StartupRegistrationEvaluator.IsStartupApproved([0x03, 0x00, 0x00, 0x00, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08]));
        Assert.False(StartupRegistrationEvaluator.IsStartupApproved([0x07, 0x00, 0x00, 0x00]));
    }

    [Fact]
    public void Evaluate_DetectsNotRegisteredDisabledStalePathAndActiveCurrentPath()
    {
        const string currentExe = @"C:\Apps\DSTouchMouse\DSTouchMouse.exe";
        byte[] enabledBytes = [0x02, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
        byte[] disabledBytes = [0x03, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];

        StartupRegistrationStatus missing = StartupRegistrationEvaluator.Evaluate(null, [], currentExe);
        Assert.Equal(StartupRegistrationState.NotRegistered, missing.State);

        StartupRegistrationStatus disabled = StartupRegistrationEvaluator.Evaluate($"\"{currentExe}\"", disabledBytes, currentExe);
        Assert.Equal(StartupRegistrationState.DisabledByWindows, disabled.State);
        Assert.NotNull(StartupRegistrationEvaluator.FormatDiagnosticsWarning(disabled));

        StartupRegistrationStatus stale = StartupRegistrationEvaluator.Evaluate(
            "\"C:\\Users\\Joao\\Downloads\\DSTouchMouse (1).exe\"",
            enabledBytes,
            currentExe);
        Assert.Equal(StartupRegistrationState.StalePath, stale.State);
        Assert.Equal(@"C:\Users\Joao\Downloads\DSTouchMouse (1).exe", stale.RegisteredPath);
        Assert.NotNull(StartupRegistrationEvaluator.FormatDiagnosticsWarning(stale));

        // Case-insensitive match with slashes normalized -> ActiveCurrentPath
        StartupRegistrationStatus active = StartupRegistrationEvaluator.Evaluate(
            "\"c:/apps/dstouchmouse/dstouchmouse.exe\"",
            enabledBytes,
            currentExe);
        Assert.Equal(StartupRegistrationState.ActiveCurrentPath, active.State);
        Assert.Null(StartupRegistrationEvaluator.FormatDiagnosticsWarning(active));
        Assert.Contains("Ativo", StartupRegistrationEvaluator.FormatDiagnosticsSummary(active), StringComparison.OrdinalIgnoreCase);
    }
}
