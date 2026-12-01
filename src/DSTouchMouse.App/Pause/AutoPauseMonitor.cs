using System.Diagnostics;
using DSTouchMouse.App.Hid;
using DSTouchMouse.Core.Configuration;
using DSTouchMouse.Core.Logging;
using DSTouchMouse.Core.Pause;

namespace DSTouchMouse.App.Pause;

internal sealed class AutoPauseMonitor : IDisposable
{
    private const int ProcessCheckIntervalMs = 3000;

    private readonly DualSenseHidService _hidService;
    private readonly RollingFileLogger _logger;
    private readonly ForegroundWindowMonitor _foregroundMonitor;
    private readonly System.Windows.Forms.Timer _processTimer;

    private bool _isFullscreen;
    private bool _isAlwaysPauseProcessRunning;
    private bool _isSteamRunning;
    private bool _isDs4WindowsRunning;
    private bool _disposed;

    public AutoPauseMonitor(DualSenseHidService hidService, RollingFileLogger logger)
    {
        ArgumentNullException.ThrowIfNull(hidService);
        ArgumentNullException.ThrowIfNull(logger);

        _hidService = hidService;
        _logger = logger;
        _foregroundMonitor = new ForegroundWindowMonitor(logger);
        _foregroundMonitor.ForegroundChanged += OnForegroundChanged;

        // Verificação da lista de processos no máximo a cada 3 segundos (sem polling rápido).
        _processTimer = new System.Windows.Forms.Timer { Interval = ProcessCheckIntervalMs };
        _processTimer.Tick += (_, _) => EvaluateProcessesAndForeground();
    }

    public void Start()
    {
        if (_disposed)
        {
            return;
        }

        _foregroundMonitor.Start();
        EvaluateProcessesAndForeground();
        _processTimer.Start();
    }

    public void RefreshNow()
    {
        if (_disposed)
        {
            return;
        }

        EvaluateProcessesAndForeground();
    }

    public string? CaptureCurrentForegroundExecutableName() =>
        _disposed ? null : _foregroundMonitor.GetCurrentForegroundExecutableName();

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _processTimer.Stop();
        _processTimer.Dispose();
        _foregroundMonitor.ForegroundChanged -= OnForegroundChanged;
        _foregroundMonitor.Dispose();
    }

    private void OnForegroundChanged(ForegroundWindowInfo? info)
    {
        if (_disposed)
        {
            return;
        }

        Settings settings = _hidService.CurrentSettings;
        if (!settings.PauseInFullscreen && settings.AlwaysPauseFor.Count == 0)
        {
            _isFullscreen = false;
            PushSignals(_isAlwaysPauseProcessRunning);
            return;
        }

        _isFullscreen = settings.PauseInFullscreen && info is not null && FullscreenClassifier.IsFullscreen(info.Value);

        // Também reavalia se o processo em primeiro plano pertence à lista AlwaysPauseFor.
        bool foregroundMatchesAlwaysPause = false;
        if (info?.ProcessName is not null && settings.AlwaysPauseFor.Count > 0)
        {
            string[] single = [info.Value.ProcessName];
            (_, _, foregroundMatchesAlwaysPause) = PauseEvaluator.InspectProcesses(single, settings);
        }

        bool alwaysPause = _isAlwaysPauseProcessRunning || foregroundMatchesAlwaysPause;
        PushSignals(alwaysPause);
    }

    private void EvaluateProcessesAndForeground()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            Settings settings = _hidService.CurrentSettings;
            if (!settings.HasAnyAutoPauseRules())
            {
                _isFullscreen = false;
                _isSteamRunning = false;
                _isDs4WindowsRunning = false;
                _isAlwaysPauseProcessRunning = false;
                PushSignals(false);
                return;
            }

            // Reavalia janela em primeiro plano apenas se necessário.
            ForegroundWindowInfo? fgInfo = settings.PauseInFullscreen || settings.AlwaysPauseFor.Count > 0
                ? _foregroundMonitor.InspectCurrentForegroundWindow()
                : null;
            _isFullscreen = settings.PauseInFullscreen && fgInfo is not null && FullscreenClassifier.IsFullscreen(fgInfo.Value);

            bool needProcessScan =
                settings.PauseWhenSteamRunning ||
                settings.PauseWhenDs4WindowsRunning ||
                settings.AlwaysPauseFor.Count > 0;

            if (!needProcessScan)
            {
                _isSteamRunning = false;
                _isDs4WindowsRunning = false;
                _isAlwaysPauseProcessRunning = false;
                PushSignals(false);
                return;
            }

            Process[] processes = Process.GetProcesses();
            string[] names = new string[processes.Length];
            int count = 0;

            try
            {
                for (int i = 0; i < processes.Length; i++)
                {
                    try
                    {
                        string name = processes[i].ProcessName;
                        if (!string.IsNullOrWhiteSpace(name))
                        {
                            names[count++] = name;
                        }
                    }
                    catch
                    {
                        // Processo pode ter encerrado durante a enumeração.
                    }
                }
            }
            finally
            {
                for (int i = 0; i < processes.Length; i++)
                {
                    processes[i].Dispose();
                }
            }

            (bool steamRunning, bool ds4Running, bool alwaysPauseRunning) =
                PauseEvaluator.InspectProcesses(names.AsSpan(0, count), settings);

            if (!alwaysPauseRunning && fgInfo?.ProcessName is not null && settings.AlwaysPauseFor.Count > 0)
            {
                string[] single = [fgInfo.Value.ProcessName];
                (_, _, alwaysPauseRunning) = PauseEvaluator.InspectProcesses(single, settings);
            }

            _isSteamRunning = steamRunning;
            _isDs4WindowsRunning = ds4Running;
            _isAlwaysPauseProcessRunning = alwaysPauseRunning;

            PushSignals(_isAlwaysPauseProcessRunning);
        }
        catch (Exception ex)
        {
            _logger.Error("Erro durante verificação periódica de processos para pausa automática.", ex);
        }
    }

    private void PushSignals(bool alwaysPauseRunning)
    {
        _hidService.UpdateAutoPauseSignals(
            isFullscreenForeground: _isFullscreen,
            isAlwaysPauseProcessRunning: alwaysPauseRunning,
            isSteamRunning: _isSteamRunning,
            isDs4WindowsRunning: _isDs4WindowsRunning);
    }
}
