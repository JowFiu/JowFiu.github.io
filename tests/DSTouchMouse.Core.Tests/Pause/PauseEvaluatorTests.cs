using DSTouchMouse.Core.Configuration;
using DSTouchMouse.Core.Pause;
using Xunit;

namespace DSTouchMouse.Core.Tests.Pause;

public sealed class PauseEvaluatorTests
{
    [Fact]
    public void Evaluate_NoSignals_IsActive()
    {
        PauseReason reasons = PauseEvaluator.Evaluate(default, Settings.Default);

        Assert.Equal(PauseReason.None, reasons);
        Assert.False(PauseEvaluator.IsPaused(reasons));
        Assert.Equal("Ativo", PauseEvaluator.FormatStatusPtBr(reasons));
    }

    [Fact]
    public void Evaluate_CombinesMultipleReasonsAndRespectsSettingsToggles()
    {
        var signals = new PauseSignals(
            IsManualPaused: true,
            IsFullscreenForeground: true,
            IsAlwaysPauseProcessRunning: true,
            IsSteamRunning: true,
            IsDs4WindowsRunning: true,
            IsSessionLocked: true,
            IsSystemSuspended: true);

        // Default: PauseInFullscreen=true, PauseWhenSteamRunning=true, PauseWhenDs4WindowsRunning=false
        PauseReason defaultReasons = PauseEvaluator.Evaluate(in signals, Settings.Default);

        Assert.True(PauseEvaluator.IsPaused(defaultReasons));
        Assert.True(defaultReasons.HasFlag(PauseReason.Manual));
        Assert.True(defaultReasons.HasFlag(PauseReason.FullscreenApp));
        Assert.True(defaultReasons.HasFlag(PauseReason.AlwaysPauseProcess));
        Assert.True(defaultReasons.HasFlag(PauseReason.SteamRunning));
        Assert.False(defaultReasons.HasFlag(PauseReason.Ds4WindowsRunning));
        Assert.True(defaultReasons.HasFlag(PauseReason.SessionLocked));
        Assert.True(defaultReasons.HasFlag(PauseReason.SystemSuspended));

        string formatted = PauseEvaluator.FormatStatusPtBr(defaultReasons);
        Assert.Contains("Manual", formatted, StringComparison.Ordinal);
        Assert.Contains("Steam aberta", formatted, StringComparison.Ordinal);

        // Enabling DS4Windows pause and disabling Steam/Fullscreen pause
        Settings custom = Settings.Default with
        {
            PauseInFullscreen = false,
            PauseWhenSteamRunning = false,
            PauseWhenDs4WindowsRunning = true,
        };

        PauseReason customReasons = PauseEvaluator.Evaluate(in signals, custom);
        Assert.False(customReasons.HasFlag(PauseReason.FullscreenApp));
        Assert.False(customReasons.HasFlag(PauseReason.SteamRunning));
        Assert.True(customReasons.HasFlag(PauseReason.Ds4WindowsRunning));
    }

    [Fact]
    public void InspectProcesses_MatchesSteamDs4WindowsAndAlwaysPauseForCaseInsensitively()
    {
        Settings settings = Settings.Default with { AlwaysPauseFor = ["Cyberpunk2077.exe", "notepad"] };
        string[] processes = ["explorer", "STEAM.EXE", @"C:\Tools\DS4Windows.exe", "cyberpunk2077"];

        var result = PauseEvaluator.InspectProcesses(processes, settings);

        Assert.True(result.IsSteamRunning);
        Assert.True(result.IsDs4WindowsRunning);
        Assert.True(result.IsAlwaysPauseProcessRunning);
    }
}
