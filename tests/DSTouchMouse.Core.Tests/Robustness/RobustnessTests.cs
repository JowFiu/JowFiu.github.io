using DSTouchMouse.Core.Configuration;
using DSTouchMouse.Core.Gestures;
using DSTouchMouse.Core.Logging;
using DSTouchMouse.Core.Protocol;
using DSTouchMouse.Core.Tests.Protocol;
using Xunit;

namespace DSTouchMouse.Core.Tests.Robustness;

public sealed class RobustnessTests
{
    private static TimeSpan Ms(double ms) => TimeSpan.FromMilliseconds(ms);

    private static TouchPoint Finger(byte id, ushort x, ushort y) => new(true, id, x, y);

    [Fact]
    public void ControllerDisappearsMidGestureAndMidDrag_ResetReleasesAllButtonsAndNextSessionStartsClean()
    {
        var engine = new GestureEngine(Settings.Default);
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        // Start a TapDrag and move cursor mid-drag
        engine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 500, 500), TouchPoint.Inactive), actions);
        engine.ProcessFrame(new TouchFrame(Ms(50), TouchPoint.Inactive, TouchPoint.Inactive), actions);
        engine.ProcessFrame(new TouchFrame(Ms(120), Finger(2, 500, 500), TouchPoint.Inactive), actions);
        int startDrag = engine.ProcessFrame(new TouchFrame(Ms(150), Finger(2, 560, 500), TouchPoint.Inactive), actions);
        Assert.Equal(2, startDrag);
        Assert.Equal(GestureAction.ButtonDown(MouseButton.Left), actions[0]);
        Assert.True(engine.IsAnyButtonHeld);

        // Controller vanishes mid-drag!
        int resetCount = engine.Reset(actions);
        Assert.Equal(1, resetCount);
        Assert.Equal(GestureAction.ButtonUp(MouseButton.Left), actions[0]);
        Assert.False(engine.IsAnyButtonHeld);

        // Controller comes back with a finger far away -> zero jump, zero stray click
        int firstFrameBack = engine.ProcessFrame(new TouchFrame(Ms(5000), Finger(10, 1700, 900), TouchPoint.Inactive), actions);
        Assert.Equal(0, firstFrameBack);
        Assert.False(engine.IsAnyButtonHeld);

        // Also test disappearing mid-2-finger-scroll with physical right click held
        engine.ProcessFrame(new TouchFrame(Ms(5100), Finger(10, 1400, 400), Finger(11, 1500, 400), TouchpadClick: true), actions);
        Assert.True(engine.IsAnyButtonHeld);

        int resetCount2 = engine.Reset(actions);
        Assert.Equal(1, resetCount2);
        Assert.Equal(GestureAction.ButtonUp(MouseButton.Right), actions[0]);
        Assert.False(engine.IsAnyButtonHeld);
    }

    [Fact]
    public void SwitchUsbToBluetoothAndBack_ParsesAndDrivesGestureEngineWithoutJumpOrStuckButton()
    {
        var engine = new GestureEngine(Settings.Default);
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        // Active USB session holding physical click
        byte[] usb1 = DualSenseReportBuilder.BuildUsbReport(Finger(1, 400, 500), TouchPoint.Inactive, touchpadClick: true, counter: 1);
        Assert.Equal(ReportParseStatus.Success, DualSenseReportParser.TryParse(usb1, ConnectionType.Usb, out DualSenseReport rUsb1));
        int c1 = engine.ProcessFrame(rUsb1.ToTouchFrame(Ms(0)), actions);
        Assert.Equal(1, c1);
        Assert.Equal(GestureAction.ButtonDown(MouseButton.Left), actions[0]);

        // Unplug USB -> Reset releases Left button
        int resetUsb = engine.Reset(actions);
        Assert.Equal(1, resetUsb);
        Assert.Equal(GestureAction.ButtonUp(MouseButton.Left), actions[0]);

        // Reconnect over Bluetooth (0x31 with valid CRC) at completely different coordinates -> zero jump
        byte[] bt1 = DualSenseReportBuilder.BuildBluetoothFullReport(Finger(5, 1600, 800), TouchPoint.Inactive, counter: 10);
        Assert.Equal(ReportParseStatus.Success, DualSenseReportParser.TryParse(bt1, ConnectionType.Bluetooth, out DualSenseReport rBt1));
        Assert.Equal(0, engine.ProcessFrame(rBt1.ToTouchFrame(Ms(100)), actions));

        byte[] bt2 = DualSenseReportBuilder.BuildBluetoothFullReport(Finger(5, 1620, 800), TouchPoint.Inactive, counter: 11);
        Assert.Equal(ReportParseStatus.Success, DualSenseReportParser.TryParse(bt2, ConnectionType.Bluetooth, out DualSenseReport rBt2));
        int moveBt = engine.ProcessFrame(rBt2.ToTouchFrame(Ms(116)), actions);
        Assert.Equal(1, moveBt);
        Assert.Equal(GestureAction.Move(9, 0), actions[0]);

        // Switch back Bluetooth -> USB
        Assert.Equal(0, engine.Reset(actions));
        byte[] usb2 = DualSenseReportBuilder.BuildUsbReport(Finger(8, 200, 200), TouchPoint.Inactive, counter: 20);
        Assert.Equal(ReportParseStatus.Success, DualSenseReportParser.TryParse(usb2, ConnectionType.Usb, out DualSenseReport rUsb2));
        Assert.Equal(0, engine.ProcessFrame(rUsb2.ToTouchFrame(Ms(200)), actions));
        Assert.False(engine.IsAnyButtonHeld);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{ \"Version\": \"not-a-number\" }")]
    public void CorruptedSettingsPayloads_RecoverGracefullyWithBakAndDefaults(string corruptContent)
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"dstouchmouse-corrupt-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string settingsPath = Path.Combine(tempDir, "settings.json");

        try
        {
            File.WriteAllText(settingsPath, corruptContent);

            SettingsLoadResult result = SettingsStore.Load(settingsPath);

            Assert.True(result.WasCorrupted);
            Assert.Equal(Settings.Default.Sensitivity, result.Settings.Sensitivity);
            Assert.Equal($"{settingsPath}.bak", result.BackupPath);
            Assert.True(File.Exists(result.BackupPath));
            Assert.False(string.IsNullOrWhiteSpace(result.WarningMessage));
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
    public void UnwritableLogsDirectory_NeverThrowsAndFlagsWriteError()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"dstouchmouse-unwritable-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string blockerFile = Path.Combine(tempDir, "not-a-directory");

        try
        {
            // A regular file where the logger expects a directory triggers IOException on both Linux and Windows
            File.WriteAllText(blockerFile, "blocker");
            string impossibleLogDir = Path.Combine(blockerFile, "logs");

            var logger = new RollingFileLogger(impossibleLogDir);

            // Must NEVER throw
            logger.Info("Mensagem de teste sem permissão");
            logger.Warn("Aviso sem permissão");
            logger.Error("Erro sem permissão", new InvalidOperationException("simulado"));

            Assert.True(logger.HasWriteError);
            Assert.False(string.IsNullOrWhiteSpace(logger.LastWriteError));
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
    public void TwoControllersSimultaneously_SelectsDeterministicallyPrefersUsbAndFallsBackToSecond()
    {
        ControllerCandidate btDualSense = new(
            @"\\?\hid#{00001124-0000-1000-8000-00805f9b34fb}_bt_1",
            DualSenseConstants.VendorId,
            DualSenseConstants.DualSenseProductId,
            ConnectionType.Bluetooth);

        ControllerCandidate usbEdge = new(
            @"\\?\hid#vid_054c&pid_0df2_usb_1",
            DualSenseConstants.VendorId,
            DualSenseConstants.DualSenseEdgeProductId,
            ConnectionType.Usb);

        ControllerCandidate usbDualSense2 = new(
            @"\\?\hid#vid_054c&pid_0ce6_usb_2",
            DualSenseConstants.VendorId,
            DualSenseConstants.DualSenseProductId,
            ConnectionType.Usb);

        // Two controllers (BT + USB): prefers USB (index 1)
        ControllerCandidate[] mixed = [btDualSense, usbEdge];
        Assert.Equal(1, ControllerSelector.SelectPrimaryIndex(mixed));

        // While connected on BT, if USB appears alongside BT on read timeout -> should switch to USB
        Assert.True(ControllerSelector.ShouldSwitchToBetterConnection(
            ConnectionType.Bluetooth,
            btDualSense.DevicePath,
            mixed));

        // While connected on USB with 2 USB controllers -> stays on active USB controller
        ControllerCandidate[] twoUsb = [usbEdge, usbDualSense2];
        Assert.Equal(0, ControllerSelector.SelectPrimaryIndex(twoUsb));
        Assert.False(ControllerSelector.ShouldSwitchToBetterConnection(
            ConnectionType.Usb,
            usbEdge.DevicePath,
            twoUsb));

        // First USB disconnects while second stays -> signals switch and selects the remaining controller
        ControllerCandidate[] onlySecond = [usbDualSense2];
        Assert.True(ControllerSelector.ShouldSwitchToBetterConnection(
            ConnectionType.Usb,
            usbEdge.DevicePath,
            onlySecond));
        Assert.Equal(0, ControllerSelector.SelectPrimaryIndex(onlySecond));
    }
}
