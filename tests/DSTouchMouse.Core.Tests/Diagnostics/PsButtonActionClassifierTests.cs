using DSTouchMouse.Core.Configuration;
using DSTouchMouse.Core.Diagnostics;
using Xunit;

namespace DSTouchMouse.Core.Tests.Diagnostics;

public sealed class PsButtonActionClassifierTests
{
    [Fact]
    public void Classify_WhenModeIsOff_AlwaysReturnsNone()
    {
        var nonSteamGame = new ForegroundProcessContext(
            HasWindow: true,
            IsOwnProcess: false,
            IsShellOrDesktop: false,
            IsSteamClientProcess: false,
            IsSteamGameProcess: false);
        var steamGame = nonSteamGame with { IsSteamGameProcess = true };

        Assert.Equal(PsButtonOutcome.None, PsButtonActionClassifier.Classify(in nonSteamGame, PsButtonActionMode.Off));
        Assert.Equal(PsButtonOutcome.None, PsButtonActionClassifier.Classify(in steamGame, PsButtonActionMode.Off));
    }

    [Fact]
    public void Classify_NoWindowOwnProcessOrShell_ReturnsNone()
    {
        var noWindow = new ForegroundProcessContext(false, false, false, false, false);
        var ownApp = new ForegroundProcessContext(true, true, false, false, false);
        var shell = new ForegroundProcessContext(true, false, true, false, false);

        Assert.Equal(PsButtonOutcome.None, PsButtonActionClassifier.Classify(in noWindow, PsButtonActionMode.MinimizeNonSteamNativeSteam));
        Assert.Equal(PsButtonOutcome.None, PsButtonActionClassifier.Classify(in ownApp, PsButtonActionMode.MinimizeNonSteamNativeSteam));
        Assert.Equal(PsButtonOutcome.None, PsButtonActionClassifier.Classify(in shell, PsButtonActionMode.MinimizeNonSteamNativeSteam));
        Assert.Equal(PsButtonOutcome.None, PsButtonActionClassifier.Classify(in shell, PsButtonActionMode.MinimizeNonSteamSendShiftTab));
    }

    [Fact]
    public void Classify_SteamClientOrBigPicture_ReturnsNone()
    {
        var steamClient = new ForegroundProcessContext(
            HasWindow: true,
            IsOwnProcess: false,
            IsShellOrDesktop: false,
            IsSteamClientProcess: true,
            IsSteamGameProcess: false);

        Assert.Equal(PsButtonOutcome.None, PsButtonActionClassifier.Classify(in steamClient, PsButtonActionMode.MinimizeNonSteamNativeSteam));
        Assert.Equal(PsButtonOutcome.None, PsButtonActionClassifier.Classify(in steamClient, PsButtonActionMode.MinimizeNonSteamSendShiftTab));
    }

    [Fact]
    public void Classify_SteamGame_RespectsNativeSteamVsSendShiftTabMode()
    {
        var steamGame = new ForegroundProcessContext(
            HasWindow: true,
            IsOwnProcess: false,
            IsShellOrDesktop: false,
            IsSteamClientProcess: false,
            IsSteamGameProcess: true);

        Assert.Equal(
            PsButtonOutcome.LeaveSteamNativeOverlay,
            PsButtonActionClassifier.Classify(in steamGame, PsButtonActionMode.MinimizeNonSteamNativeSteam));
        Assert.Equal(
            PsButtonOutcome.SendSteamOverlayShortcut,
            PsButtonActionClassifier.Classify(in steamGame, PsButtonActionMode.MinimizeNonSteamSendShiftTab));
    }

    [Fact]
    public void Classify_NonSteamGameOrApp_MinimizesWindowInBothActiveModes()
    {
        var nonSteamGame = new ForegroundProcessContext(
            HasWindow: true,
            IsOwnProcess: false,
            IsShellOrDesktop: false,
            IsSteamClientProcess: false,
            IsSteamGameProcess: false);

        Assert.Equal(
            PsButtonOutcome.MinimizeWindow,
            PsButtonActionClassifier.Classify(in nonSteamGame, PsButtonActionMode.MinimizeNonSteamNativeSteam));
        Assert.Equal(
            PsButtonOutcome.MinimizeWindow,
            PsButtonActionClassifier.Classify(in nonSteamGame, PsButtonActionMode.MinimizeNonSteamSendShiftTab));
    }

    [Theory]
    [InlineData("steam.exe", true)]
    [InlineData("STEAM", true)]
    [InlineData(@"C:\Program Files (x86)\Steam\steamwebhelper.exe", true)]
    [InlineData("GameOverlayUI.exe", true)]
    [InlineData("SkyrimSE.exe", false)]
    [InlineData("steamcmd.exe", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsSteamClientProcessName_MatchesOnlySteamClientExecutables(string? processName, bool expected)
    {
        Assert.Equal(expected, PsButtonActionClassifier.IsSteamClientProcessName(processName));
    }

    [Theory]
    [InlineData("Progman", "explorer.exe", true)]
    [InlineData("WorkerW", "something.exe", true)]
    [InlineData("Shell_TrayWnd", null, true)]
    [InlineData("Shell_SecondaryTrayWnd", null, true)]
    [InlineData("CabinetWClass", @"C:\Windows\explorer.exe", true)]
    [InlineData("Windows.UI.Core.CoreWindow", "StartMenuExperienceHost.exe", true)]
    [InlineData("Windows.UI.Core.CoreWindow", "ShellExperienceHost.exe", true)]
    [InlineData("Windows.UI.Core.CoreWindow", "SearchHost.exe", true)]
    [InlineData("Skyrim Special Edition", "SkyrimSE.exe", false)]
    [InlineData("ApplicationFrameWindow", "ApplicationFrameHost.exe", false)]
    [InlineData(null, null, false)]
    public void IsShellOrDesktopWindow_IdentifiesWindowsShellSafely(string? className, string? processName, bool expected)
    {
        Assert.Equal(expected, PsButtonActionClassifier.IsShellOrDesktopWindow(className, processName));
    }

    [Theory]
    [InlineData(@"C:\Program Files (x86)\Steam\steamapps\common\Skyrim Special Edition\SkyrimSE.exe", true)]
    [InlineData(@"D:\SteamLibrary\SteamApps\Common\Hades\Hades.exe", true)]
    [InlineData("/games/steamapps/common/Portal2/portal2.exe", true)]
    [InlineData(@"C:\Program Files\Epic Games\Fortnite\FortniteClient.exe", false)]
    [InlineData(@"D:\Games\Cyberpunk\bin\x64\Cyberpunk2077.exe", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsSteamLibraryPath_DetectsSteamAppsCommonCaseInsensitively(string? path, bool expected)
    {
        Assert.Equal(expected, PsButtonActionClassifier.IsSteamLibraryPath(path));
    }

    [Theory]
    [InlineData(@"C:\Program Files (x86)\Steam\GameOverlayRenderer64.dll", true)]
    [InlineData("GameOverlayRenderer.dll", true)]
    [InlineData(@"D:\SteamLibrary\steamapps\common\Skyrim\steam_api64.dll", true)]
    [InlineData("steam_api.dll", true)]
    [InlineData("kernel32.dll", false)]
    [InlineData(@"C:\Games\d3d11.dll", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsSteamGameModuleName_DetectsOverlayAndSteamApiModulesCrossPlatform(string? modulePath, bool expected)
    {
        Assert.Equal(expected, PsButtonActionClassifier.IsSteamGameModuleName(modulePath));
    }
}
