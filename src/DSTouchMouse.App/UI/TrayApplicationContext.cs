using System.Diagnostics;
using DSTouchMouse.App.Hid;
using DSTouchMouse.App.Input;
using DSTouchMouse.App.Pause;
using DSTouchMouse.App.SystemServices;
using DSTouchMouse.Core.Configuration;
using DSTouchMouse.Core.Diagnostics;
using DSTouchMouse.Core.Logging;
using DSTouchMouse.Core.Pause;
using Microsoft.Win32;

namespace DSTouchMouse.App.UI;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly RollingFileLogger _logger;
    private readonly DualSenseHidService _hidService;
    private readonly AutoPauseMonitor _autoPauseMonitor;
    private readonly WindowsVirtualKeyboard _virtualKeyboard;
    private readonly PsButtonGameActionService _psButtonGameActionService;
    private readonly Control _uiMarshalControl;

    private readonly Icon _activeIcon;
    private readonly Icon _pausedIcon;
    private readonly Icon _disconnectedIcon;
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _contextMenu;

    private readonly ToolStripMenuItem _statusMenuItem;
    private readonly ToolStripMenuItem _togglePauseMenuItem;
    private readonly ToolStripMenuItem _startWithWindowsMenuItem;

    private SettingsForm? _settingsForm;
    private DiagnosticsForm? _diagnosticsForm;
    private bool _disposed;

    public TrayApplicationContext(RollingFileLogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;

        _uiMarshalControl = new Control();
        _uiMarshalControl.CreateControl();
        _ = _uiMarshalControl.Handle;

        bool settingsFileExisted = File.Exists(AppPaths.SettingsFilePath);
        SettingsLoadResult loadResult = SettingsStore.Load(AppPaths.SettingsFilePath);
        Settings settings = loadResult.Settings;

        if (loadResult.WasCorrupted && !string.IsNullOrWhiteSpace(loadResult.WarningMessage))
        {
            _logger.Warn(loadResult.WarningMessage);
        }

        bool shouldSaveSettings = loadResult.WasMigrated || !settingsFileExisted;

        // Sincroniza e repara a entrada de inicialização com o Windows (atualiza caminho se o .exe mudou de pasta/nome
        // e reabilita caso StartupApproved\Run tenha ficado desativado).
        if (settings.StartWithWindows)
        {
            StartupRegistrationStatus startupStatus = WindowsStartupManager.EnsureRegistered(_logger);
            if (startupStatus.State != StartupRegistrationState.ActiveCurrentPath)
            {
                settings = settings with { StartWithWindows = false };
                shouldSaveSettings = true;
            }
        }
        else
        {
            StartupRegistrationStatus startupStatus = WindowsStartupManager.InspectStatus();
            if (startupStatus.State != StartupRegistrationState.NotRegistered)
            {
                _ = WindowsStartupManager.SetEnabled(false, _logger);
            }
        }

        if (shouldSaveSettings)
        {
            if (loadResult.WasMigrated)
            {
                _logger.Info($"Configurações migradas para a versão {Settings.CurrentVersion} (touchpad sempre ativo e inicialização automática com o Windows ativada por padrão).");
            }

            try
            {
                SettingsStore.Save(AppPaths.SettingsFilePath, settings);
            }
            catch (Exception ex)
            {
                _logger.Warn($"Não foi possível salvar settings.json: {ex.Message}");
            }
        }

        _virtualKeyboard = new WindowsVirtualKeyboard(_logger, PostToUiThread);
        _psButtonGameActionService = new PsButtonGameActionService(_logger);

        _hidService = new DualSenseHidService(settings, new SendInputMouse(), _logger);
        _hidService.StateChanged += OnHidStateChanged;
        _hidService.VirtualKeyboardToggleRequested += OnVirtualKeyboardToggleRequested;
        _hidService.PsButtonPressed += OnPsButtonPressed;
        _autoPauseMonitor = new AutoPauseMonitor(_hidService, _logger);

        _activeIcon = TrayIconFactory.CreateIcon(TrayIconState.Active);
        _pausedIcon = TrayIconFactory.CreateIcon(TrayIconState.Paused);
        _disconnectedIcon = TrayIconFactory.CreateIcon(TrayIconState.Disconnected);

        _statusMenuItem = new ToolStripMenuItem("Desconectado") { Enabled = false };
        _togglePauseMenuItem = new ToolStripMenuItem("Pausar", null, (_, _) => _hidService.ToggleManualPaused());
        var settingsMenuItem = new ToolStripMenuItem("Configurações...", null, (_, _) => ShowSettingsForm());
        var diagnosticsMenuItem = new ToolStripMenuItem("Diagnóstico...", null, (_, _) => ShowDiagnosticsForm());
        _startWithWindowsMenuItem = new ToolStripMenuItem("Iniciar com o Windows", null, (_, _) => ToggleStartWithWindows())
        {
            Checked = settings.StartWithWindows,
        };
        var openLogsMenuItem = new ToolStripMenuItem("Abrir pasta de logs", null, (_, _) => OpenLogsFolder());
        var exitMenuItem = new ToolStripMenuItem("Sair", null, (_, _) => ExitApplication());

        _contextMenu = new ContextMenuStrip();
        _contextMenu.Items.AddRange(
        [
            _statusMenuItem,
            new ToolStripSeparator(),
            _togglePauseMenuItem,
            settingsMenuItem,
            diagnosticsMenuItem,
            new ToolStripSeparator(),
            _startWithWindowsMenuItem,
            openLogsMenuItem,
            new ToolStripSeparator(),
            exitMenuItem,
        ]);

        _notifyIcon = new NotifyIcon
        {
            Icon = _disconnectedIcon,
            Text = "DSTouchMouse — Desconectado",
            ContextMenuStrip = _contextMenu,
            Visible = true,
        };
        _notifyIcon.DoubleClick += (_, _) => ShowSettingsForm();

        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.SessionEnding += OnSessionEnding;

        UpdateTrayVisuals();
        _hidService.Start();
        _autoPauseMonitor.Start();

        if (loadResult.WasCorrupted && !string.IsNullOrWhiteSpace(loadResult.WarningMessage))
        {
            _notifyIcon.ShowBalloonTip(5000, "DSTouchMouse", loadResult.WarningMessage, ToolTipIcon.Warning);
        }
    }

    public void HandleUnexpectedException(string context, Exception exception)
    {
        _logger.Error($"Exceção não tratada ({context}); soltando botões e disparando reconexão.", exception);
        try
        {
            _hidService.ReleaseButtonsAndReset();
            _hidService.TriggerReconnect();
        }
        catch
        {
            // Evita falha secundária no handler global.
        }
    }

    private void OnHidStateChanged() => PostToUiThread(UpdateTrayVisuals);

    private void OnVirtualKeyboardToggleRequested() => PostToUiThread(_virtualKeyboard.Toggle);

    private void OnPsButtonPressed() =>
        PostToUiThread(() => _psButtonGameActionService.HandlePsButtonPressed(_hidService.CurrentSettings.PsButtonAction));

    private void PostToUiThread(Action action)
    {
        if (_disposed)
        {
            return;
        }

        if (_uiMarshalControl.IsHandleCreated && !_uiMarshalControl.IsDisposed)
        {
            try
            {
                _uiMarshalControl.BeginInvoke(action);
            }
            catch (ObjectDisposedException)
            {
                // Aplicativo encerrando.
            }
            catch (InvalidOperationException)
            {
                // Handle já encerrado.
            }
        }
    }

    private void UpdateTrayVisuals()
    {
        if (_disposed)
        {
            return;
        }

        DiagnosticsSnapshot snap = _hidService.GetSnapshot();
        bool isPaused = PauseEvaluator.IsPaused(snap.PauseReasons);

        Icon desiredIcon = !snap.IsConnected || !string.IsNullOrWhiteSpace(snap.AlertMessage)
            ? _disconnectedIcon
            : isPaused
                ? _pausedIcon
                : _activeIcon;

        if (!ReferenceEquals(_notifyIcon.Icon, desiredIcon))
        {
            _notifyIcon.Icon = desiredIcon;
        }

        _notifyIcon.Text = ControllerStatusFormatter.FormatTrayTooltip(
            snap.IsConnected,
            snap.Connection,
            snap.Battery,
            snap.PauseReasons,
            snap.AlertMessage);

        _statusMenuItem.Text = ControllerStatusFormatter.FormatTrayMenuStatus(
            snap.IsConnected,
            snap.Connection,
            snap.Battery,
            snap.PauseReasons,
            snap.AlertMessage);

        _togglePauseMenuItem.Text = _hidService.IsManualPaused ? "Ativar" : "Pausar";
        _startWithWindowsMenuItem.Checked = _hidService.CurrentSettings.StartWithWindows;
    }

    private void ShowSettingsForm()
    {
        if (_settingsForm is { IsDisposed: false })
        {
            _settingsForm.RefreshFromSettings(_hidService.CurrentSettings);
            _settingsForm.BringToFront();
            _settingsForm.Activate();
            return;
        }

        _settingsForm = new SettingsForm(
            _hidService.CurrentSettings,
            ApplyAndSaveSettings,
            _autoPauseMonitor.CaptureCurrentForegroundExecutableName);
        _settingsForm.FormClosed += (_, _) => _settingsForm = null;
        _settingsForm.Show();
    }

    private void ShowDiagnosticsForm()
    {
        if (_diagnosticsForm is { IsDisposed: false })
        {
            _diagnosticsForm.BringToFront();
            _diagnosticsForm.Activate();
            return;
        }

        _diagnosticsForm = new DiagnosticsForm(_hidService);
        _diagnosticsForm.FormClosed += (_, _) => _diagnosticsForm = null;
        _diagnosticsForm.Show();
    }

    private void ToggleStartWithWindows()
    {
        Settings current = _hidService.CurrentSettings;
        ApplyAndSaveSettings(current with { StartWithWindows = !current.StartWithWindows });
    }

    private void ApplyAndSaveSettings(Settings updated)
    {
        Settings normalized = updated.Normalize();
        bool previousStartup = _hidService.CurrentSettings.StartWithWindows;

        if (normalized.StartWithWindows)
        {
            if (!previousStartup || !WindowsStartupManager.IsEnabled())
            {
                StartupRegistrationStatus status = WindowsStartupManager.EnsureRegistered(_logger);
                if (status.State != StartupRegistrationState.ActiveCurrentPath)
                {
                    normalized = normalized with { StartWithWindows = false };
                }
            }
        }
        else if (previousStartup || WindowsStartupManager.InspectStatus().State != StartupRegistrationState.NotRegistered)
        {
            bool ok = WindowsStartupManager.SetEnabled(false, _logger);
            if (!ok)
            {
                normalized = normalized with { StartWithWindows = WindowsStartupManager.IsEnabled() };
            }
        }

        _hidService.UpdateSettings(normalized);
        _autoPauseMonitor.RefreshNow();

        try
        {
            SettingsStore.Save(AppPaths.SettingsFilePath, normalized);
        }
        catch (Exception ex)
        {
            _logger.Error("Falha ao salvar configurações em settings.json.", ex);
        }

        _startWithWindowsMenuItem.Checked = normalized.StartWithWindows;
        if (_settingsForm is { IsDisposed: false })
        {
            _settingsForm.RefreshFromSettings(normalized);
        }
    }

    private void OpenLogsFolder()
    {
        try
        {
            Directory.CreateDirectory(AppPaths.LogsDirectory);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{AppPaths.LogsDirectory}\"",
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            _logger.Error("Falha ao abrir pasta de logs.", ex);
        }
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason == SessionSwitchReason.SessionLock)
        {
            _hidService.OnSessionLockChanged(true);
        }
        else if (e.Reason == SessionSwitchReason.SessionUnlock)
        {
            _hidService.OnSessionLockChanged(false);
        }
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Suspend)
        {
            _hidService.OnPowerSuspend();
        }
        else if (e.Mode == PowerModes.Resume)
        {
            _hidService.OnPowerResume();
        }
    }

    private void OnSessionEnding(object sender, SessionEndingEventArgs e)
    {
        _logger.Info($"Encerramento de sessão do Windows ({e.Reason}); soltando botões e encerrando com segurança.");
        _hidService.ReleaseButtonsAndReset();
        ExitThread();
    }

    private void ExitApplication()
    {
        _logger.Info("Encerramento solicitado pelo usuário.");
        ExitThread();
    }

    protected override void ExitThreadCore()
    {
        Cleanup();
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Cleanup();
        }

        base.Dispose(disposing);
    }

    private void Cleanup()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SystemEvents.SessionEnding -= OnSessionEnding;
        _hidService.StateChanged -= OnHidStateChanged;
        _hidService.VirtualKeyboardToggleRequested -= OnVirtualKeyboardToggleRequested;
        _hidService.PsButtonPressed -= OnPsButtonPressed;

        _autoPauseMonitor.Dispose();
        _virtualKeyboard.Dispose();
        _psButtonGameActionService.Dispose();

        if (_settingsForm is { IsDisposed: false })
        {
            _settingsForm.Close();
            _settingsForm.Dispose();
            _settingsForm = null;
        }

        if (_diagnosticsForm is { IsDisposed: false })
        {
            _diagnosticsForm.Close();
            _diagnosticsForm.Dispose();
            _diagnosticsForm = null;
        }

        _hidService.Dispose();

        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _contextMenu.Dispose();

        _activeIcon.Dispose();
        _pausedIcon.Dispose();
        _disconnectedIcon.Dispose();

        _uiMarshalControl.Dispose();
    }
}
