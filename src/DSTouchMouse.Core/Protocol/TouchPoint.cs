namespace DSTouchMouse.Core.Protocol;

public readonly record struct TouchPoint(
    bool IsActive,
    byte TrackingId,
    ushort X,
    ushort Y)
{
    public static TouchPoint Inactive => new(false, 0, 0, 0);
}
