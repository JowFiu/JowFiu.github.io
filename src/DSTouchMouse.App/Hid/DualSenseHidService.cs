using System.Diagnostics;
using DSTouchMouse.App.Input;
using DSTouchMouse.Core.Configuration;
using DSTouchMouse.Core.Diagnostics;
using DSTouchMouse.Core.Gestures;
using DSTouchMouse.Core.Logging;
using DSTouchMouse.Core.Pause;
using DSTouchMouse.Core.Protocol;
using HidSharp;

namespace DSTouchMouse.App.Hid;

public sealed class DualSenseHidService : IDisposable
{
    private const int ReadTimeoutMs = 1000;
    private const int ReconnectRetryIntervalMs = 5000;
    private const double SimpleModeRetryWindowMs = 1000.0;

    private readonly GestureEngine _engine;
    private readonly SendInputMouse _mouse;
    private readonly RollingFileLogger _logger;
    private readonly RawCaptureRecorder _captureRecorder;

    private readonly Lock _engineLock = new();
    private readonly Lock _stateLock = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly ManualResetEventSlim _wakeEvent = new(false);

    private Thread? _readerThread;
    private HidStream? _activeStream;
    private volatile bool _disposed;
    private volatile bool _reactivateBluetoothFullModeRequested;

    private Settings _settings;
    private bool _manualPaused;
    private bool _isFullscreenForeground;
    private bool _isAlwaysPauseProcessRunning;
    private bool _isSteamRunning;
    private bool _isDs4WindowsRunning;
    private bool _sessionLocked;
    private bool _systemSuspended;

    // Live diagnostics state (updated without heap allocations on the hot path)
    private bool _isConnected;
    private ConnectionType _connection;
    private int _detectedControllerCount;
    private string? _controllerName;
    private byte? _lastReportId;
    private double _reportsPerSecond;
    private long _invalidCrcCount;
    private TouchPoint _touch0;
    private TouchPoint _touch1;
    private bool _psButton;
    private bool _touchpadClick;
    private bool _muteButton;
    private BatteryStatus _battery;
    private string? _alertMessage;
    private string? _lastLoggedAlert;

    public DualSenseHidService(
        Settings initialSettings,
        SendInputMouse mouse,
        RollingFileLogger logger)
    {
        ArgumentNullException.ThrowIfNull(initialSettings);
        ArgumentNullException.ThrowIfNull(mouse);
        ArgumentNullException.ThrowIfNull(logger);

        _settings = initialSettings.Normalize();
        _engine = new GestureEngine(_settings);
        _mouse = mouse;
        _logger = logger;
        _captureRecorder = new RawCaptureRecorder(logger);
        _captureRecorder.RecordingCompleted += OnRecordingCompleted;
    }

    public event Action? StateChanged;

    public event Action? VirtualKeyboardToggleRequested;

    public event Action? PsButtonPressed;

    public event Action<string, int>? CaptureCompleted;

    public Settings CurrentSettings
    {
        get
        {
            lock (_stateLock)
            {
                return _settings;
            }
        }
    }

    public bool IsManualPaused
    {
        get
        {
            lock (_stateLock)
            {
                return _manualPaused;
            }
        }
    }

    public void Start()
    {
        if (_readerThread is not null)
        {
            return;
        }

        DeviceList.Local.Changed += OnDeviceListChanged;

        _readerThread = new Thread(ReaderLoop)
        {
            Name = "DSTouchMouse.HidReader",
            IsBackground = true,
        };
        _readerThread.Start();
    }

    public void UpdateSettings(Settings newSettings)
    {
        ArgumentNullException.ThrowIfNull(newSettings);
        Settings normalized = newSettings.Normalize();
        bool shouldRequestFullMode = false;

        lock (_stateLock)
        {
            bool wasFullMode = _settings.ActivateFullBluetoothMode;
            _settings = normalized;
            if (!wasFullMode && normalized.ActivateFullBluetoothMode &&
                _isConnected && _connection == ConnectionType.Bluetooth)
            {
                shouldRequestFullMode = true;
            }
        }

        lock (_engineLock)
        {
            _engine.UpdateSettings(normalized);
        }

        SyncPauseStateToEngine();

        if (shouldRequestFullMode)
        {
            _reactivateBluetoothFullModeRequested = true;
            _wakeEvent.Set();
        }

        NotifyStateChanged();
    }

    public void UpdateAutoPauseSignals(
        bool isFullscreenForeground,
        bool isAlwaysPauseProcessRunning,
        bool isSteamRunning,
        bool isDs4WindowsRunning)
    {
        PauseReason previousReasons;
        PauseReason currentReasons;

        lock (_stateLock)
        {
            previousReasons = ComputePauseReasonsLocked();
            _isFullscreenForeground = isFullscreenForeground;
            _isAlwaysPauseProcessRunning = isAlwaysPauseProcessRunning;
            _isSteamRunning = isSteamRunning;
            _isDs4WindowsRunning = isDs4WindowsRunning;
            currentReasons = ComputePauseReasonsLocked();
        }

        if (previousReasons != currentReasons)
        {
            _logger.Info($"Estado de pausa alterado: {PauseEvaluator.FormatStatusPtBr(currentReasons)}.");
            SyncPauseStateToEngine();
            NotifyStateChanged();
        }
    }

    public void SetManualPaused(bool paused)
    {
        bool changed;
        lock (_stateLock)
        {
            changed = _manualPaused != paused;
            _manualPaused = paused;
        }

        if (changed)
        {
            _logger.Info(paused ? "Touchpad pausado manualmente." : "Touchpad reativado manualmente.");
            SyncPauseStateToEngine();
            NotifyStateChanged();
        }
    }

    public void ToggleManualPaused()
    {
        bool newPaused;
        lock (_stateLock)
        {
            _manualPaused = !_manualPaused;
            newPaused = _manualPaused;
        }

        _logger.Info(newPaused ? "Touchpad pausado manualmente." : "Touchpad reativado manualmente.");
        SyncPauseStateToEngine();
        NotifyStateChanged();
    }

    public void OnSessionLockChanged(bool locked)
    {
        bool changed;
        lock (_stateLock)
        {
            changed = _sessionLocked != locked;
            _sessionLocked = locked;
        }

        if (changed)
        {
            _logger.Info(locked ? "Sessão do Windows bloqueada; pausando touchpad." : "Sessão do Windows desbloqueada.");
            SyncPauseStateToEngine();
            NotifyStateChanged();
        }
    }

    public void OnPowerSuspend()
    {
        lock (_stateLock)
        {
            _systemSuspended = true;
        }

        _logger.Info("Sistema entrando em suspensão; soltando botões e fechando conexão HID.");
        SyncPauseStateToEngine();
        ResetEngineAndReleaseButtons();
        CloseActiveStreamSafely();
        NotifyStateChanged();
    }

    public void OnPowerResume()
    {
        lock (_stateLock)
        {
            _systemSuspended = false;
        }

        _logger.Info("Sistema retornou da suspensão; disparando reconexão do controle.");
        SyncPauseStateToEngine();
        _wakeEvent.Set();
        NotifyStateChanged();
    }

    public void TriggerReconnect()
    {
        _wakeEvent.Set();
    }

    public string StartCapture(string capturesDirectory, TimeSpan duration)
    {
        ConnectionType connection;
        lock (_stateLock)
        {
            connection = _isConnected ? _connection : ConnectionType.Unknown;
        }

        string path = _captureRecorder.Start(capturesDirectory, connection, duration);
        NotifyStateChanged();
        return path;
    }

    public void CheckCaptureTimeout()
    {
        _captureRecorder.CheckTimeout();
    }

    public void ReleaseButtonsAndReset()
    {
        ResetEngineAndReleaseButtons();
    }

    public DiagnosticsSnapshot GetSnapshot()
    {
        lock (_stateLock)
        {
            return new DiagnosticsSnapshot(
                IsConnected: _isConnected,
                Connection: _connection,
                DetectedControllerCount: _detectedControllerCount,
                ControllerName: _controllerName,
                LastReportId: _lastReportId,
                ReportsPerSecond: _reportsPerSecond,
                InvalidCrcCount: Interlocked.Read(ref _invalidCrcCount),
                Touch0: _touch0,
                Touch1: _touch1,
                PsButton: _psButton,
                TouchpadClick: _touchpadClick,
                MuteButton: _muteButton,
                Battery: _battery,
                PauseReasons: ComputePauseReasonsLocked(),
                AlertMessage: _alertMessage,
                IsRecording: _captureRecorder.IsRecording,
                RecordingRemainingSeconds: _captureRecorder.GetRemainingSeconds(),
                LastCapturePath: _captureRecorder.LastCompletedPath);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        DeviceList.Local.Changed -= OnDeviceListChanged;
        _captureRecorder.RecordingCompleted -= OnRecordingCompleted;
        _captureRecorder.Dispose();

        _cts.Cancel();
        CloseActiveStreamSafely();
        _wakeEvent.Set();

        if (_readerThread is not null && _readerThread.IsAlive)
        {
            _readerThread.Join(TimeSpan.FromSeconds(2));
        }

        ResetEngineAndReleaseButtons();
        _wakeEvent.Dispose();
        _cts.Dispose();
    }

    private void OnDeviceListChanged(object? sender, DeviceListChangedEventArgs e)
    {
        if (!_disposed)
        {
            try
            {
                int count = FindSupportedControllers().Count;
                bool changed = false;
                lock (_stateLock)
                {
                    if (_isConnected && _detectedControllerCount != count)
                    {
                        _detectedControllerCount = count;
                        changed = true;
                    }
                }

                if (changed)
                {
                    NotifyStateChanged();
                }
            }
            catch
            {
                // A thread de leitura tratará reconexão normalmente.
            }
        }

        _wakeEvent.Set();
    }

    private void OnRecordingCompleted(string path, int recordCount)
    {
        NotifyStateChanged();
        CaptureCompleted?.Invoke(path, recordCount);
    }

    private void ReaderLoop()
    {
        CancellationToken ct = _cts.Token;
        GestureAction[] actionBuffer = new GestureAction[GestureEngine.MaxActionsPerFrame];

        while (!ct.IsCancellationRequested)
        {
            _wakeEvent.Reset();

            if (IsSystemSuspended())
            {
                WaitForReconnectSignal(ReconnectRetryIntervalMs, ct);
                continue;
            }

            try
            {
                List<(HidDevice Device, ControllerCandidate Candidate, int MaxInputLength)> candidates = FindSupportedControllers();
                int count = candidates.Count;

                if (count == 0)
                {
                    bool hidHideInstalled = HidHideDetector.IsInstalled();
                    string? alert = hidHideInstalled ? ControllerStatusFormatter.HidHideHiddenStatus : null;
                    UpdateDisconnectedState(detectedCount: 0, alertMessage: alert);
                    WaitForReconnectSignal(ReconnectRetryIntervalMs, ct);
                    continue;
                }

                ControllerCandidate[] candidateArray = new ControllerCandidate[count];
                for (int i = 0; i < count; i++)
                {
                    candidateArray[i] = candidates[i].Candidate;
                }

                int selectedIndex = ControllerSelector.SelectPrimaryIndex(candidateArray);
                (HidDevice device, ControllerCandidate selected, int maxInputLength) = candidates[selectedIndex];
                ConnectionType connection = selected.Connection;
                string controllerName = selected.ModelName;

                if (!TryOpenShared(device, out HidStream? stream) || stream is null)
                {
                    UpdateDisconnectedState(
                        detectedCount: count,
                        alertMessage: ControllerStatusFormatter.ExclusiveUseStatus);
                    WaitForReconnectSignal(ReconnectRetryIntervalMs, ct);
                    continue;
                }

                using (stream)
                {
                    lock (_stateLock)
                    {
                        _activeStream = stream;
                    }

                    try
                    {
                        RunConnectedSession(device, stream, connection, maxInputLength, controllerName, count, actionBuffer, ct);
                    }
                    finally
                    {
                        lock (_stateLock)
                        {
                            if (ReferenceEquals(_activeStream, stream))
                            {
                                _activeStream = null;
                            }
                        }

                        ResetEngineAndReleaseButtons();
                        _captureRecorder.Stop();
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.Error("Exceção não tratada no loop de leitura HID; soltando botões e tentando reconectar.", ex);
                ResetEngineAndReleaseButtons();
                UpdateDisconnectedState(detectedCount: 0, alertMessage: null);
                WaitForReconnectSignal(ReconnectRetryIntervalMs, ct);
            }
        }
    }

    private void RunConnectedSession(
        HidDevice device,
        HidStream stream,
        ConnectionType connection,
        int maxInputLength,
        string controllerName,
        int detectedCount,
        GestureAction[] actionBuffer,
        CancellationToken ct)
    {
        stream.ReadTimeout = ReadTimeoutMs;

        int bufferLength = maxInputLength > 0 ? maxInputLength : DualSenseConstants.BluetoothInputReportLength;
        byte[] readBuffer = new byte[bufferLength];
        byte[]? featureBuffer = null;

        int fullModeAttempts = 0;
        long firstSimpleReportTicks = 0;
        bool simpleModeAlertActive = false;

        bool activateFullBt = CurrentSettings.ActivateFullBluetoothMode;
        if (connection == ConnectionType.Bluetooth && activateFullBt)
        {
            featureBuffer = CreateFeatureBuffer(device);
            TryActivateBluetoothFullMode(stream, featureBuffer);
            fullModeAttempts = 1;
        }

        _logger.Info(
            $"Controle conectado: {controllerName} ({ControllerStatusFormatter.FormatConnectionShort(connection)}). Controles detectados: {detectedCount}.");

        lock (_stateLock)
        {
            _isConnected = true;
            _connection = connection;
            _detectedControllerCount = detectedCount;
            _controllerName = controllerName;
            _lastReportId = null;
            _reportsPerSecond = 0;
            _touch0 = TouchPoint.Inactive;
            _touch1 = TouchPoint.Inactive;
            _psButton = false;
            _touchpadClick = false;
            _muteButton = false;
            _battery = default;
            _alertMessage = null;
            _lastLoggedAlert = null;
        }

        SyncPauseStateToEngine();
        NotifyStateChanged();

        long sessionStartTicks = Stopwatch.GetTimestamp();
        long rateWindowStartTicks = sessionStartTicks;
        int reportsInWindow = 0;

        while (!ct.IsCancellationRequested && !IsSystemSuspended())
        {
            if (_reactivateBluetoothFullModeRequested && connection == ConnectionType.Bluetooth)
            {
                _reactivateBluetoothFullModeRequested = false;
                featureBuffer ??= CreateFeatureBuffer(device);
                TryActivateBluetoothFullMode(stream, featureBuffer);
                fullModeAttempts = Math.Max(fullModeAttempts, 1);
                firstSimpleReportTicks = 0;
            }

            int bytesRead;
            try
            {
                bytesRead = stream.Read(readBuffer, 0, readBuffer.Length);
            }
            catch (TimeoutException)
            {
                _captureRecorder.CheckTimeout();
                lock (_stateLock)
                {
                    _reportsPerSecond = 0;
                }

                reportsInWindow = 0;
                rateWindowStartTicks = Stopwatch.GetTimestamp();

                if (ShouldSwitchActiveController(connection, device.DevicePath))
                {
                    _logger.Info("Controle desconectado ou nova conexão preferencial detectada após timeout de leitura; alternando.");
                    break;
                }

                continue;
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException)
            {
                if (!ct.IsCancellationRequested && !IsSystemSuspended())
                {
                    _logger.Info($"Controle desconectado ({ex.GetType().Name}). Aguardando reconexão.");
                }

                break;
            }

            if (bytesRead <= 0)
            {
                continue;
            }

            long nowTicks = Stopwatch.GetTimestamp();
            ReadOnlySpan<byte> rawSpan = readBuffer.AsSpan(0, bytesRead);

            _captureRecorder.RecordIfActive(rawSpan);

            reportsInWindow++;
            double windowElapsedSeconds = Stopwatch.GetElapsedTime(rateWindowStartTicks, nowTicks).TotalSeconds;
            double? updatedRate = null;
            if (windowElapsedSeconds >= 1.0)
            {
                updatedRate = reportsInWindow / windowElapsedSeconds;
                reportsInWindow = 0;
                rateWindowStartTicks = nowTicks;
            }

            byte reportId = rawSpan[0];
            ReportParseStatus parseStatus = DualSenseReportParser.TryParse(rawSpan, connection, out DualSenseReport parsed);

            if (parseStatus == ReportParseStatus.InvalidCrc)
            {
                Interlocked.Increment(ref _invalidCrcCount);
                lock (_stateLock)
                {
                    _lastReportId = reportId;
                    if (updatedRate.HasValue)
                    {
                        _reportsPerSecond = updatedRate.Value;
                    }
                }

                continue;
            }

            if (parseStatus == ReportParseStatus.BluetoothSimpleMode)
            {
                bool notifyUi = false;
                bool allowFullMode = CurrentSettings.ActivateFullBluetoothMode;

                if (!allowFullMode)
                {
                    if (!simpleModeAlertActive)
                    {
                        simpleModeAlertActive = true;
                        notifyUi = SetAlertMessage(ControllerStatusFormatter.BluetoothSimpleModeStatus);
                    }
                }
                else
                {
                    if (firstSimpleReportTicks == 0)
                    {
                        firstSimpleReportTicks = nowTicks;
                    }
                    else
                    {
                        double simpleElapsedMs = Stopwatch.GetElapsedTime(firstSimpleReportTicks, nowTicks).TotalMilliseconds;
                        if (fullModeAttempts < 2 && simpleElapsedMs >= SimpleModeRetryWindowMs)
                        {
                            featureBuffer ??= CreateFeatureBuffer(device);
                            _logger.Info("Reports 0x01 persistiram por ~1 s no Bluetooth; tentando feature report 0x05 novamente.");
                            TryActivateBluetoothFullMode(stream, featureBuffer);
                            fullModeAttempts = 2;
                            firstSimpleReportTicks = nowTicks;
                        }
                        else if (fullModeAttempts >= 2 && simpleElapsedMs >= SimpleModeRetryWindowMs && !simpleModeAlertActive)
                        {
                            simpleModeAlertActive = true;
                            notifyUi = SetAlertMessage(ControllerStatusFormatter.BluetoothSimpleModeStatus);
                        }
                    }
                }

                lock (_stateLock)
                {
                    _lastReportId = reportId;
                    if (updatedRate.HasValue)
                    {
                        _reportsPerSecond = updatedRate.Value;
                    }
                }

                if (notifyUi)
                {
                    NotifyStateChanged();
                }

                continue;
            }

            if (parseStatus != ReportParseStatus.Success)
            {
                lock (_stateLock)
                {
                    _lastReportId = reportId;
                    if (updatedRate.HasValue)
                    {
                        _reportsPerSecond = updatedRate.Value;
                    }
                }

                continue;
            }

            // Valid full report received!
            bool batteryOrAlertChanged = false;
            if (simpleModeAlertActive || firstSimpleReportTicks != 0)
            {
                simpleModeAlertActive = false;
                firstSimpleReportTicks = 0;
                batteryOrAlertChanged |= ClearAlertMessage();
            }

            lock (_stateLock)
            {
                _lastReportId = reportId;
                if (updatedRate.HasValue)
                {
                    _reportsPerSecond = updatedRate.Value;
                }

                _touch0 = parsed.Touch0;
                _touch1 = parsed.Touch1;
                _psButton = parsed.PsButton;
                _touchpadClick = parsed.TouchpadClick;
                _muteButton = parsed.MuteButton;

                if (_battery.State != parsed.Battery.State || _battery.Percentage != parsed.Battery.Percentage)
                {
                    _battery = parsed.Battery;
                    batteryOrAlertChanged = true;
                }
            }

            TimeSpan timestamp = Stopwatch.GetElapsedTime(sessionStartTicks, nowTicks);
            TouchFrame frame = parsed.ToTouchFrame(timestamp);

            bool toggleRequested = false;
            bool virtualKeyboardToggleRequested = false;
            bool psButtonPressed = false;
            lock (_engineLock)
            {
                int actionCount = _engine.ProcessFrame(in frame, actionBuffer);
                if (actionCount > 0)
                {
                    for (int i = 0; i < actionCount; i++)
                    {
                        GestureActionKind kind = actionBuffer[i].Kind;
                        if (kind == GestureActionKind.ToggleRequested)
                        {
                            toggleRequested = true;
                        }
                        else if (kind == GestureActionKind.VirtualKeyboardToggleRequested)
                        {
                            virtualKeyboardToggleRequested = true;
                        }
                        else if (kind == GestureActionKind.PsButtonPressed)
                        {
                            psButtonPressed = true;
                        }
                    }

                    _mouse.ApplyActions(actionBuffer.AsSpan(0, actionCount));
                }
            }

            if (toggleRequested)
            {
                ToggleManualPaused();
            }
            else if (batteryOrAlertChanged)
            {
                NotifyStateChanged();
            }

            if (virtualKeyboardToggleRequested)
            {
                NotifyVirtualKeyboardToggleRequested();
            }

            if (psButtonPressed)
            {
                NotifyPsButtonPressed();
            }
        }

        UpdateDisconnectedState(detectedCount: 0, alertMessage: null);
    }

    private static List<(HidDevice Device, ControllerCandidate Candidate, int MaxInputLength)> FindSupportedControllers()
    {
        var results = new List<(HidDevice, ControllerCandidate, int)>(2);

        foreach (HidDevice device in DeviceList.Local.GetHidDevices(DualSenseConstants.VendorId))
        {
            if (!DualSenseConstants.IsSupportedDevice(device.VendorID, device.ProductID))
            {
                continue;
            }

            int maxInputLength;
            try
            {
                maxInputLength = device.GetMaxInputReportLength();
            }
            catch
            {
                continue;
            }

            ConnectionType connection = DualSenseConstants.DetectConnectionType(maxInputLength, device.DevicePath);
            if (connection == ConnectionType.Unknown)
            {
                continue;
            }

            var candidate = new ControllerCandidate(
                device.DevicePath ?? string.Empty,
                device.VendorID,
                device.ProductID,
                connection);
            results.Add((device, candidate, maxInputLength));
        }

        return results;
    }

    private static bool ShouldSwitchActiveController(ConnectionType activeConnection, string activeDevicePath)
    {
        try
        {
            List<(HidDevice Device, ControllerCandidate Candidate, int MaxInputLength)> available = FindSupportedControllers();
            ControllerCandidate[] candidates = new ControllerCandidate[available.Count];
            for (int i = 0; i < available.Count; i++)
            {
                candidates[i] = available[i].Candidate;
            }

            return ControllerSelector.ShouldSwitchToBetterConnection(activeConnection, activeDevicePath, candidates);
        }
        catch
        {
            return false;
        }
    }

    private bool TryOpenShared(HidDevice device, out HidStream? stream)
    {
        try
        {
            return device.TryOpen(out stream);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            _logger.Warn($"Falha ao abrir controle em modo compartilhado: {ex.Message}");
            stream = null;
            return false;
        }
    }

    private static byte[] CreateFeatureBuffer(HidDevice device)
    {
        int length = 0;
        try
        {
            length = device.GetMaxFeatureReportLength();
        }
        catch
        {
            // Mantém fallback abaixo.
        }

        return new byte[length > 0 ? length : 64];
    }

    private void TryActivateBluetoothFullMode(HidStream stream, byte[] featureBuffer)
    {
        try
        {
            Array.Clear(featureBuffer);
            featureBuffer[0] = DualSenseConstants.BluetoothCalibrationFeatureReportId;
            stream.GetFeature(featureBuffer);
            _logger.Info("Feature report 0x05 lido para ativar modo completo Bluetooth (0x31).");
        }
        catch (Exception ex)
        {
            _logger.Warn($"Não foi possível ler o feature report 0x05 no Bluetooth: {ex.Message}");
        }
    }

    private void UpdateDisconnectedState(int detectedCount, string? alertMessage)
    {
        bool changed = false;

        lock (_stateLock)
        {
            if (_isConnected ||
                _detectedControllerCount != detectedCount ||
                !string.Equals(_alertMessage, alertMessage, StringComparison.Ordinal))
            {
                changed = true;
            }

            _isConnected = false;
            _connection = ConnectionType.Unknown;
            _detectedControllerCount = detectedCount;
            _controllerName = null;
            _lastReportId = null;
            _reportsPerSecond = 0;
            _touch0 = TouchPoint.Inactive;
            _touch1 = TouchPoint.Inactive;
            _psButton = false;
            _touchpadClick = false;
            _muteButton = false;
            _battery = default;
            _alertMessage = alertMessage;

            if (!string.IsNullOrWhiteSpace(alertMessage) &&
                !string.Equals(_lastLoggedAlert, alertMessage, StringComparison.Ordinal))
            {
                _lastLoggedAlert = alertMessage;
                _logger.Warn(alertMessage);
            }
            else if (string.IsNullOrWhiteSpace(alertMessage))
            {
                _lastLoggedAlert = null;
            }
        }

        if (changed)
        {
            NotifyStateChanged();
        }
    }

    private bool SetAlertMessage(string message)
    {
        lock (_stateLock)
        {
            if (string.Equals(_alertMessage, message, StringComparison.Ordinal))
            {
                return false;
            }

            _alertMessage = message;
            if (!string.Equals(_lastLoggedAlert, message, StringComparison.Ordinal))
            {
                _lastLoggedAlert = message;
                _logger.Warn(message);
            }

            return true;
        }
    }

    private bool ClearAlertMessage()
    {
        lock (_stateLock)
        {
            if (_alertMessage is null)
            {
                return false;
            }

            _alertMessage = null;
            _lastLoggedAlert = null;
            return true;
        }
    }

    private PauseReason ComputePauseReasonsLocked()
    {
        var signals = new PauseSignals(
            IsManualPaused: _manualPaused,
            IsFullscreenForeground: _isFullscreenForeground,
            IsAlwaysPauseProcessRunning: _isAlwaysPauseProcessRunning,
            IsSteamRunning: _isSteamRunning,
            IsDs4WindowsRunning: _isDs4WindowsRunning,
            IsSessionLocked: _sessionLocked,
            IsSystemSuspended: _systemSuspended);
        return PauseEvaluator.Evaluate(in signals, _settings);
    }

    private void SyncPauseStateToEngine()
    {
        bool shouldPause;
        lock (_stateLock)
        {
            shouldPause = PauseEvaluator.IsPaused(ComputePauseReasonsLocked());
        }

        Span<GestureAction> releaseActions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];
        lock (_engineLock)
        {
            int count = _engine.SetPaused(shouldPause, releaseActions);
            if (count > 0)
            {
                _mouse.ApplyActions(releaseActions.Slice(0, count));
            }
        }
    }

    private void ResetEngineAndReleaseButtons()
    {
        Span<GestureAction> releaseActions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];
        lock (_engineLock)
        {
            int count = _engine.Reset(releaseActions);
            if (count > 0)
            {
                _mouse.ApplyActions(releaseActions.Slice(0, count));
            }
        }
    }

    private void CloseActiveStreamSafely()
    {
        HidStream? stream;
        lock (_stateLock)
        {
            stream = _activeStream;
        }

        if (stream is not null)
        {
            try
            {
                stream.Close();
            }
            catch
            {
                // Ignora erro ao fechar stream já encerrado.
            }
        }
    }

    private bool IsSystemSuspended()
    {
        lock (_stateLock)
        {
            return _systemSuspended;
        }
    }

    private void WaitForReconnectSignal(int milliseconds, CancellationToken ct)
    {
        try
        {
            _wakeEvent.Wait(milliseconds, ct);
        }
        catch (OperationCanceledException)
        {
            // Encerramento solicitado.
        }
    }

    private void NotifyStateChanged()
    {
        try
        {
            StateChanged?.Invoke();
        }
        catch (Exception ex)
        {
            _logger.Error("Erro ao notificar atualização de estado para a interface.", ex);
        }
    }

    private void NotifyVirtualKeyboardToggleRequested()
    {
        try
        {
            VirtualKeyboardToggleRequested?.Invoke();
        }
        catch (Exception ex)
        {
            _logger.Error("Erro ao acionar o atalho do teclado virtual.", ex);
        }
    }

    private void NotifyPsButtonPressed()
    {
        try
        {
            PsButtonPressed?.Invoke();
        }
        catch (Exception ex)
        {
            _logger.Error("Erro ao acionar a ação do botão PS.", ex);
        }
    }
}
