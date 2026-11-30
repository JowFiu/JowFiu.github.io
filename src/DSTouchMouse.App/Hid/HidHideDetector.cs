using System.Runtime.InteropServices;

namespace DSTouchMouse.App.Hid;

public static partial class HidHideDetector
{
    private const uint ScManagerConnect = 0x0001;
    private const uint ServiceQueryStatus = 0x0004;
    private const int ErrorAccessDenied = 5;

    public static bool IsInstalled()
    {
        return IsHidHideServicePresent() || IsHidHideDirectoryPresent();
    }

    private static bool IsHidHideServicePresent()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        nint scm = OpenSCManagerW(null, null, ScManagerConnect);
        if (scm == nint.Zero)
        {
            return false;
        }

        try
        {
            nint service = OpenServiceW(scm, "HidHide", ServiceQueryStatus);
            if (service != nint.Zero)
            {
                CloseServiceHandle(service);
                return true;
            }

            int lastError = Marshal.GetLastPInvokeError();
            return lastError == ErrorAccessDenied;
        }
        finally
        {
            CloseServiceHandle(scm);
        }
    }

    private static bool IsHidHideDirectoryPresent()
    {
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

        return DirectoryExistsSafe(programFiles, "Nefarius Software Solutions", "HidHide") ||
               DirectoryExistsSafe(programFiles, "Nefarius Software Solutions e.U", "HidHide") ||
               DirectoryExistsSafe(programFiles, "HidHide") ||
               DirectoryExistsSafe(programFilesX86, "Nefarius Software Solutions", "HidHide") ||
               DirectoryExistsSafe(programFilesX86, "HidHide");
    }

    private static bool DirectoryExistsSafe(string root, params string[] segments)
    {
        if (string.IsNullOrWhiteSpace(root))
        {
            return false;
        }

        string path = root;
        for (int i = 0; i < segments.Length; i++)
        {
            path = Path.Combine(path, segments[i]);
        }

        return Directory.Exists(path);
    }

    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint OpenSCManagerW(string? lpMachineName, string? lpDatabaseName, uint dwDesiredAccess);

    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint OpenServiceW(nint hSCManager, string lpServiceName, uint dwDesiredAccess);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseServiceHandle(nint hSCObject);
}
