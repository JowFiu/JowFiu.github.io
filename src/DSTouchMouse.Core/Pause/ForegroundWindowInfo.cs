namespace DSTouchMouse.Core.Pause;

public readonly record struct ForegroundWindowInfo(
    ScreenRect WindowRect,
    ScreenRect MonitorRect,
    string? ClassName,
    string? ProcessName,
    int ProcessId,
    int CurrentAppProcessId,
    bool IsVisible = true,
    bool IsMinimized = false,
    bool IsCloaked = false);
