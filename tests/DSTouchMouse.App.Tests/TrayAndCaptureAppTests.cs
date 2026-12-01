using DSTouchMouse.App.Hid;
using DSTouchMouse.App.SystemServices;
using DSTouchMouse.App.UI;
using DSTouchMouse.Core.Capture;
using DSTouchMouse.Core.Protocol;
using Xunit;

namespace DSTouchMouse.App.Tests;

public sealed class TrayAndCaptureAppTests
{
    [Fact]
    public void TrayIconFactory_CreatesValidIconsForActivePausedAndDisconnected()
    {
        using Icon active = TrayIconFactory.CreateIcon(TrayIconState.Active);
        using Icon paused = TrayIconFactory.CreateIcon(TrayIconState.Paused);
        using Icon disconnected = TrayIconFactory.CreateIcon(TrayIconState.Disconnected);

        Assert.Equal(32, active.Width);
        Assert.Equal(32, paused.Width);
        Assert.Equal(32, disconnected.Width);
    }

    [Fact]
    public void RawCaptureRecorder_RecordsAndProducesValidDscapFile()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"dstouchmouse-cap-{Guid.NewGuid():N}");

        try
        {
            using var recorder = new RawCaptureRecorder();
            string filePath = recorder.Start(tempDir, ConnectionType.Usb, TimeSpan.FromSeconds(10));

            byte[] report = new byte[DualSenseConstants.UsbInputReportLength];
            report[0] = DualSenseConstants.UsbInputReportId;
            report[1 + DualSenseConstants.Touch0PayloadOffset] = 0x80;
            report[1 + DualSenseConstants.Touch1PayloadOffset] = 0x80;

            recorder.RecordIfActive(report);
            recorder.RecordIfActive(report);
            recorder.Stop();

            Assert.False(recorder.IsRecording);
            Assert.True(File.Exists(filePath));

            DscapReplaySummary summary = DscapReplayer.ReplayFile(filePath);
            Assert.Equal(ConnectionType.Usb, summary.Header.Connection);
            Assert.Equal(2, summary.TotalRecords);
            Assert.Equal(2, summary.ValidReports);
            Assert.False(summary.AnyButtonStillHeld);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void AppPaths_ReturnsExpectedLocationsAndVersion120()
    {
        Assert.EndsWith("settings.json", AppPaths.SettingsFilePath, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith("logs", AppPaths.LogsDirectory, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith("captures", AppPaths.CapturesDirectory, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("1.2.0", AppPaths.GetAppVersion());
    }

    [Fact]
    public void ForegroundWindowMonitor_InspectsAndDisposesWithoutErrorOnWindows()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"dstouchmouse-fg-{Guid.NewGuid():N}");
        try
        {
            var logger = new DSTouchMouse.Core.Logging.RollingFileLogger(tempDir);
            using var monitor = new DSTouchMouse.App.Pause.ForegroundWindowMonitor(logger);
            monitor.Start();
            _ = monitor.InspectCurrentForegroundWindow();
            _ = monitor.GetCurrentForegroundExecutableName();
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void WindowsVirtualKeyboard_ResolveTabTipPath_PrefersExistingCommonProgramFilesThenX86ThenFallback()
    {
        string primaryExpected = Path.Combine(@"C:\Program Files\Common Files", "microsoft shared", "ink", "TabTip.exe");
        string secondaryExpected = Path.Combine(@"C:\Program Files (x86)\Common Files", "microsoft shared", "ink", "TabTip.exe");

        string primary = WindowsVirtualKeyboard.ResolveTabTipPath(
            @"C:\Program Files\Common Files",
            @"C:\Program Files (x86)\Common Files",
            path => string.Equals(path, primaryExpected, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(primaryExpected, primary);

        string secondary = WindowsVirtualKeyboard.ResolveTabTipPath(
            @"C:\Program Files\Common Files",
            @"C:\Program Files (x86)\Common Files",
            path => string.Equals(path, secondaryExpected, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(secondaryExpected, secondary);

        string fallback = WindowsVirtualKeyboard.ResolveTabTipPath(
            null,
            null,
            _ => false);
        Assert.Equal("TabTip.exe", fallback);
    }

    [Theory]
    [InlineData(0, 0, 0, 0, false)]
    [InlineData(100, 500, 100, 800, false)]
    [InlineData(100, 500, 900, 500, false)]
    [InlineData(0, 700, 1920, 1080, true)]
    public void WindowsVirtualKeyboard_IsRectVisible_MatchesNonEmptyArea(
        int left,
        int top,
        int right,
        int bottom,
        bool expected)
    {
        Assert.Equal(expected, WindowsVirtualKeyboard.IsRectVisible(left, top, right, bottom));
    }

    [Fact]
    public void SteamStatusInspector_InspectsWithoutErrorOnWindows()
    {
        DSTouchMouse.Core.Diagnostics.SteamCoexistenceState state = SteamStatusInspector.Inspect();
        Assert.True(Enum.IsDefined(state));
    }
}
