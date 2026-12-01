using DSTouchMouse.Core.Configuration;

namespace DSTouchMouse.Core.Diagnostics;

public enum PsButtonOutcome
{
    None = 0,
    MinimizeWindow = 1,
    LeaveSteamNativeOverlay = 2,
    SendSteamOverlayShortcut = 3,
}

public readonly record struct ForegroundProcessContext(
    bool HasWindow,
    bool IsOwnProcess,
    bool IsShellOrDesktop,
    bool IsSteamClientProcess,
    bool IsSteamGameProcess);

public static class PsButtonActionClassifier
{
    private static readonly string[] SteamClientProcesses =
    [
        "steam",
        "steamwebhelper",
        "gameoverlayui",
    ];

    private static readonly string[] SteamGameModuleNames =
    [
        "gameoverlayrenderer64.dll",
        "gameoverlayrenderer.dll",
        "steam_api64.dll",
        "steam_api.dll",
    ];

    private static readonly string[] ShellClassNames =
    [
        "Progman",
        "WorkerW",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
    ];

    private static readonly string[] ShellProcessNames =
    [
        "explorer",
        "shellexperiencehost",
        "startmenuexperiencehost",
        "searchhost",
        "searchapp",
        "lockapp",
    ];

    public static PsButtonOutcome Classify(in ForegroundProcessContext context, PsButtonActionMode mode)
    {
        if (mode == PsButtonActionMode.Off ||
            !context.HasWindow ||
            context.IsOwnProcess ||
            context.IsShellOrDesktop)
        {
            return PsButtonOutcome.None;
        }

        if (context.IsSteamClientProcess)
        {
            return PsButtonOutcome.None;
        }

        if (context.IsSteamGameProcess)
        {
            return mode == PsButtonActionMode.MinimizeNonSteamSendShiftTab
                ? PsButtonOutcome.SendSteamOverlayShortcut
                : PsButtonOutcome.LeaveSteamNativeOverlay;
        }

        return PsButtonOutcome.MinimizeWindow;
    }

    public static bool IsSteamClientProcessName(string? processName)
    {
        ReadOnlySpan<char> normalized = NormalizeProcessName(processName);
        if (normalized.IsEmpty)
        {
            return false;
        }

        for (int i = 0; i < SteamClientProcesses.Length; i++)
        {
            if (normalized.Equals(SteamClientProcesses[i], StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsShellOrDesktopWindow(string? className, string? processName)
    {
        if (!string.IsNullOrWhiteSpace(className))
        {
            ReadOnlySpan<char> trimmedClass = className.AsSpan().Trim();
            for (int i = 0; i < ShellClassNames.Length; i++)
            {
                if (trimmedClass.Equals(ShellClassNames[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        ReadOnlySpan<char> normalizedProcess = NormalizeProcessName(processName);
        if (normalizedProcess.IsEmpty)
        {
            return false;
        }

        for (int i = 0; i < ShellProcessNames.Length; i++)
        {
            if (normalizedProcess.Equals(ShellProcessNames[i], StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsSteamLibraryPath(string? executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            return false;
        }

        return executablePath.Contains(@"\steamapps\common\", StringComparison.OrdinalIgnoreCase) ||
               executablePath.Contains("/steamapps/common/", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsSteamGameModuleName(string? moduleFileName)
    {
        if (string.IsNullOrWhiteSpace(moduleFileName))
        {
            return false;
        }

        ReadOnlySpan<char> span = moduleFileName.AsSpan().Trim();
        int slashIndex = span.LastIndexOfAny('\\', '/');
        if (slashIndex >= 0)
        {
            span = span.Slice(slashIndex + 1);
        }

        for (int i = 0; i < SteamGameModuleNames.Length; i++)
        {
            if (span.Equals(SteamGameModuleNames[i], StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static ReadOnlySpan<char> NormalizeProcessName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return ReadOnlySpan<char>.Empty;
        }

        ReadOnlySpan<char> span = name.AsSpan().Trim();
        int slashIndex = span.LastIndexOfAny('\\', '/');
        if (slashIndex >= 0)
        {
            span = span.Slice(slashIndex + 1);
        }

        if (span.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            span = span.Slice(0, span.Length - 4);
        }

        return span;
    }
}
