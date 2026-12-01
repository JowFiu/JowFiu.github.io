using System.Reflection;

namespace DSTouchMouse.App.SystemServices;

public static class AppPaths
{
    public const string AppFolderName = "DSTouchMouse";

    public static string SettingsDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppFolderName);

    public static string SettingsFilePath => Path.Combine(SettingsDirectory, "settings.json");

    public static string LocalDataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppFolderName);

    public static string LogsDirectory => Path.Combine(LocalDataDirectory, "logs");

    public static string CapturesDirectory => Path.Combine(LocalDataDirectory, "captures");

    public static string GetAppVersion()
    {
        Assembly assembly = typeof(AppPaths).Assembly;
        string? infoVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(infoVersion))
        {
            int plusIndex = infoVersion.IndexOf('+');
            return plusIndex > 0 ? infoVersion[..plusIndex] : infoVersion;
        }

        return assembly.GetName().Version?.ToString(3) ?? "1.3.0";
    }
}
