namespace DSTouchMouse.Core.Pause;

[Flags]
public enum PauseReason
{
    None = 0,
    Manual = 1 << 0,
    FullscreenApp = 1 << 1,
    AlwaysPauseProcess = 1 << 2,
    SteamRunning = 1 << 3,
    Ds4WindowsRunning = 1 << 4,
    SessionLocked = 1 << 5,
    SystemSuspended = 1 << 6,
}
