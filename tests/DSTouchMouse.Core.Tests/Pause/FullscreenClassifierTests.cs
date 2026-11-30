using DSTouchMouse.Core.Pause;
using Xunit;

namespace DSTouchMouse.Core.Tests.Pause;

public sealed class FullscreenClassifierTests
{
    private static readonly ScreenRect PrimaryMonitor = new(0, 0, 1920, 1080);
    private static readonly ScreenRect LeftSecondaryMonitor = new(-1920, 0, 0, 1080);
    private static readonly ScreenRect RightSecondaryMonitor = new(1920, 0, 4480, 1440);

    [Fact]
    public void IsFullscreen_ExclusiveAndBorderlessWindowedOnPrimaryMonitor_ReturnsTrue()
    {
        var exclusiveGame = new ForegroundWindowInfo(
            WindowRect: new ScreenRect(0, 0, 1920, 1080),
            MonitorRect: PrimaryMonitor,
            ClassName: "UnrealWindow",
            ProcessName: "EldenRing.exe",
            ProcessId: 4000,
            CurrentAppProcessId: 1000);

        var borderlessWithShadow = new ForegroundWindowInfo(
            WindowRect: new ScreenRect(-1, -1, 1921, 1081),
            MonitorRect: PrimaryMonitor,
            ClassName: "UnityWndClass",
            ProcessName: "HollowKnight.exe",
            ProcessId: 4001,
            CurrentAppProcessId: 1000);

        var borderlessWith1PxRounding = new ForegroundWindowInfo(
            WindowRect: new ScreenRect(1, 1, 1919, 1079),
            MonitorRect: PrimaryMonitor,
            ClassName: "SDL_app",
            ProcessName: "Hades.exe",
            ProcessId: 4002,
            CurrentAppProcessId: 1000);

        Assert.True(FullscreenClassifier.IsFullscreen(in exclusiveGame));
        Assert.True(FullscreenClassifier.IsFullscreen(in borderlessWithShadow));
        Assert.True(FullscreenClassifier.IsFullscreen(in borderlessWith1PxRounding));
    }

    [Fact]
    public void IsFullscreen_MultiMonitorLeftNegativeAndRightOffset_ReturnsTrue()
    {
        var leftMonitorGame = new ForegroundWindowInfo(
            WindowRect: LeftSecondaryMonitor,
            MonitorRect: LeftSecondaryMonitor,
            ClassName: "GameWindow",
            ProcessName: "Cyberpunk2077.exe",
            ProcessId: 5000,
            CurrentAppProcessId: 1000);

        var rightMonitorGame = new ForegroundWindowInfo(
            WindowRect: RightSecondaryMonitor,
            MonitorRect: RightSecondaryMonitor,
            ClassName: "GameWindow",
            ProcessName: "Witcher3.exe",
            ProcessId: 5001,
            CurrentAppProcessId: 1000);

        Assert.True(FullscreenClassifier.IsFullscreen(in leftMonitorGame));
        Assert.True(FullscreenClassifier.IsFullscreen(in rightMonitorGame));
    }

    [Fact]
    public void IsFullscreen_NormalWindowAndMaximizedWindowAboveTaskbar_ReturnsFalse()
    {
        var normalWindow = new ForegroundWindowInfo(
            WindowRect: new ScreenRect(100, 100, 1400, 900),
            MonitorRect: PrimaryMonitor,
            ClassName: "Notepad",
            ProcessName: "notepad.exe",
            ProcessId: 2000,
            CurrentAppProcessId: 1000);

        // Maximized above a 40px Windows taskbar covers work area (0..1040), not full monitor (0..1080)
        var maximizedWithTaskbar = new ForegroundWindowInfo(
            WindowRect: new ScreenRect(0, 0, 1920, 1040),
            MonitorRect: PrimaryMonitor,
            ClassName: "Chrome_WidgetWin_1",
            ProcessName: "chrome.exe",
            ProcessId: 2001,
            CurrentAppProcessId: 1000);

        Assert.False(FullscreenClassifier.IsFullscreen(in normalWindow));
        Assert.False(FullscreenClassifier.IsFullscreen(in maximizedWithTaskbar));
    }

    [Theory]
    [InlineData("Progman", "explorer.exe")]
    [InlineData("WorkerW", "explorer.exe")]
    [InlineData("Shell_TrayWnd", "explorer.exe")]
    [InlineData("CabinetWClass", "explorer.exe")]
    [InlineData("WindowsForms10.Window", "DSTouchMouse.exe")]
    [InlineData("Windows.UI.Core.CoreWindow", "SearchHost.exe")]
    public void IsFullscreen_DesktopExplorerAndOwnApp_AreExcluded(string className, string processName)
    {
        var window = new ForegroundWindowInfo(
            WindowRect: PrimaryMonitor,
            MonitorRect: PrimaryMonitor,
            ClassName: className,
            ProcessName: processName,
            ProcessId: 3000,
            CurrentAppProcessId: 1000);

        Assert.False(FullscreenClassifier.IsFullscreen(in window));
    }

    [Fact]
    public void IsFullscreen_OwnPidMinimizedInvisibleOrCloaked_ReturnsFalse()
    {
        var ownPid = new ForegroundWindowInfo(PrimaryMonitor, PrimaryMonitor, "Any", "app.exe", ProcessId: 1000, CurrentAppProcessId: 1000);
        var minimized = new ForegroundWindowInfo(PrimaryMonitor, PrimaryMonitor, "Game", "game.exe", 2000, 1000, IsMinimized: true);
        var invisible = new ForegroundWindowInfo(PrimaryMonitor, PrimaryMonitor, "Game", "game.exe", 2000, 1000, IsVisible: false);
        var cloaked = new ForegroundWindowInfo(PrimaryMonitor, PrimaryMonitor, "Game", "game.exe", 2000, 1000, IsCloaked: true);

        Assert.False(FullscreenClassifier.IsFullscreen(in ownPid));
        Assert.False(FullscreenClassifier.IsFullscreen(in minimized));
        Assert.False(FullscreenClassifier.IsFullscreen(in invisible));
        Assert.False(FullscreenClassifier.IsFullscreen(in cloaked));
    }
}
