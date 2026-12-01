using System.Diagnostics;
using System.Runtime.InteropServices;
using DSTouchMouse.App.Input;
using DSTouchMouse.Core.Configuration;
using DSTouchMouse.Core.Diagnostics;
using DSTouchMouse.Core.Logging;

namespace DSTouchMouse.App.SystemServices;

internal sealed partial class PsButtonGameActionService : IDisposable
{
    private const uint GaRoot = 2;
    private const int SwMinimize = 6;
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint Th32csSnapProcess = 0x00000002;
    private const int MaxAncestorHops = 6;

    private const int MinimizeVerifyDelayMs = 120;
    private const int ModifierPreDelayMs = 15;
    private const int ShortcutHoldMs = 45;

    internal const ushort VkLShift = 0xA0;
    internal const ushort ScanLShift = 0x2A;
    internal const ushort VkTab = 0x09;
    internal const ushort ScanTab = 0x0F;

    internal const ushort VkLWin = 0x5B;
    internal const ushort ScanLWin = 0x5B;
    internal const ushort VkD = 0x44;
    internal const ushort ScanD = 0x20;

    private readonly RollingFileLogger _logger;
    private readonly IMouseInputSender _inputSender;
    private readonly int _currentProcessId;
    private readonly CancellationTokenSource _cts = new();

    private int _shortcutInFlight;
    private volatile bool _disposed;

    public PsButtonGameActionService(RollingFileLogger logger, IMouseInputSender? inputSender = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
        _inputSender = inputSender ?? Win32SendInputSender.Instance;
        _currentProcessId = Environment.ProcessId;
    }

    internal static unsafe int ProcessEntry32WSize => sizeof(ProcessEntry32W);

    public void HandlePsButtonPressed(PsButtonActionMode mode)
    {
        if (_disposed || mode == PsButtonActionMode.Off || !OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            nint rawHwnd = GetForegroundWindow();
            if (rawHwnd == nint.Zero)
            {
                return;
            }

            nint rootHwnd = GetAncestor(rawHwnd, GaRoot);
            if (rootHwnd == nint.Zero)
            {
                rootHwnd = rawHwnd;
            }

            ForegroundInspection inspection = InspectForegroundWindow(rootHwnd);
            ForegroundProcessContext context = inspection.Context;
            PsButtonOutcome outcome = PsButtonActionClassifier.Classify(in context, mode);

            switch (outcome)
            {
                case PsButtonOutcome.MinimizeWindow:
                    MinimizeForegroundWindow(rootHwnd, inspection.ProcessName);
                    break;

                case PsButtonOutcome.LeaveSteamNativeOverlay:
                    _logger.Info(
                        $"Botão PS em jogo da Steam ({inspection.ProcessName ?? "desconhecido"}): mantendo menu lateral nativo da Steam sem minimizar.");
                    break;

                case PsButtonOutcome.SendSteamOverlayShortcut:
                    _logger.Info(
                        $"Botão PS em jogo da Steam ({inspection.ProcessName ?? "desconhecido"}): enviando Shift+Tab para abrir o painel da Steam.");
                    ScheduleKeyChord(VkLShift, ScanLShift, 0, VkTab, ScanTab, 0);
                    break;

                case PsButtonOutcome.None:
                default:
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.Error("Falha ao processar ação do botão PS para a janela em primeiro plano.", ex);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cts.Cancel();
        _cts.Dispose();
    }

    private ForegroundInspection InspectForegroundWindow(nint rootHwnd)
    {
        string? className = GetWindowClassName(rootHwnd);
        _ = GetWindowThreadProcessId(rootHwnd, out uint pid);

        if (pid == 0)
        {
            return new ForegroundInspection(
                new ForegroundProcessContext(false, false, false, false, false),
                null);
        }

        bool isOwnProcess = unchecked((int)pid) == _currentProcessId;
        string? fullPath = TryGetProcessFullPath(pid);
        string? processName = ExtractFileName(fullPath) ?? TryGetProcessNameFallback(pid);

        bool isShell = PsButtonActionClassifier.IsShellOrDesktopWindow(className, processName);
        bool isSteamClient = PsButtonActionClassifier.IsSteamClientProcessName(processName);
        bool isSteamGame = false;

        if (!isOwnProcess && !isShell && !isSteamClient)
        {
            isSteamGame = IsSteamGameProcess(pid, fullPath);
        }

        var context = new ForegroundProcessContext(
            HasWindow: true,
            IsOwnProcess: isOwnProcess,
            IsShellOrDesktop: isShell,
            IsSteamClientProcess: isSteamClient,
            IsSteamGameProcess: isSteamGame);

        return new ForegroundInspection(context, processName);
    }

    private void MinimizeForegroundWindow(nint rootHwnd, string? processName)
    {
        _logger.Info($"Botão PS em aplicativo/jogo fora da Steam ({processName ?? "desconhecido"}): minimizando janela.");
        _ = ShowWindowAsync(rootHwnd, SwMinimize);

        CancellationToken ct = _cts.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(MinimizeVerifyDelayMs, ct).ConfigureAwait(false);
                if (_disposed || ct.IsCancellationRequested)
                {
                    return;
                }

                nint currentForeground = GetForegroundWindow();
                nint currentRoot = currentForeground != nint.Zero ? GetAncestor(currentForeground, GaRoot) : nint.Zero;
                if (currentRoot == nint.Zero)
                {
                    currentRoot = currentForeground;
                }

                // Jogos DirectX/Vulkan em tela cheia exclusiva podem ignorar SW_MINIMIZE; Win+D funciona como fallback seguro.
                if (!IsIconic(rootHwnd) && currentRoot == rootHwnd)
                {
                    _logger.Info(
                        $"Janela ({processName ?? "desconhecido"}) permaneceu em primeiro plano após minimizar; aplicando fallback Win+D.");
                    await SendKeyChordAsync(
                        VkLWin,
                        ScanLWin,
                        KeyboardEventFlags.ExtendedKey,
                        VkD,
                        ScanD,
                        0,
                        ct).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // Encerramento do app.
            }
            catch (Exception ex)
            {
                _logger.Warn($"Falha no fallback Win+D após tentativa de minimizar janela: {ex.Message}");
            }
        });
    }

    private void ScheduleKeyChord(
        ushort modifierVk,
        ushort modifierScan,
        uint modifierBaseFlags,
        ushort keyVk,
        ushort keyScan,
        uint keyBaseFlags)
    {
        CancellationToken ct = _cts.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                await SendKeyChordAsync(
                    modifierVk,
                    modifierScan,
                    modifierBaseFlags,
                    keyVk,
                    keyScan,
                    keyBaseFlags,
                    ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Encerramento do app.
            }
            catch (Exception ex)
            {
                _logger.Warn($"Falha ao enviar atalho de teclado pelo botão PS: {ex.Message}");
            }
        });
    }

    internal Task SendSteamOverlayShortcutAsync(CancellationToken ct) =>
        SendKeyChordAsync(VkLShift, ScanLShift, 0, VkTab, ScanTab, 0, ct);

    internal Task SendMinimizeFallbackShortcutAsync(CancellationToken ct) =>
        SendKeyChordAsync(VkLWin, ScanLWin, KeyboardEventFlags.ExtendedKey, VkD, ScanD, 0, ct);

    private async Task SendKeyChordAsync(
        ushort modifierVk,
        ushort modifierScan,
        uint modifierBaseFlags,
        ushort keyVk,
        ushort keyScan,
        uint keyBaseFlags,
        CancellationToken ct)
    {
        if (Interlocked.CompareExchange(ref _shortcutInFlight, 1, 0) != 0)
        {
            return;
        }

        bool modifierDownSent = false;
        bool keyDownSent = false;

        try
        {
            SendSingleKeyboardInput(modifierVk, modifierScan, modifierBaseFlags);
            modifierDownSent = true;

            await Task.Delay(ModifierPreDelayMs, ct).ConfigureAwait(false);

            SendSingleKeyboardInput(keyVk, keyScan, keyBaseFlags);
            keyDownSent = true;

            await Task.Delay(ShortcutHoldMs, ct).ConfigureAwait(false);
        }
        finally
        {
            // Solta sempre na ordem inversa mesmo em cancelamento para nunca deixar Shift ou Win preso.
            if (keyDownSent)
            {
                SendSingleKeyboardInput(keyVk, keyScan, keyBaseFlags | KeyboardEventFlags.KeyUp);
            }

            if (modifierDownSent)
            {
                SendSingleKeyboardInput(modifierVk, modifierScan, modifierBaseFlags | KeyboardEventFlags.KeyUp);
            }

            Volatile.Write(ref _shortcutInFlight, 0);
        }
    }

    private void SendSingleKeyboardInput(ushort vk, ushort scanCode, uint flags)
    {
        Span<NativeInput> input = stackalloc NativeInput[1];
        input[0] = NativeInput.CreateKeyboard(vk, scanCode, flags);
        _ = _inputSender.Send(input);
    }

    private static bool IsSteamGameProcess(uint pid, string? fullPath)
    {
        if (PsButtonActionClassifier.IsSteamLibraryPath(fullPath))
        {
            return true;
        }

        if (IsDescendantOfSteam(pid))
        {
            return true;
        }

        return HasSteamGameModuleLoaded(pid);
    }

    private static unsafe bool IsDescendantOfSteam(uint pid)
    {
        nint snapshot = CreateToolhelp32Snapshot(Th32csSnapProcess, 0);
        if (snapshot == nint.Zero || snapshot == (nint)(-1))
        {
            return false;
        }

        try
        {
            var processMap = new Dictionary<uint, (uint ParentPid, string ExeName)>(128);
            ProcessEntry32W entry = default;
            entry.Size = (uint)sizeof(ProcessEntry32W);

            if (!Process32FirstW(snapshot, &entry))
            {
                return false;
            }

            do
            {
                string exeName = ReadExeFileName(&entry);
                processMap[entry.ProcessId] = (entry.ParentProcessId, exeName);
                entry.Size = (uint)sizeof(ProcessEntry32W);
            }
            while (Process32NextW(snapshot, &entry));

            uint currentPid = pid;
            Span<uint> visited = stackalloc uint[MaxAncestorHops + 1];
            int visitedCount = 0;

            for (int hop = 0; hop < MaxAncestorHops; hop++)
            {
                if (!processMap.TryGetValue(currentPid, out (uint ParentPid, string ExeName) current))
                {
                    break;
                }

                uint parentPid = current.ParentPid;
                if (parentPid == 0 || parentPid == currentPid)
                {
                    break;
                }

                bool alreadyVisited = false;
                for (int i = 0; i < visitedCount; i++)
                {
                    if (visited[i] == parentPid)
                    {
                        alreadyVisited = true;
                        break;
                    }
                }

                if (alreadyVisited)
                {
                    break;
                }

                visited[visitedCount++] = currentPid;

                if (!processMap.TryGetValue(parentPid, out (uint GrandParentPid, string ParentExeName) parent))
                {
                    break;
                }

                if (PsButtonActionClassifier.IsSteamClientProcessName(parent.ParentExeName))
                {
                    return true;
                }

                currentPid = parentPid;
            }

            return false;
        }
        catch
        {
            return false;
        }
        finally
        {
            CloseHandle(snapshot);
        }
    }

    private static bool HasSteamGameModuleLoaded(uint pid)
    {
        try
        {
            using Process process = Process.GetProcessById(unchecked((int)pid));
            foreach (ProcessModule module in process.Modules)
            {
                if (PsButtonActionClassifier.IsSteamGameModuleName(module.ModuleName) ||
                    PsButtonActionClassifier.IsSteamGameModuleName(module.FileName))
                {
                    return true;
                }
            }

            return false;
        }
        catch
        {
            // Processos elevados, protegidos ou de arquitetura diferente podem recusar enumeração de módulos.
            return false;
        }
    }

    private static unsafe string ReadExeFileName(ProcessEntry32W* entry)
    {
        ReadOnlySpan<char> chars = MemoryMarshal.Cast<ushort, char>(new ReadOnlySpan<ushort>(entry->ExeFile, 260));
        int nullIndex = chars.IndexOf('\0');
        ReadOnlySpan<char> trimmed = nullIndex >= 0 ? chars.Slice(0, nullIndex) : chars;
        return trimmed.IsEmpty ? string.Empty : new string(trimmed);
    }

    private static unsafe string? GetWindowClassName(nint hwnd)
    {
        char* buffer = stackalloc char[256];
        int length = GetClassNameW(hwnd, buffer, 256);
        return length > 0 ? new string(buffer, 0, length) : null;
    }

    private static unsafe string? TryGetProcessFullPath(uint processId)
    {
        nint handle = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (handle == nint.Zero)
        {
            return null;
        }

        try
        {
            char* buffer = stackalloc char[1024];
            uint size = 1024;
            if (QueryFullProcessImageNameW(handle, 0, buffer, ref size) && size > 0)
            {
                return new string(buffer, 0, (int)size);
            }

            return null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    private static string? ExtractFileName(string? fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath))
        {
            return null;
        }

        ReadOnlySpan<char> span = fullPath.AsSpan().Trim();
        int slashIndex = span.LastIndexOfAny('\\', '/');
        ReadOnlySpan<char> fileName = slashIndex >= 0 ? span.Slice(slashIndex + 1) : span;
        return fileName.IsEmpty ? null : new string(fileName);
    }

    private static string? TryGetProcessNameFallback(uint processId)
    {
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

    private readonly record struct ForegroundInspection(ForegroundProcessContext Context, string? ProcessName);

    [StructLayout(LayoutKind.Sequential)]
    internal unsafe struct ProcessEntry32W
    {
        public uint Size;
        public uint Usage;
        public uint ProcessId;
        public nuint DefaultHeapId;
        public uint ModuleId;
        public uint Threads;
        public uint ParentProcessId;
        public int PriorityClassBase;
        public uint Flags;
        public fixed ushort ExeFile[260];
    }

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    private static partial nint GetAncestor(nint hwnd, uint gaFlags);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static unsafe partial int GetClassNameW(nint hWnd, char* lpClassName, int nMaxCount);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindowAsync(nint hWnd, int nCmdShow);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(nint hWnd);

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
    private static partial nint CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool Process32FirstW(nint hSnapshot, ProcessEntry32W* lppe);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool Process32NextW(nint hSnapshot, ProcessEntry32W* lppe);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint hObject);
}
