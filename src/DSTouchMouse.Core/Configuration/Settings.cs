namespace DSTouchMouse.Core.Configuration;

public sealed record Settings
{
    public const int CurrentVersion = 3;

    public const double MinSensitivity = 0.2;
    public const double MaxSensitivity = 3.0;
    public const double DefaultSensitivity = 1.0;

    public const double MinAcceleration = 0.0;
    public const double MaxAcceleration = 2.0;
    public const double DefaultAcceleration = 0.0;

    public const double MinScrollSpeed = 0.2;
    public const double MaxScrollSpeed = 3.0;
    public const double DefaultScrollSpeed = 1.0;

    public static Settings Default { get; } = new();

    public int Version { get; init; } = CurrentVersion;

    public bool ActivateFullBluetoothMode { get; init; } = true;

    public double Sensitivity { get; init; } = DefaultSensitivity;

    public double Acceleration { get; init; } = DefaultAcceleration;

    public bool TapToClick { get; init; } = true;

    public bool TapDrag { get; init; } = true;

    public bool RightClickZone { get; init; } = true;

    public double ScrollSpeed { get; init; } = DefaultScrollSpeed;

    public bool ScrollInvert { get; init; }

    public ToggleCombo ToggleCombo { get; init; } = ToggleCombo.MuteClick;

    public bool VirtualKeyboardShortcut { get; init; } = true;

    public PsButtonActionMode PsButtonAction { get; init; } = PsButtonActionMode.MinimizeNonSteamNativeSteam;

    public bool StartWithWindows { get; init; } = true;

    public bool PauseInFullscreen { get; init; }

    public IReadOnlyList<string> AlwaysPauseFor { get; init; } = [];

    public bool PauseWhenSteamRunning { get; init; }

    public bool PauseWhenDs4WindowsRunning { get; init; }

    public bool HasAnyAutoPauseRules() =>
        PauseInFullscreen ||
        PauseWhenSteamRunning ||
        PauseWhenDs4WindowsRunning ||
        AlwaysPauseFor.Count > 0;

    public Settings Normalize()
    {
        bool migrateFromV1 = Version == 1;
        bool migrateFromPreV3 = Version is 1 or 2;
        int normalizedVersion = Version >= CurrentVersion ? Version : CurrentVersion;
        double normalizedSensitivity = NormalizeDouble(Sensitivity, DefaultSensitivity, MinSensitivity, MaxSensitivity);
        double normalizedAcceleration = NormalizeDouble(Acceleration, DefaultAcceleration, MinAcceleration, MaxAcceleration);
        double normalizedScrollSpeed = NormalizeDouble(ScrollSpeed, DefaultScrollSpeed, MinScrollSpeed, MaxScrollSpeed);
        ToggleCombo normalizedCombo = Enum.IsDefined(ToggleCombo) ? ToggleCombo : ToggleCombo.MuteClick;
        PsButtonActionMode normalizedPsButtonAction = Enum.IsDefined(PsButtonAction)
            ? PsButtonAction
            : PsButtonActionMode.MinimizeNonSteamNativeSteam;
        string[] normalizedAlwaysPause = NormalizeProcessList(AlwaysPauseFor);

        return this with
        {
            Version = normalizedVersion,
            Sensitivity = normalizedSensitivity,
            Acceleration = normalizedAcceleration,
            ScrollSpeed = normalizedScrollSpeed,
            ToggleCombo = normalizedCombo,
            PsButtonAction = normalizedPsButtonAction,
            StartWithWindows = migrateFromPreV3 ? true : StartWithWindows,
            PauseInFullscreen = migrateFromV1 ? false : PauseInFullscreen,
            PauseWhenSteamRunning = migrateFromV1 ? false : PauseWhenSteamRunning,
            AlwaysPauseFor = normalizedAlwaysPause,
        };
    }

    private static double NormalizeDouble(double value, double fallback, double min, double max)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return fallback;
        }

        return Math.Clamp(value, min, max);
    }

    private static string[] NormalizeProcessList(IReadOnlyList<string>? entries)
    {
        if (entries is null || entries.Count == 0)
        {
            return [];
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>(entries.Count);

        for (int i = 0; i < entries.Count; i++)
        {
            string? raw = entries[i];
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            string trimmed = raw.Trim();
            if (seen.Add(trimmed))
            {
                result.Add(trimmed);
            }
        }

        return [.. result];
    }
}
