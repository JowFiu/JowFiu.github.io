using DSTouchMouse.Core.Protocol;

namespace DSTouchMouse.Core.Gestures;

public readonly record struct TouchFrame(
    TimeSpan Timestamp,
    TouchPoint Touch0,
    TouchPoint Touch1,
    bool PsButton = false,
    bool TouchpadClick = false,
    bool MuteButton = false,
    bool SquareButton = false,
    bool CrossButton = false,
    bool L1Button = false,
    bool R1Button = false);
