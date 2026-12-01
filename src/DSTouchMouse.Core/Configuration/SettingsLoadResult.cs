namespace DSTouchMouse.Core.Configuration;

public sealed record SettingsLoadResult(
    Settings Settings,
    bool WasCorrupted,
    string? BackupPath,
    string? WarningMessage,
    bool WasMigrated = false);
