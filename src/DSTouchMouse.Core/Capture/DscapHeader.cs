using DSTouchMouse.Core.Protocol;

namespace DSTouchMouse.Core.Capture;

public readonly record struct DscapHeader(int Version, ConnectionType Connection);
