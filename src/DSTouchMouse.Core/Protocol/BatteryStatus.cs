namespace DSTouchMouse.Core.Protocol;

public readonly record struct BatteryStatus(
    BatteryChargeState State,
    byte? Percentage,
    byte RawLevel,
    byte RawState);
