using System.Diagnostics;
using System.Runtime.InteropServices;
using DSTouchMouse.Core.Logging;
using DSTouchMouse.Core.Pause;

namespace DSTouchMouse.App.Pause;

internal sealed partial class ForegroundWindowMonitor : IDisposable
{
    private const uint EventSystemForeground = 0x0003;
    private const uint WinEventOutOfContext = 0x0000;
    private const uint MonitorDefaultToNearest = 0x00000002;
    private const uint DwmwaCloaked = 14;
    private const uint ProcessQueryLimitedInformation = 0x1000;

    private delegate void WinEventProc(
        nint hWinEventHook,
        uint eventType,
        nint hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime);

    private readonly RollingFileLogger _logger;
    private readonly int _currentProcessId;
    private readonly WinEventProc _winEventCallback;
    private nint _hookHandle;
    private bool _disposed;

    public ForegroundWindowMonitor(RollingFileLogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
        _currentProcessId = Environment.ProcessId;
        _winEventCallback = OnWinEvent;
    }

    public event Action<ForegroundWindowInfo?>? ForegroundChanged;

    public void Start()
    {
        if (_disposed || _hookHandle != nint.Zero || !OperatingSystem.IsWindows())
        {
            return;
        }

        nint callbackPtr = Marshal.GetFunctionPointerForDelegate(_winEventCallback);
        _hookHandle = SetWinEventHook(
            EventSystemForeground,
            EventSystemForeground,
            nint.Zero,
            callbackPtr,
            0,
            0,
            WinEventOutOfContext);

        if (_hookHandle == nint.Zero)
        {
            int error = Marshal.GetLastPInvokeError();
            _logger.Warn($"Não foi possível instalar SetWinEventHook (erro Win32 {error}); detecção de tela cheia usará verificação periódica.");
        }
    }

    public ForegroundWindowInfo? InspectCurrentForegroundWindow()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        nint hwnd = GetForegroundWindow();
        return InspectWindow(hwnd);
    }

    public string? GetCurrentForegroundExecutableName()
    {
        ForegroundWindowInfo? info = InspectCurrentForegroundWindow();
        if (info is null)
        {
            return null;
        }

        if (info.Value.ProcessId == _currentProcessId)
        {
            return null;
        }

        return info.Value.ProcessName;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_hookHandle != nint.Zero)
        {
            UnhookWinEvent(_hookHandle);
            _hookHandle = nint.Zero;
        }
    }

    private void OnWinEvent(
        nint hWinEventHook,
        uint eventType,
        nint hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            ForegroundWindowInfo? info = InspectWindow(hwnd != nint.Zero ? hwnd : GetForegroundWindow());
            ForegroundChanged?.Invoke(info);
        }
        catch (Exception ex)
        {
            _logger.Error("Erro ao processar evento EVENT_SYSTEM_FOREGROUND.", ex);
        }
    }

    private ForegroundWindowInfo? InspectWindow(nint hwnd)
    {
        if (hwnd == nint.Zero)
        {
            return null;
        }

        bool isVisible = IsWindowVisible(hwnd);
        bool isMinimized = IsIconic(hwnd);
        bool isCloaked = IsWindowCloaked(hwnd);

        if (!GetWindowRect(hwnd, out Win32Rect winRect))
        {
            return null;
        }

        nint monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        if (monitor == nint.Zero)
        {
            return null;
        }

        var monitorInfo = new MonitorInfo
        {
            CbSize = (uint)Marshal.SizeOf<MonitorInfo>(),
        };

        if (!GetMonitorInfoW(monitor, ref monitorInfo))
        {
            return null;
        }

        string? className = GetWindowClassName(hwnd);
        _ = GetWindowThreadProcessId(hwnd, out uint pid);
        string? processName = pid != 0 ? TryGetProcessExecutableName(pid) : null;

        return new ForegroundWindowInfo(
            WindowRect: new ScreenRect(winRect.Left, winRect.Top, winRect.Right, winRect.Bottom),
            MonitorRect: new ScreenRect(
                monitorInfo.RcMonitor.Left,
                monitorInfo.RcMonitor.Top,
                monitorInfo.RcMonitor.Right,
                monitorInfo.RcMonitor.Bottom),
            ClassName: className,
            ProcessName: processName,
            ProcessId: unchecked((int)pid),
            CurrentAppProcessId: _currentProcessId,
            IsVisible: isVisible,
            IsMinimized: isMinimized,
            IsCloaked: isCloaked);
    }

    private static bool IsWindowCloaked(nint hwnd)
    {
        try
        {
            int hr = DwmGetWindowAttribute(hwnd, DwmwaCloaked, out int cloaked, sizeof(int));
            return hr == 0 && cloaked != 0;
        }
        catch
        {
            return false;
        }
    }

    private static unsafe string? GetWindowClassName(nint hwnd)
    {
        char* buffer = stackalloc char[256];
        int length = GetClassNameW(hwnd, buffer, 256);
        return length > 0 ? new string(buffer, 0, length) : null;
    }

    private static unsafe string? TryGetProcessExecutableName(uint processId)
    {
        nint handle = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (handle != nint.Zero)
        {
            try
            {
                char* buffer = stackalloc char[512];
                uint size = 512;
                if (QueryFullProcessImageNameW(handle, 0, buffer, ref size) && size > 0)
                {
                    ReadOnlySpan<char> fullPath = new(buffer, (int)size);
                    int lastSlash = fullPath.LastIndexOfAny('\\', '/');
                    ReadOnlySpan<char> fileName = lastSlash >= 0 ? fullPath.Slice(lastSlash + 1) : fullPath;
                    if (!fileName.IsEmpty)
                    {
                        return new string(fileName);
                    }
                }
            }
            finally
            {
                CloseHandle(handle);
            }
        }

        try
        {
            using Process process = Process.GetProcessById(unchecked((int)processId));
            string name = process.ProcessName;
            return string.IsNullOrWhiteSpace(name) ? null : $"{name}.exe";
        }
        catch
        {
            return null;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Win32Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public uint CbSize;
        public Win32Rect RcMonitor;
        public Win32Rect RcWork;
        public uint DwFlags;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial nint SetWinEventHook(
        uint eventMin,
        uint eventMax,
        nint hmodWinEventProc,
        nint lpfnWinEventProc,
        uint idProcess,
        uint idThread,
        uint dwFlags);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnhookWinEvent(nint hWinEventHook);

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(nint hWnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(nint hWnd);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint hWnd, out Win32Rect lpRect);

    [LibraryImport("user32.dll")]
    private static partial nint MonitorFromWindow(nint hwnd, uint dwFlags);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetMonitorInfoW(nint hMonitor, ref MonitorInfo lpmi);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static unsafe partial int GetClassNameW(nint hWnd, char* lpClassName, int nMaxCount);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(nint hwnd, uint dwAttribute, out int pvAttribute, int cbAttribute);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint OpenProcess(
        uint dwDesiredAccess,
        [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle,
        uint dwProcessId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool QueryFullProcessImageNameW(
        nint hProcess,
        uint dwFlags,
        char* lpExeName,
        ref uint lpdwSize);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint hObject);
}
