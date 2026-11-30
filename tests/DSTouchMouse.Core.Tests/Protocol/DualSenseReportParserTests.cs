using System.Buffers.Binary;
using DSTouchMouse.Core.Protocol;
using Xunit;

namespace DSTouchMouse.Core.Tests.Protocol;

public sealed class DualSenseReportParserTests
{
    [Theory]
    [InlineData(0x054C, 0x0CE6, true)]
    [InlineData(0x054C, 0x0DF2, true)]
    [InlineData(0x054C, 0x09CC, false)]
    [InlineData(0x045E, 0x0CE6, false)]
    public void IsSupportedDevice_FiltersDualSenseAndDualSenseEdgeOnly(int vid, int pid, bool expected)
    {
        Assert.Equal(expected, DualSenseConstants.IsSupportedDevice(vid, pid));
    }

    [Theory]
    [InlineData(64, null, ConnectionType.Usb)]
    [InlineData(78, null, ConnectionType.Bluetooth)]
    [InlineData(64, @"\\?\hid#{00001124-0000-1000-8000-00805f9b34fb}_vid&0002054c_pid&0ce6", ConnectionType.Bluetooth)]
    [InlineData(78, @"\\?\hid#{00001124-0000-1000-8000-00805F9B34FB}_vid&0002054c_pid&0df2", ConnectionType.Bluetooth)]
    [InlineData(32, null, ConnectionType.Unknown)]
    public void DetectConnectionType_HandlesLengthAndBluetoothGuid(int length, string? path, ConnectionType expected)
    {
        Assert.Equal(expected, DualSenseConstants.DetectConnectionType(length, path));
    }

    [Fact]
    public void TryParse_Usb_ZeroFingersAndDischargingBattery()
    {
        byte[] report = DualSenseReportBuilder.BuildUsbReport(
            TouchPoint.Inactive,
            TouchPoint.Inactive,
            batteryLevel: 5,
            chargeState: 0,
            counter: 1);

        ReportParseStatus status = DualSenseReportParser.TryParse(report, ConnectionType.Usb, out DualSenseReport parsed);

        Assert.Equal(ReportParseStatus.Success, status);
        Assert.Equal(ConnectionType.Usb, parsed.Connection);
        Assert.Equal(0, parsed.ActiveTouchCount);
        Assert.False(parsed.Touch0.IsActive);
        Assert.False(parsed.Touch1.IsActive);
        Assert.False(parsed.PsButton);
        Assert.False(parsed.TouchpadClick);
        Assert.False(parsed.MuteButton);
        Assert.Equal(BatteryChargeState.Discharging, parsed.Battery.State);
        Assert.Equal((byte)55, parsed.Battery.Percentage);
        Assert.Equal((byte)1, parsed.Counter);
    }

    [Fact]
    public void TryParse_Bluetooth_V1ReferenceVector_MatchesExactCrc32()
    {
        byte[] report = DualSenseReportBuilder.BuildBluetoothFullReport(
            TouchPoint.Inactive,
            TouchPoint.Inactive,
            batteryLevel: 5,
            chargeState: 0,
            counter: 1,
            sequenceTag: 0x02);

        uint crc = BinaryPrimitives.ReadUInt32LittleEndian(report.AsSpan(74, 4));
        Assert.Equal(0x3B511D66u, crc);

        ReportParseStatus status = DualSenseReportParser.TryParse(report, ConnectionType.Bluetooth, out DualSenseReport parsed);

        Assert.Equal(ReportParseStatus.Success, status);
        Assert.Equal(ConnectionType.Bluetooth, parsed.Connection);
        Assert.Equal(0, parsed.ActiveTouchCount);
        Assert.Equal(BatteryChargeState.Discharging, parsed.Battery.State);
        Assert.Equal((byte)55, parsed.Battery.Percentage);
    }

    [Theory]
    [InlineData(ConnectionType.Usb)]
    [InlineData(ConnectionType.Bluetooth)]
    public void TryParse_OneFingerAtOrigin_WithTouchpadClickAndChargingBattery(ConnectionType connection)
    {
        var t0 = new TouchPoint(true, 12, 0, 0);
        var t1 = new TouchPoint(false, 13, 0, 0);
        byte[] report = BuildReport(connection, t0, t1, touchpadClick: true, batteryLevel: 8, chargeState: 1, counter: 2);

        if (connection == ConnectionType.Bluetooth)
        {
            Assert.Equal(0xAB146B8Fu, BinaryPrimitives.ReadUInt32LittleEndian(report.AsSpan(74, 4)));
        }

        ReportParseStatus status = DualSenseReportParser.TryParse(report, connection, out DualSenseReport parsed);

        Assert.Equal(ReportParseStatus.Success, status);
        Assert.Equal(1, parsed.ActiveTouchCount);
        Assert.Equal(t0, parsed.Touch0);
        Assert.Equal(t1, parsed.Touch1);
        Assert.False(parsed.PsButton);
        Assert.True(parsed.TouchpadClick);
        Assert.False(parsed.MuteButton);
        Assert.Equal(BatteryChargeState.Charging, parsed.Battery.State);
        Assert.Equal((byte)85, parsed.Battery.Percentage);
    }

    [Theory]
    [InlineData(ConnectionType.Usb)]
    [InlineData(ConnectionType.Bluetooth)]
    public void TryParse_TwoFingersAtMaxBounds_WithPsMuteAndFullBattery(ConnectionType connection)
    {
        var t0 = new TouchPoint(true, 42, 1919, 1079);
        var t1 = new TouchPoint(true, 43, 960, 540);
        byte[] report = BuildReport(connection, t0, t1, ps: true, mute: true, batteryLevel: 10, chargeState: 2, counter: 3);

        if (connection == ConnectionType.Bluetooth)
        {
            Assert.Equal(0xDF5ABB0Bu, BinaryPrimitives.ReadUInt32LittleEndian(report.AsSpan(74, 4)));
        }

        ReportParseStatus status = DualSenseReportParser.TryParse(report, connection, out DualSenseReport parsed);

        Assert.Equal(ReportParseStatus.Success, status);
        Assert.Equal(2, parsed.ActiveTouchCount);
        Assert.Equal(t0, parsed.Touch0);
        Assert.Equal(t1, parsed.Touch1);
        Assert.True(parsed.PsButton);
        Assert.False(parsed.TouchpadClick);
        Assert.True(parsed.MuteButton);
        Assert.Equal(BatteryChargeState.Full, parsed.Battery.State);
        Assert.Equal((byte)100, parsed.Battery.Percentage);
    }

    [Theory]
    [InlineData(ConnectionType.Usb)]
    [InlineData(ConnectionType.Bluetooth)]
    public void TryParse_ChangingTrackingId_InactiveTouchPreservesCoords_AllButtonsAndUnknownBattery(ConnectionType connection)
    {
        var t0 = new TouchPoint(true, 44, 500, 300);
        var t1 = new TouchPoint(false, 43, 960, 540);
        byte[] report = BuildReport(connection, t0, t1, ps: true, touchpadClick: true, mute: true, batteryLevel: 15, chargeState: 3, counter: 4);

        if (connection == ConnectionType.Bluetooth)
        {
            Assert.Equal(0xAF55AB60u, BinaryPrimitives.ReadUInt32LittleEndian(report.AsSpan(74, 4)));
        }

        ReportParseStatus status = DualSenseReportParser.TryParse(report, connection, out DualSenseReport parsed);

        Assert.Equal(ReportParseStatus.Success, status);
        Assert.Equal(1, parsed.ActiveTouchCount);
        Assert.Equal((byte)44, parsed.Touch0.TrackingId);
        Assert.Equal((ushort)500, parsed.Touch0.X);
        Assert.Equal((ushort)300, parsed.Touch0.Y);
        Assert.False(parsed.Touch1.IsActive);
        Assert.Equal((byte)43, parsed.Touch1.TrackingId);
        Assert.Equal((ushort)960, parsed.Touch1.X);
        Assert.Equal((ushort)540, parsed.Touch1.Y);
        Assert.True(parsed.PsButton);
        Assert.True(parsed.TouchpadClick);
        Assert.True(parsed.MuteButton);
        Assert.Equal(BatteryChargeState.Unknown, parsed.Battery.State);
        Assert.Null(parsed.Battery.Percentage);
    }

    [Theory]
    [InlineData(ConnectionType.Usb, true, false, false, false)]
    [InlineData(ConnectionType.Usb, false, true, false, false)]
    [InlineData(ConnectionType.Usb, false, false, true, false)]
    [InlineData(ConnectionType.Usb, false, false, false, true)]
    [InlineData(ConnectionType.Usb, true, true, true, true)]
    [InlineData(ConnectionType.Bluetooth, true, false, false, false)]
    [InlineData(ConnectionType.Bluetooth, false, true, false, false)]
    [InlineData(ConnectionType.Bluetooth, false, false, true, false)]
    [InlineData(ConnectionType.Bluetooth, false, false, false, true)]
    [InlineData(ConnectionType.Bluetooth, true, true, true, true)]
    public void TryParse_VirtualKeyboardShortcutButtons_DecodedCorrectlyAndForwardedToTouchFrame(
        ConnectionType connection,
        bool square,
        bool cross,
        bool l1,
        bool r1)
    {
        byte[] report = connection == ConnectionType.Usb
            ? DualSenseReportBuilder.BuildUsbReport(
                TouchPoint.Inactive,
                TouchPoint.Inactive,
                square: square,
                cross: cross,
                l1: l1,
                r1: r1)
            : DualSenseReportBuilder.BuildBluetoothFullReport(
                TouchPoint.Inactive,
                TouchPoint.Inactive,
                square: square,
                cross: cross,
                l1: l1,
                r1: r1);

        ReportParseStatus status = DualSenseReportParser.TryParse(report, connection, out DualSenseReport parsed);

        Assert.Equal(ReportParseStatus.Success, status);
        Assert.Equal(square, parsed.SquareButton);
        Assert.Equal(cross, parsed.CrossButton);
        Assert.Equal(l1, parsed.L1Button);
        Assert.Equal(r1, parsed.R1Button);

        var frame = parsed.ToTouchFrame(TimeSpan.FromMilliseconds(42));
        Assert.Equal(square, frame.SquareButton);
        Assert.Equal(cross, frame.CrossButton);
        Assert.Equal(l1, frame.L1Button);
        Assert.Equal(r1, frame.R1Button);
    }

    [Theory]
    [InlineData(0, 0, BatteryChargeState.Discharging, (byte)5)]
    [InlineData(0, 9, BatteryChargeState.Discharging, (byte)95)]
    [InlineData(0, 10, BatteryChargeState.Discharging, (byte)100)]
    [InlineData(0, 15, BatteryChargeState.Discharging, (byte)100)]
    [InlineData(1, 0, BatteryChargeState.Charging, (byte)5)]
    [InlineData(1, 10, BatteryChargeState.Charging, (byte)100)]
    [InlineData(2, 0, BatteryChargeState.Full, (byte)100)]
    [InlineData(4, 5, BatteryChargeState.Unknown, null)]
    public void TryParse_BatteryFormula_MatchesAllStatesAndClamping(
        byte chargeState,
        byte level,
        BatteryChargeState expectedState,
        byte? expectedPercentage)
    {
        byte[] report = DualSenseReportBuilder.BuildUsbReport(
            TouchPoint.Inactive,
            TouchPoint.Inactive,
            batteryLevel: level,
            chargeState: chargeState);

        ReportParseStatus status = DualSenseReportParser.TryParse(report, ConnectionType.Usb, out DualSenseReport parsed);

        Assert.Equal(ReportParseStatus.Success, status);
        Assert.Equal(expectedState, parsed.Battery.State);
        Assert.Equal(expectedPercentage, parsed.Battery.Percentage);
    }

    [Fact]
    public void TryParse_BluetoothInvalidCrc_ReturnsInvalidCrcAndDiscardsReport()
    {
        byte[] report = DualSenseReportBuilder.BuildBluetoothFullReport(
            new TouchPoint(true, 5, 100, 200),
            TouchPoint.Inactive,
            batteryLevel: 5,
            chargeState: 0,
            counter: 5,
            corruptCrc: true);

        Assert.Equal(0x2568C1C9u, BinaryPrimitives.ReadUInt32LittleEndian(report.AsSpan(74, 4)));

        ReportParseStatus status = DualSenseReportParser.TryParse(report, ConnectionType.Bluetooth, out DualSenseReport parsed);

        Assert.Equal(ReportParseStatus.InvalidCrc, status);
        Assert.Equal(default, parsed);
    }

    [Theory]
    [InlineData(78)]
    [InlineData(10)]
    [InlineData(1)]
    public void TryParse_BluetoothSimpleMode0x01_DetectedByReportIdRegardlessOfBufferLength(int bufferLength)
    {
        byte[] report = DualSenseReportBuilder.BuildBluetoothSimpleReport(bufferLength);

        ReportParseStatus status = DualSenseReportParser.TryParse(report, ConnectionType.Bluetooth, out DualSenseReport parsed);

        Assert.Equal(ReportParseStatus.BluetoothSimpleMode, status);
        Assert.Equal(default, parsed);
    }

    [Fact]
    public void TryParse_InvalidInputs_ReturnExpectedErrorStatus()
    {
        Assert.Equal(ReportParseStatus.BufferTooShort, DualSenseReportParser.TryParse([], ConnectionType.Usb, out _));
        Assert.Equal(ReportParseStatus.BufferTooShort, DualSenseReportParser.TryParse(new byte[63] { 0x01, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, ConnectionType.Usb, out _));

        byte[] shortBt = new byte[77];
        shortBt[0] = 0x31;
        Assert.Equal(ReportParseStatus.BufferTooShort, DualSenseReportParser.TryParse(shortBt, ConnectionType.Bluetooth, out _));

        byte[] badUsbId = new byte[64];
        badUsbId[0] = 0x31;
        Assert.Equal(ReportParseStatus.UnsupportedReportId, DualSenseReportParser.TryParse(badUsbId, ConnectionType.Usb, out _));

        byte[] badBtId = new byte[78];
        badBtId[0] = 0x32;
        Assert.Equal(ReportParseStatus.UnsupportedReportId, DualSenseReportParser.TryParse(badBtId, ConnectionType.Bluetooth, out _));

        Assert.Equal(ReportParseStatus.UnsupportedConnection, DualSenseReportParser.TryParse(new byte[64], ConnectionType.Unknown, out _));
    }

    [Fact]
    public void TryParse_ZeroHeapAllocations_OverTenThousandUsbAndBluetoothReports()
    {
        byte[] usb = DualSenseReportBuilder.BuildUsbReport(
            new TouchPoint(true, 1, 500, 400),
            new TouchPoint(true, 2, 1200, 600),
            ps: true,
            touchpadClick: true,
            mute: true);

        byte[] bt = DualSenseReportBuilder.BuildBluetoothFullReport(
            new TouchPoint(true, 1, 500, 400),
            new TouchPoint(true, 2, 1200, 600),
            ps: true,
            touchpadClick: true,
            mute: true);

        // Warm up JIT
        DualSenseReportParser.TryParse(usb, ConnectionType.Usb, out _);
        DualSenseReportParser.TryParse(bt, ConnectionType.Bluetooth, out _);

        long before = GC.GetAllocatedBytesForCurrentThread();
        int checksum = 0;

        for (int i = 0; i < 10_000; i++)
        {
            if (DualSenseReportParser.TryParse(usb, ConnectionType.Usb, out DualSenseReport parsedUsb) == ReportParseStatus.Success)
            {
                checksum += parsedUsb.Touch0.X;
            }

            if (DualSenseReportParser.TryParse(bt, ConnectionType.Bluetooth, out DualSenseReport parsedBt) == ReportParseStatus.Success)
            {
                checksum += parsedBt.Touch1.Y;
            }
        }

        long after = GC.GetAllocatedBytesForCurrentThread();

        Assert.True(checksum > 0);
        Assert.Equal(0L, after - before);
    }

    private static byte[] BuildReport(
        ConnectionType connection,
        TouchPoint touch0,
        TouchPoint touch1,
        bool ps = false,
        bool touchpadClick = false,
        bool mute = false,
        byte batteryLevel = 5,
        byte chargeState = 0,
        byte counter = 0) =>
        connection == ConnectionType.Usb
            ? DualSenseReportBuilder.BuildUsbReport(touch0, touch1, ps, touchpadClick, mute, batteryLevel, chargeState, counter)
            : DualSenseReportBuilder.BuildBluetoothFullReport(touch0, touch1, ps, touchpadClick, mute, batteryLevel, chargeState, counter);
}
