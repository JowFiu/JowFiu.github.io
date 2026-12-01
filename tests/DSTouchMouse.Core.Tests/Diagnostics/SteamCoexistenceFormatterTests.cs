using DSTouchMouse.Core.Diagnostics;
using Xunit;

namespace DSTouchMouse.Core.Tests.Diagnostics;

public sealed class SteamCoexistenceFormatterTests
{
    [Fact]
    public void FormatDiagnosticsSummaryAndMessage_NotRunning_HasNoWarning()
    {
        Assert.Equal("Fechada", SteamCoexistenceFormatter.FormatDiagnosticsSummary(SteamCoexistenceState.NotRunning, false));
        Assert.Null(SteamCoexistenceFormatter.FormatDiagnosticsMessage(SteamCoexistenceState.NotRunning, false));
    }

    [Fact]
    public void FormatDiagnosticsSummaryAndMessage_RunningNormal_ReflectsPauseSetting()
    {
        string activeSummary = SteamCoexistenceFormatter.FormatDiagnosticsSummary(SteamCoexistenceState.RunningNormal, pauseWhenSteamRunning: false);
        string? activeMessage = SteamCoexistenceFormatter.FormatDiagnosticsMessage(SteamCoexistenceState.RunningNormal, pauseWhenSteamRunning: false);

        Assert.Contains("ativo", activeSummary, StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(activeMessage);
        Assert.Contains("Layout da área de trabalho", activeMessage, StringComparison.Ordinal);

        string pausedSummary = SteamCoexistenceFormatter.FormatDiagnosticsSummary(SteamCoexistenceState.RunningNormal, pauseWhenSteamRunning: true);
        string? pausedMessage = SteamCoexistenceFormatter.FormatDiagnosticsMessage(SteamCoexistenceState.RunningNormal, pauseWhenSteamRunning: true);

        Assert.Contains("pausado", pausedSummary, StringComparison.OrdinalIgnoreCase);
        Assert.Null(pausedMessage);
    }

    [Fact]
    public void FormatDiagnosticsSummaryAndMessage_RunningElevated_WarnsAboutUipi()
    {
        string summary = SteamCoexistenceFormatter.FormatDiagnosticsSummary(SteamCoexistenceState.RunningElevated, pauseWhenSteamRunning: false);
        string? message = SteamCoexistenceFormatter.FormatDiagnosticsMessage(SteamCoexistenceState.RunningElevated, pauseWhenSteamRunning: false);

        Assert.Contains("Administrador", summary, StringComparison.Ordinal);
        Assert.NotNull(message);
        Assert.Contains("UIPI", message, StringComparison.Ordinal);
        Assert.Contains("Executar como administrador", message, StringComparison.Ordinal);
    }

    [Fact]
    public void SteamSetupGuideTextPtBr_ContainsDesktopLayoutDisableSteps()
    {
        Assert.Contains("Layout da área de trabalho", SteamCoexistenceFormatter.SteamSetupGuideTextPtBr, StringComparison.Ordinal);
        Assert.Contains("Desativar Entrada Steam", SteamCoexistenceFormatter.SteamSetupGuideTextPtBr, StringComparison.Ordinal);
        Assert.Contains("Executar como administrador", SteamCoexistenceFormatter.SteamSetupGuideTextPtBr, StringComparison.Ordinal);
    }
}
