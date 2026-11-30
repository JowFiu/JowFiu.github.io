using System.Buffers.Binary;
using DSTouchMouse.Core.Protocol;

namespace DSTouchMouse.Core.Tests.Protocol;

internal static class DualSenseReportBuilder
{
    public static void WriteTouchPoint(Span<byte> dest, bool active, byte trackingId, ushort x, ushort y)
    {
        dest[0] = (byte)((trackingId & 0x7F) | (active ? 0x00 : 0x80));
        dest[1] = (byte)(x & 0xFF);
        dest[2] = (byte)(((x >> 8) & 0x0F) | ((y & 0x0F) << 4));
        dest[3] = (byte)((y >> 4) & 0xFF);
    }

    public static byte[] BuildUsbReport(
        TouchPoint touch0,
        TouchPoint touch1,
        bool ps = false,
        bool touchpadClick = false,
        bool mute = false,
        byte batteryLevel = 5,
        byte chargeState = 0,
        byte counter = 0)
    {
        byte[] buf = new byte[DualSenseConstants.UsbInputReportLength];
        buf[0] = DualSenseConstants.UsbInputReportId;
        buf[DualSenseConstants.UsbPayloadOffset + DualSenseConstants.CounterPayloadOffset] = counter;
        buf[DualSenseConstants.UsbPayloadOffset + DualSenseConstants.Buttons0PayloadOffset] = 0x08;
        buf[DualSenseConstants.UsbPayloadOffset + DualSenseConstants.Buttons2PayloadOffset] =
            EncodeButtons2(ps, touchpadClick, mute);

        WriteTouchPoint(
            buf.AsSpan(DualSenseConstants.UsbPayloadOffset + DualSenseConstants.Touch0PayloadOffset, 4),
            touch0.IsActive,
            touch0.TrackingId,
            touch0.X,
            touch0.Y);

        WriteTouchPoint(
            buf.AsSpan(DualSenseConstants.UsbPayloadOffset + DualSenseConstants.Touch1PayloadOffset, 4),
            touch1.IsActive,
            touch1.TrackingId,
            touch1.X,
            touch1.Y);

        buf[DualSenseConstants.UsbPayloadOffset + DualSenseConstants.BatteryStatusPayloadOffset] =
            (byte)(((chargeState & 0x0F) << 4) | (batteryLevel & 0x0F));

        return buf;
    }

    public static byte[] BuildBluetoothFullReport(
        TouchPoint touch0,
        TouchPoint touch1,
        bool ps = false,
        bool touchpadClick = false,
        bool mute = false,
        byte batteryLevel = 5,
        byte chargeState = 0,
        byte counter = 0,
        byte sequenceTag = 0x02,
        bool corruptCrc = false)
    {
        byte[] buf = new byte[DualSenseConstants.BluetoothInputReportLength];
        buf[0] = DualSenseConstants.BluetoothFullInputReportId;
        buf[1] = sequenceTag;
        buf[DualSenseConstants.BluetoothPayloadOffset + DualSenseConstants.CounterPayloadOffset] = counter;
        buf[DualSenseConstants.BluetoothPayloadOffset + DualSenseConstants.Buttons0PayloadOffset] = 0x08;
        buf[DualSenseConstants.BluetoothPayloadOffset + DualSenseConstants.Buttons2PayloadOffset] =
            EncodeButtons2(ps, touchpadClick, mute);

        WriteTouchPoint(
            buf.AsSpan(DualSenseConstants.BluetoothPayloadOffset + DualSenseConstants.Touch0PayloadOffset, 4),
            touch0.IsActive,
            touch0.TrackingId,
            touch0.X,
            touch0.Y);

        WriteTouchPoint(
            buf.AsSpan(DualSenseConstants.BluetoothPayloadOffset + DualSenseConstants.Touch1PayloadOffset, 4),
            touch1.IsActive,
            touch1.TrackingId,
            touch1.X,
            touch1.Y);

        buf[DualSenseConstants.BluetoothPayloadOffset + DualSenseConstants.BatteryStatusPayloadOffset] =
            (byte)(((chargeState & 0x0F) << 4) | (batteryLevel & 0x0F));

        uint crc = DualSenseReportParser.ComputeBluetoothCrc32(buf);
        if (corruptCrc)
        {
            crc ^= 0x00000001u;
        }

        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(DualSenseConstants.BluetoothCrcOffset, 4), crc);
        return buf;
    }

    public static byte[] BuildBluetoothSimpleReport(int bufferLength = DualSenseConstants.BluetoothInputReportLength)
    {
        byte[] buf = new byte[bufferLength];
        buf[0] = DualSenseConstants.BluetoothSimpleInputReportId;
        return buf;
    }

    private static byte EncodeButtons2(bool ps, bool touchpadClick, bool mute)
    {
        byte value = 0;
        if (ps)
        {
            value |= DualSenseConstants.PsButtonMask;
        }

        if (touchpadClick)
        {
            value |= DualSenseConstants.TouchpadClickMask;
        }

        if (mute)
        {
            value |= DualSenseConstants.MuteButtonMask;
        }

        return value;
    }
}
