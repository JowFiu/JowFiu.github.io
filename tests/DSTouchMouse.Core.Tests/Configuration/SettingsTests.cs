using DSTouchMouse.Core.Configuration;
using Xunit;

namespace DSTouchMouse.Core.Tests.Configuration;

public sealed class SettingsTests
{
    [Fact]
    public void Default_MatchesAllSpecifiedProjectDefaults()
    {
        Settings defaults = Settings.Default;

        Assert.Equal(Settings.CurrentVersion, defaults.Version);
        Assert.True(defaults.ActivateFullBluetoothMode);
        Assert.Equal(1.0, defaults.Sensitivity);
        Assert.Equal(0.0, defaults.Acceleration);
        Assert.True(defaults.TapToClick);
        Assert.True(defaults.TapDrag);
        Assert.True(defaults.RightClickZone);
        Assert.Equal(1.0, defaults.ScrollSpeed);
        Assert.False(defaults.ScrollInvert);
        Assert.Equal(ToggleCombo.MuteClick, defaults.ToggleCombo);
        Assert.True(defaults.VirtualKeyboardShortcut);
        Assert.Equal(PsButtonActionMode.MinimizeNonSteamNativeSteam, defaults.PsButtonAction);
        Assert.True(defaults.StartWithWindows);
        Assert.False(defaults.PauseInFullscreen);
        Assert.Empty(defaults.AlwaysPauseFor);
        Assert.False(defaults.PauseWhenSteamRunning);
        Assert.False(defaults.PauseWhenDs4WindowsRunning);
        Assert.False(defaults.HasAnyAutoPauseRules());
    }

    [Fact]
    public void Normalize_ClampsOutOfRangeValuesAndDeduplicatesProcessList()
    {
        var invalid = new Settings
        {
            Version = 0,
            Sensitivity = 99.0,
            Acceleration = double.NaN,
            ScrollSpeed = -5.0,
            ToggleCombo = (ToggleCombo)42,
            PsButtonAction = (PsButtonActionMode)99,
            AlwaysPauseFor = ["  game.exe ", "", "GAME.EXE", "other.exe"],
        };

        Settings normalized = invalid.Normalize();

        Assert.Equal(Settings.CurrentVersion, normalized.Version);
        Assert.Equal(Settings.MaxSensitivity, normalized.Sensitivity);
        Assert.Equal(Settings.DefaultAcceleration, normalized.Acceleration);
        Assert.Equal(Settings.MinScrollSpeed, normalized.ScrollSpeed);
        Assert.Equal(ToggleCombo.MuteClick, normalized.ToggleCombo);
        Assert.Equal(PsButtonActionMode.MinimizeNonSteamNativeSteam, normalized.PsButtonAction);
        Assert.Equal(["game.exe", "other.exe"], normalized.AlwaysPauseFor);
        Assert.True(normalized.HasAnyAutoPauseRules());
    }

    [Fact]
    public void SerializeAndDeserialize_RoundtripsWithVersionAndStringEnum()
    {
        var original = Settings.Default with
        {
            Sensitivity = 1.75,
            Acceleration = 0.5,
            ScrollInvert = true,
            ToggleCombo = ToggleCombo.PsClick,
            VirtualKeyboardShortcut = false,
            PsButtonAction = PsButtonActionMode.MinimizeNonSteamSendShiftTab,
            StartWithWindows = false,
            AlwaysPauseFor = ["retroarch.exe"],
            PauseInFullscreen = true,
            PauseWhenSteamRunning = true,
            PauseWhenDs4WindowsRunning = true,
        };

        string json = SettingsStore.Serialize(original);
        Assert.Contains("\"Version\": 3", json, StringComparison.Ordinal);
        Assert.Contains("\"PsClick\"", json, StringComparison.Ordinal);
        Assert.Contains("\"VirtualKeyboardShortcut\": false", json, StringComparison.Ordinal);
        Assert.Contains("\"MinimizeNonSteamSendShiftTab\"", json, StringComparison.Ordinal);
        Assert.Contains("\"StartWithWindows\": false", json, StringComparison.Ordinal);

        Settings restored = SettingsStore.Deserialize(json);
        Assert.Equal(original.Version, restored.Version);
        Assert.Equal(original.Sensitivity, restored.Sensitivity);
        Assert.Equal(original.Acceleration, restored.Acceleration);
        Assert.Equal(original.ScrollInvert, restored.ScrollInvert);
        Assert.Equal(original.ToggleCombo, restored.ToggleCombo);
        Assert.Equal(original.VirtualKeyboardShortcut, restored.VirtualKeyboardShortcut);
        Assert.Equal(original.PsButtonAction, restored.PsButtonAction);
        Assert.Equal(original.StartWithWindows, restored.StartWithWindows);
        Assert.Equal(original.AlwaysPauseFor, restored.AlwaysPauseFor);
        Assert.Equal(original.PauseInFullscreen, restored.PauseInFullscreen);
        Assert.Equal(original.PauseWhenSteamRunning, restored.PauseWhenSteamRunning);
        Assert.Equal(original.PauseWhenDs4WindowsRunning, restored.PauseWhenDs4WindowsRunning);
    }

    [Fact]
    public void Load_LegacyV1Json_MigratesToV3WithGamesAndSteamAlwaysActiveAndAutostartEnabled()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"dstouchmouse-migrate-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string filePath = Path.Combine(tempDir, "settings.json");

        try
        {
            const string legacyJson = """
                {
                  "Version": 1,
                  "Sensitivity": 1.25,
                  "ToggleCombo": "MuteClick",
                  "StartWithWindows": false,
                  "PauseInFullscreen": true,
                  "PauseWhenSteamRunning": true,
                  "PauseWhenDs4WindowsRunning": true
                }
                """;
            File.WriteAllText(filePath, legacyJson);

            SettingsLoadResult result = SettingsStore.Load(filePath);

            Assert.False(result.WasCorrupted);
            Assert.True(result.WasMigrated);
            Assert.Equal(Settings.CurrentVersion, result.Settings.Version);
            Assert.Equal(1.25, result.Settings.Sensitivity);
            Assert.True(result.Settings.StartWithWindows);
            Assert.True(result.Settings.VirtualKeyboardShortcut);
            Assert.Equal(PsButtonActionMode.MinimizeNonSteamNativeSteam, result.Settings.PsButtonAction);
            Assert.False(result.Settings.PauseInFullscreen);
            Assert.False(result.Settings.PauseWhenSteamRunning);
            Assert.True(result.Settings.PauseWhenDs4WindowsRunning);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void Load_LegacyV2Json_MigratesToV3EnablingAutostartWhileV3PreservesExplicitOptOut()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"dstouchmouse-migrate-v2-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string filePath = Path.Combine(tempDir, "settings.json");

        try
        {
            const string v2Json = """
                {
                  "Version": 2,
                  "Sensitivity": 1.5,
                  "StartWithWindows": false,
                  "PauseInFullscreen": true
                }
                """;
            File.WriteAllText(filePath, v2Json);

            SettingsLoadResult migrated = SettingsStore.Load(filePath);
            Assert.True(migrated.WasMigrated);
            Assert.Equal(3, migrated.Settings.Version);
            Assert.Equal(1.5, migrated.Settings.Sensitivity);
            Assert.True(migrated.Settings.StartWithWindows);
            Assert.True(migrated.Settings.PauseInFullscreen);

            // Explicit opt-out in v3 MUST be preserved without migrating back to true
            SettingsStore.Save(filePath, migrated.Settings with { StartWithWindows = false });
            SettingsLoadResult v3Reloaded = SettingsStore.Load(filePath);
            Assert.False(v3Reloaded.WasMigrated);
            Assert.Equal(3, v3Reloaded.Settings.Version);
            Assert.False(v3Reloaded.Settings.StartWithWindows);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void Load_MissingFile_ReturnsDefaultsWithoutCorruptionWarning()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"dstouchmouse-tests-{Guid.NewGuid():N}");
        string filePath = Path.Combine(tempDir, "settings.json");

        SettingsLoadResult result = SettingsStore.Load(filePath);

        Assert.False(result.WasCorrupted);
        Assert.Null(result.BackupPath);
        Assert.Null(result.WarningMessage);
        Assert.Equal(Settings.Default.Sensitivity, result.Settings.Sensitivity);
    }

    [Fact]
    public void Load_CorruptedJson_RenamesToBakAndRestoresDefaults()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"dstouchmouse-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string filePath = Path.Combine(tempDir, "settings.json");

        try
        {
            const string corruptPayload = "{ \"Sensitivity\": invalid-json";
            File.WriteAllText(filePath, corruptPayload);

            SettingsLoadResult result = SettingsStore.Load(filePath);

            Assert.True(result.WasCorrupted);
            Assert.Equal($"{filePath}.bak", result.BackupPath);
            Assert.False(string.IsNullOrWhiteSpace(result.WarningMessage));
            Assert.False(File.Exists(filePath));
            Assert.True(File.Exists(result.BackupPath));
            Assert.Equal(corruptPayload, File.ReadAllText(result.BackupPath!));
            Assert.Equal(Settings.Default.Sensitivity, result.Settings.Sensitivity);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void SaveAndLoad_PersistsNormalizedSettingsOnDisk()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"dstouchmouse-tests-{Guid.NewGuid():N}");
        string filePath = Path.Combine(tempDir, "settings.json");

        try
        {
            var custom = Settings.Default with { Sensitivity = 2.2, TapToClick = false };
            SettingsStore.Save(filePath, custom);

            SettingsLoadResult loaded = SettingsStore.Load(filePath);

            Assert.False(loaded.WasCorrupted);
            Assert.Equal(2.2, loaded.Settings.Sensitivity);
            Assert.False(loaded.Settings.TapToClick);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
