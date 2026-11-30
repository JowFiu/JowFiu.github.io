namespace DSTouchMouse.Core.Pause;

public readonly record struct PauseSignals(
    bool IsManualPaused = false,
    bool IsFullscreenForeground = false,
    bool IsAlwaysPauseProcessRunning = false,
    bool IsSteamRunning = false,
    bool IsDs4WindowsRunning = false,
    bool IsSessionLocked = false,
    bool IsSystemSuspended = false);
