namespace DSTouchMouse.Core.Pause;

public static class FullscreenClassifier
{
    public const int BorderTolerancePixels = 2;

    public static bool IsFullscreen(in ForegroundWindowInfo window)
    {
        if (!window.IsVisible || window.IsMinimized || window.IsCloaked)
        {
            return false;
        }

        if (window.WindowRect.IsEmpty || window.MonitorRect.IsEmpty)
        {
            return false;
        }

        if (window.ProcessId != 0 && window.ProcessId == window.CurrentAppProcessId)
        {
            return false;
        }

        if (IsExcludedShellClass(window.ClassName))
        {
            return false;
        }

        if (IsExcludedProcess(window.ProcessName))
        {
            return false;
        }

        // Cobre monitor inteiro (exclusive fullscreen, borderless windowed e múltiplos monitores),
        // com pequena tolerância para bordas invisíveis/arredondamento DPI.
        return window.WindowRect.Left <= window.MonitorRect.Left + BorderTolerancePixels &&
               window.WindowRect.Top <= window.MonitorRect.Top + BorderTolerancePixels &&
               window.WindowRect.Right >= window.MonitorRect.Right - BorderTolerancePixels &&
               window.WindowRect.Bottom >= window.MonitorRect.Bottom - BorderTolerancePixels;
    }

    public static bool IsExcludedShellClass(string? className)
    {
        if (string.IsNullOrWhiteSpace(className))
        {
            return false;
        }

        return className.Equals("Progman", StringComparison.OrdinalIgnoreCase) ||
               className.Equals("WorkerW", StringComparison.OrdinalIgnoreCase) ||
               className.Equals("Shell_TrayWnd", StringComparison.OrdinalIgnoreCase) ||
               className.Equals("Shell_SecondaryTrayWnd", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsExcludedProcess(string? processName)
    {
        ReadOnlySpan<char> normalized = NormalizeName(processName);
        if (normalized.IsEmpty)
        {
            return false;
        }

        return normalized.Equals("explorer", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals("dstouchmouse", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals("searchhost", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals("startmenuexperiencehost", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals("shellexperiencehost", StringComparison.OrdinalIgnoreCase);
    }

    private static ReadOnlySpan<char> NormalizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return ReadOnlySpan<char>.Empty;
        }

        ReadOnlySpan<char> span = name.AsSpan().Trim();
        int slash = span.LastIndexOfAny('\\', '/');
        if (slash >= 0)
        {
            span = span.Slice(slash + 1);
        }

        if (span.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            span = span.Slice(0, span.Length - 4);
        }

        return span;
    }
}
