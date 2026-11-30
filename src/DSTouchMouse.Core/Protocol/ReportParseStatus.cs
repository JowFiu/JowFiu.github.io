namespace DSTouchMouse.Core.Protocol;

public enum ReportParseStatus
{
    Success = 0,
    BluetoothSimpleMode = 1,
    InvalidCrc = 2,
    UnsupportedReportId = 3,
    BufferTooShort = 4,
    UnsupportedConnection = 5,
}
