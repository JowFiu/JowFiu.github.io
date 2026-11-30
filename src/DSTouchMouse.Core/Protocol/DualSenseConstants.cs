namespace DSTouchMouse.Core.Protocol;

public static class DualSenseConstants
{
    public const int VendorId = 0x054C;
    public const int DualSenseProductId = 0x0CE6;
    public const int DualSenseEdgeProductId = 0x0DF2;

    public const int UsbInputReportLength = 64;
    public const int BluetoothInputReportLength = 78;

    public const byte UsbInputReportId = 0x01;
    public const byte BluetoothSimpleInputReportId = 0x01;
    public const byte BluetoothFullInputReportId = 0x31;
    public const byte BluetoothCalibrationFeatureReportId = 0x05;

    public const byte BluetoothCrcSeed = 0xA1;
    public const int BluetoothCrcDataLength = 74;
    public const int BluetoothCrcOffset = 74;

    public const string BluetoothHidServiceGuid = "00001124-0000-1000-8000-00805f9b34fb";

    public const int UsbPayloadOffset = 1;
    public const int BluetoothPayloadOffset = 2;

    public const int CounterPayloadOffset = 6;
    public const int Buttons0PayloadOffset = 7;
    public const int Buttons1PayloadOffset = 8;
    public const int Buttons2PayloadOffset = 9;
    public const int Touch0PayloadOffset = 32;
    public const int Touch1PayloadOffset = 36;
    public const int BatteryStatusPayloadOffset = 52;

    public const byte SquareButtonMask = 0x10;
    public const byte CrossButtonMask = 0x20;
    public const byte L1ButtonMask = 0x01;
    public const byte R1ButtonMask = 0x02;

    public const byte PsButtonMask = 0x01;
    public const byte TouchpadClickMask = 0x02;
    public const byte MuteButtonMask = 0x04;

    public const ushort TouchpadWidth = 1920;
    public const ushort TouchpadHeight = 1080;
    public const ushort MaxTouchX = 1919;
    public const ushort MaxTouchY = 1079;
    public const ushort TouchpadMidpointX = 960;

    public static bool IsSupportedDevice(int vendorId, int productId) =>
        vendorId == VendorId && productId is DualSenseProductId or DualSenseEdgeProductId;

    public static ConnectionType DetectConnectionType(int maxInputReportLength, string? devicePath = null)
    {
        if (maxInputReportLength == BluetoothInputReportLength)
        {
            return ConnectionType.Bluetooth;
        }

        if (!string.IsNullOrEmpty(devicePath) &&
            devicePath.Contains(BluetoothHidServiceGuid, StringComparison.OrdinalIgnoreCase))
        {
            return ConnectionType.Bluetooth;
        }

        if (maxInputReportLength == UsbInputReportLength)
        {
            return ConnectionType.Usb;
        }

        return ConnectionType.Unknown;
    }
}
