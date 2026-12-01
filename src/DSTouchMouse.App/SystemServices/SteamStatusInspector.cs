using System.Diagnostics;
using System.Runtime.InteropServices;
using DSTouchMouse.Core.Diagnostics;
using DSTouchMouse.Core.Pause;

namespace DSTouchMouse.App.SystemServices;

internal static partial class SteamStatusInspector
{
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint TokenQuery = 0x0008;
    private const uint TokenElevationInfoClass = 20;
    private const int ErrorAccessDenied = 5;

    public static SteamCoexistenceState Inspect()
    {
        if (!OperatingSystem.IsWindows())
        {
            return SteamCoexistenceState.NotRunning;
        }

        Process[] steamProcesses;
        try
        {
            steamProcesses = Process.GetProcessesByName(PauseEvaluator.SteamProcessName);
        }
        catch
        {
            return SteamCoexistenceState.NotRunning;
        }

        if (steamProcesses.Length == 0)
        {
            return SteamCoexistenceState.NotRunning;
        }

        try
        {
            bool currentElevated = IsCurrentProcessElevated();
            for (int i = 0; i < steamProcesses.Length; i++)
            {
                try
                {
                    if (IsProcessElevated(steamProcesses[i].Id, currentElevated))
                    {
                        return SteamCoexistenceState.RunningElevated;
                    }
                }
                catch
                {
                    // Processo pode ter encerrado durante a inspeção.
                }
            }

            return SteamCoexistenceState.RunningNormal;
        }
        finally
        {
            for (int i = 0; i < steamProcesses.Length; i++)
            {
                steamProcesses[i].Dispose();
            }
        }
    }

    internal static bool IsCurrentProcessElevated()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        return TryQueryTokenElevation(Environment.ProcessId, out bool elevated, out _) && elevated;
    }

    private static bool IsProcessElevated(int processId, bool currentProcessElevated)
    {
        if (TryQueryTokenElevation(processId, out bool elevated, out int error))
        {
            return elevated;
        }

        // Quando DSTouchMouse roda como usuário comum, ERROR_ACCESS_DENIED ao abrir o token
        // de outro processo do usuário (como a Steam) indica integridade elevada (Administrador).
        return !currentProcessElevated && error == ErrorAccessDenied;
    }

    private static bool TryQueryTokenElevation(int processId, out bool isElevated, out int lastError)
    {
        isElevated = false;
        lastError = 0;

        nint processHandle = OpenProcess(ProcessQueryLimitedInformation, false, unchecked((uint)processId));
        if (processHandle == nint.Zero)
        {
            lastError = Marshal.GetLastPInvokeError();
            return false;
        }

        nint tokenHandle = nint.Zero;
        try
        {
            if (!OpenProcessToken(processHandle, TokenQuery, out tokenHandle))
            {
                lastError = Marshal.GetLastPInvokeError();
                return false;
            }

            if (!GetTokenInformation(tokenHandle, TokenElevationInfoClass, out uint elevationValue, sizeof(uint), out _))
            {
                lastError = Marshal.GetLastPInvokeError();
                return false;
            }

            isElevated = elevationValue != 0;
            return true;
        }
        finally
        {
            if (tokenHandle != nint.Zero)
            {
                CloseHandle(tokenHandle);
            }

            CloseHandle(processHandle);
        }
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint OpenProcess(
        uint dwDesiredAccess,
        [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle,
        uint dwProcessId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint hObject);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenProcessToken(
        nint processHandle,
        uint desiredAccess,
        out nint tokenHandle);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetTokenInformation(
        nint tokenHandle,
        uint tokenInformationClass,
        out uint tokenInformation,
        uint tokenInformationLength,
        out uint returnLength);
}
