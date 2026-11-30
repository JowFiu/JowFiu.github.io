using System.Buffers.Binary;
using System.IO.Hashing;

namespace DSTouchMouse.Core.Protocol;

public static class DualSenseReportParser
{
    public static ReportParseStatus TryParse(
        ReadOnlySpan<byte> report,
        ConnectionType connection,
        out DualSenseReport parsed)
    {
        parsed = default;

        if (report.IsEmpty)
        {
            return ReportParseStatus.BufferTooShort;
        }

        byte reportId = report[0];
        int payloadOffset;

        switch (connection)
        {
            case ConnectionType.Usb:
                if (reportId != DualSenseConstants.UsbInputReportId)
                {
                    return ReportParseStatus.UnsupportedReportId;
                }

                if (report.Length < DualSenseConstants.UsbInputReportLength)
                {
                    return ReportParseStatus.BufferTooShort;
                }

                payloadOffset = DualSenseConstants.UsbPayloadOffset;
                break;

            case ConnectionType.Bluetooth:
                if (reportId == DualSenseConstants.BluetoothSimpleInputReportId)
                {
                    return ReportParseStatus.BluetoothSimpleMode;
                }

                if (reportId != DualSenseConstants.BluetoothFullInputReportId)
                {
                    return ReportParseStatus.UnsupportedReportId;
                }

                if (report.Length < DualSenseConstants.BluetoothInputReportLength)
                {
                    return ReportParseStatus.BufferTooShort;
                }

                if (!ValidateBluetoothCrc32(report))
                {
                    return ReportParseStatus.InvalidCrc;
                }

                payloadOffset = DualSenseConstants.BluetoothPayloadOffset;
                break;

            default:
                return ReportParseStatus.UnsupportedConnection;
        }

        ReadOnlySpan<byte> payload = report.Slice(payloadOffset);
        byte counter = payload[DualSenseConstants.CounterPayloadOffset];
        byte buttons0 = payload[DualSenseConstants.Buttons0PayloadOffset];
        byte buttons1 = payload[DualSenseConstants.Buttons1PayloadOffset];
        byte buttons2 = payload[DualSenseConstants.Buttons2PayloadOffset];

        bool squareButton = (buttons0 & DualSenseConstants.SquareButtonMask) != 0;
        bool crossButton = (buttons0 & DualSenseConstants.CrossButtonMask) != 0;
        bool l1Button = (buttons1 & DualSenseConstants.L1ButtonMask) != 0;
        bool r1Button = (buttons1 & DualSenseConstants.R1ButtonMask) != 0;

        bool psButton = (buttons2 & DualSenseConstants.PsButtonMask) != 0;
        bool touchpadClick = (buttons2 & DualSenseConstants.TouchpadClickMask) != 0;
        bool muteButton = (buttons2 & DualSenseConstants.MuteButtonMask) != 0;

        TouchPoint touch0 = ParseTouchPoint(payload.Slice(DualSenseConstants.Touch0PayloadOffset, 4));
        TouchPoint touch1 = ParseTouchPoint(payload.Slice(DualSenseConstants.Touch1PayloadOffset, 4));
        BatteryStatus battery = ParseBattery(payload[DualSenseConstants.BatteryStatusPayloadOffset]);

        parsed = new DualSenseReport(
            connection,
            touch0,
            touch1,
            psButton,
            touchpadClick,
            muteButton,
            battery,
            counter,
            squareButton,
            crossButton,
            l1Button,
            r1Button);

        return ReportParseStatus.Success;
    }

    public static uint ComputeBluetoothCrc32(ReadOnlySpan<byte> reportPrefix)
    {
        if (reportPrefix.Length < DualSenseConstants.BluetoothCrcDataLength)
        {
            throw new ArgumentException(
                $"Bluetooth report prefix must contain at least {DualSenseConstants.BluetoothCrcDataLength} bytes.",
                nameof(reportPrefix));
        }

        Span<byte> crcInput = stackalloc byte[1 + DualSenseConstants.BluetoothCrcDataLength];
        crcInput[0] = DualSenseConstants.BluetoothCrcSeed;
        reportPrefix.Slice(0, DualSenseConstants.BluetoothCrcDataLength).CopyTo(crcInput.Slice(1));
        return Crc32.HashToUInt32(crcInput);
    }

    public static bool ValidateBluetoothCrc32(ReadOnlySpan<byte> report)
    {
        if (report.Length < DualSenseConstants.BluetoothInputReportLength)
        {
            return false;
        }

        uint expectedCrc = BinaryPrimitives.ReadUInt32LittleEndian(
            report.Slice(DualSenseConstants.BluetoothCrcOffset, 4));
        uint computedCrc = ComputeBluetoothCrc32(report);
        return computedCrc == expectedCrc;
    }

    private static TouchPoint ParseTouchPoint(ReadOnlySpan<byte> bytes)
    {
        byte b0 = bytes[0];
        byte b1 = bytes[1];
        byte b2 = bytes[2];
        byte b3 = bytes[3];

        bool isActive = (b0 & 0x80) == 0;
        byte trackingId = (byte)(b0 & 0x7F);
        ushort x = (ushort)(b1 | ((b2 & 0x0F) << 8));
        ushort y = (ushort)((b2 >> 4) | (b3 << 4));

        return new TouchPoint(isActive, trackingId, x, y);
    }

    private static BatteryStatus ParseBattery(byte rawStatus)
    {
        byte level = (byte)(rawStatus & 0x0F);
        byte rawState = (byte)((rawStatus >> 4) & 0x0F);

        return rawState switch
        {
            0 => new BatteryStatus(BatteryChargeState.Discharging, (byte)Math.Min(level * 10 + 5, 100), level, rawState),
            1 => new BatteryStatus(BatteryChargeState.Charging, (byte)Math.Min(level * 10 + 5, 100), level, rawState),
            2 => new BatteryStatus(BatteryChargeState.Full, 100, level, rawState),
            _ => new BatteryStatus(BatteryChargeState.Unknown, null, level, rawState),
        };
    }
}
