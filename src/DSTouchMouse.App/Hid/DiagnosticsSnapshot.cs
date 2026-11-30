using DSTouchMouse.Core.Pause;
using DSTouchMouse.Core.Protocol;

namespace DSTouchMouse.App.Hid;

public readonly record struct DiagnosticsSnapshot(
    bool IsConnected,
    ConnectionType Connection,
    int DetectedControllerCount,
    string? ControllerName,
    byte? LastReportId,
    double ReportsPerSecond,
    long InvalidCrcCount,
    TouchPoint Touch0,
    TouchPoint Touch1,
    bool PsButton,
    bool TouchpadClick,
    bool MuteButton,
    BatteryStatus Battery,
    PauseReason PauseReasons,
    string? AlertMessage,
    bool IsRecording,
    double RecordingRemainingSeconds,
    string? LastCapturePath);
