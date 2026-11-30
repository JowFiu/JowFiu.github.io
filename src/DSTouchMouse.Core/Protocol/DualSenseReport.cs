using DSTouchMouse.Core.Gestures;

namespace DSTouchMouse.Core.Protocol;

public readonly record struct DualSenseReport(
    ConnectionType Connection,
    TouchPoint Touch0,
    TouchPoint Touch1,
    bool PsButton,
    bool TouchpadClick,
    bool MuteButton,
    BatteryStatus Battery,
    byte Counter,
    bool SquareButton = false,
    bool CrossButton = false,
    bool L1Button = false,
    bool R1Button = false)
{
    public int ActiveTouchCount => (Touch0.IsActive ? 1 : 0) + (Touch1.IsActive ? 1 : 0);

    public TouchFrame ToTouchFrame(TimeSpan timestamp) =>
        new(
            timestamp,
            Touch0,
            Touch1,
            PsButton,
            TouchpadClick,
            MuteButton,
            SquareButton,
            CrossButton,
            L1Button,
            R1Button);
}
