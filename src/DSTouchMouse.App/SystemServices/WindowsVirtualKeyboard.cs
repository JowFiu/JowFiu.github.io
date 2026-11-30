using System.Diagnostics;
using System.Runtime.InteropServices;
using DSTouchMouse.Core.Logging;

namespace DSTouchMouse.App.SystemServices;

public sealed partial class WindowsVirtualKeyboard : IVirtualKeyboardToggler, IDisposable
{
    private const int ColdStartRetryDelayMs = 400;
    private const int ColdStartMaxAttempts = 3;

    private static readonly Guid UiHostNoLaunchClsid = new("4ce576fa-83dc-4f88-951c-9d0782b4e376");
    private static readonly Guid FrameworkInputPaneClsid = new("d5120aa3-46dc-44d5-b0dc-374ed5616d43");

    private readonly RollingFileLogger _logger;
    private readonly Action<Action>? _marshalToUiThread;
    private readonly CancellationTokenSource _disposeCts = new();
    private int _coldStartInProgress;
    private volatile bool _disposed;

    public WindowsVirtualKeyboard(RollingFileLogger logger, Action<Action>? marshalToUiThread = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
        _marshalToUiThread = marshalToUiThread;
    }

    public void Toggle()
    {
        if (_disposed || !OperatingSystem.IsWindows())
        {
            return;
        }

        if (TryToggleViaCom(out string? errorDetail))
        {
            _logger.Info("Teclado virtual do Windows alternado via atalho do controle.");
            return;
        }

        StartColdStartFallback(errorDetail);
    }

    public static string ResolveTabTipPath() =>
        ResolveTabTipPath(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFilesX86),
            File.Exists);

    internal static string ResolveTabTipPath(
        string? commonProgramFiles,
        string? commonProgramFilesX86,
        Func<string, bool> fileExists)
    {
        ArgumentNullException.ThrowIfNull(fileExists);

        if (!string.IsNullOrWhiteSpace(commonProgramFiles))
        {
            string primary = Path.Combine(commonProgramFiles, "microsoft shared", "ink", "TabTip.exe");
            if (fileExists(primary))
            {
                return primary;
            }
        }

        if (!string.IsNullOrWhiteSpace(commonProgramFilesX86))
        {
            string secondary = Path.Combine(commonProgramFilesX86, "microsoft shared", "ink", "TabTip.exe");
            if (fileExists(secondary))
            {
                return secondary;
            }
        }

        if (!string.IsNullOrWhiteSpace(commonProgramFiles))
        {
            return Path.Combine(commonProgramFiles, "microsoft shared", "ink", "TabTip.exe");
        }

        return "TabTip.exe";
    }

    internal static bool IsRectVisible(int left, int top, int right, int bottom) =>
        right > left && bottom > top;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _disposeCts.Cancel();
        _disposeCts.Dispose();
    }

    private bool TryToggleViaCom(out string? errorDetail)
    {
        object? host = null;
        try
        {
            Type? hostType = Type.GetTypeFromCLSID(UiHostNoLaunchClsid);
            if (hostType is null)
            {
                errorDetail = "CLSID UIHostNoLaunch indisponível.";
                return false;
            }

            host = Activator.CreateInstance(hostType);
            if (host is not ITipInvocation tipInvocation)
            {
                errorDetail = "Interface ITipInvocation indisponível.";
                return false;
            }

            int hr = tipInvocation.Toggle(GetDesktopWindow());
            if (hr < 0)
            {
                errorDetail = $"ITipInvocation.Toggle retornou HRESULT 0x{unchecked((uint)hr):X8}.";
                return false;
            }

            errorDetail = null;
            return true;
        }
        catch (COMException ex)
        {
            errorDetail = $"COMException 0x{unchecked((uint)ex.HResult):X8}: {ex.Message}";
            return false;
        }
        catch (Exception ex)
        {
            errorDetail = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }
        finally
        {
            ReleaseComObjectSafely(host);
        }
    }

    private void StartColdStartFallback(string? initialError)
    {
        if (Interlocked.CompareExchange(ref _coldStartInProgress, 1, 0) != 0)
        {
            return;
        }

        try
        {
            string tabTipPath = ResolveTabTipPath();
            _logger.Info($"Iniciando TabTip.exe para abrir o teclado virtual ({initialError ?? "servidor COM ainda não iniciado"}).");

            using Process? started = Process.Start(new ProcessStartInfo
            {
                FileName = tabTipPath,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            Interlocked.Exchange(ref _coldStartInProgress, 0);
            _logger.Warn($"Não foi possível abrir o teclado virtual do Windows (TabTip.exe): {ex.Message}");
            return;
        }

        CancellationToken ct = _disposeCts.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                string? lastError = null;
                for (int attempt = 1; attempt <= ColdStartMaxAttempts; attempt++)
                {
                    await Task.Delay(ColdStartRetryDelayMs, ct).ConfigureAwait(false);
                    if (_disposed)
                    {
                        return;
                    }

                    (bool completed, string? attemptError) = await RunOnUiThreadAsync(
                        TryEnsureVisibleAfterColdStart,
                        ct).ConfigureAwait(false);

                    if (completed)
                    {
                        return;
                    }

                    lastError = attemptError;
                }

                if (!string.IsNullOrWhiteSpace(lastError))
                {
                    _logger.Warn($"Não foi possível alternar o teclado virtual após iniciar TabTip.exe ({lastError}).");
                }
            }
            catch (OperationCanceledException)
            {
                // Aplicativo encerrando.
            }
            catch (Exception ex)
            {
                _logger.Warn($"Falha ao confirmar exibição do teclado virtual após iniciar TabTip.exe: {ex.Message}");
            }
            finally
            {
                Interlocked.Exchange(ref _coldStartInProgress, 0);
            }
        });
    }

    private (bool Completed, string? ErrorDetail) TryEnsureVisibleAfterColdStart()
    {
        if (_disposed || !OperatingSystem.IsWindows())
        {
            return (true, null);
        }

        if (IsTouchKeyboardVisible())
        {
            _logger.Info("Teclado virtual do Windows aberto após inicialização do TabTip.exe.");
            return (true, null);
        }

        if (TryToggleViaCom(out string? retryError))
        {
            _logger.Info("Teclado virtual do Windows exibido via COM após iniciar TabTip.exe.");
            return (true, null);
        }

        return (false, retryError);
    }

    private async Task<T> RunOnUiThreadAsync<T>(Func<T> func, CancellationToken ct)
    {
        if (_marshalToUiThread is null)
        {
            return func();
        }

        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        using CancellationTokenRegistration reg = ct.Register(() => tcs.TrySetCanceled(ct));

        _marshalToUiThread(() =>
        {
            if (ct.IsCancellationRequested || _disposed)
            {
                tcs.TrySetCanceled(ct);
                return;
            }

            try
            {
                tcs.TrySetResult(func());
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        });

        return await tcs.Task.ConfigureAwait(false);
    }

    private static bool IsTouchKeyboardVisible()
    {
        object? paneObj = null;
        try
        {
            Type? paneType = Type.GetTypeFromCLSID(FrameworkInputPaneClsid);
            if (paneType is null)
            {
                return false;
            }

            paneObj = Activator.CreateInstance(paneType);
            if (paneObj is not IFrameworkInputPane pane)
            {
                return false;
            }

            int hr = pane.Location(out NativeRect rect);
            return hr >= 0 && IsRectVisible(rect.Left, rect.Top, rect.Right, rect.Bottom);
        }
        catch
        {
            return false;
        }
        finally
        {
            ReleaseComObjectSafely(paneObj);
        }
    }

    private static void ReleaseComObjectSafely(object? comObject)
    {
        if (comObject is not null && OperatingSystem.IsWindows() && Marshal.IsComObject(comObject))
        {
            try
            {
                Marshal.FinalReleaseComObject(comObject);
            }
            catch
            {
                // Ignora erro na liberação final de COM.
            }
        }
    }

    [LibraryImport("user32.dll")]
    private static partial nint GetDesktopWindow();

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [ComImport]
    [Guid("37c994e7-432b-4834-a2f7-dce1f13b834b")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ITipInvocation
    {
        [PreserveSig]
        int Toggle(nint hwnd);
    }

    [ComImport]
    [Guid("5752238b-24f0-495a-82f1-2fd593056796")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFrameworkInputPane
    {
        [PreserveSig]
        int Advise(nint pWindow, nint pHandler, out uint pdwCookie);

        [PreserveSig]
        int AdviseWithHWND(nint hwnd, nint pHandler, out uint pdwCookie);

        [PreserveSig]
        int Unadvise(uint dwCookie);

        [PreserveSig]
        int Location(out NativeRect prcInputPaneScreenLocation);
    }
}
