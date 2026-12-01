using System.Diagnostics;
using System.Globalization;
using DSTouchMouse.App.Hid;
using DSTouchMouse.App.SystemServices;
using DSTouchMouse.Core.Diagnostics;
using DSTouchMouse.Core.Pause;
using DSTouchMouse.Core.Protocol;

namespace DSTouchMouse.App.UI;

internal sealed class DiagnosticsForm : Form
{
    private readonly DualSenseHidService _hidService;
    private readonly System.Windows.Forms.Timer _refreshTimer;
    private readonly Font _boldFont;

    private readonly Label _connectionValue;
    private readonly Label _controllersValue;
    private readonly Label _reportIdValue;
    private readonly Label _reportRateValue;
    private readonly Label _invalidCrcValue;
    private readonly Label _batteryValue;
    private readonly Label _pauseReasonsValue;
    private readonly Label _versionValue;
    private readonly Label _steamValue;
    private readonly Label _startupValue;
    private readonly Label _alertValue;
    private readonly Label _steamTipLabel;
    private long _lastSystemCheckTicks;
    private SteamCoexistenceState _cachedSteamState;
    private StartupRegistrationStatus _cachedStartupStatus;

    private readonly TouchpadVisualizerPanel _touchpadVisualizer;
    private readonly Label _touch0Value;
    private readonly Label _touch1Value;

    private readonly Label _psIndicator;
    private readonly Label _muteIndicator;
    private readonly Label _clickIndicator;

    private readonly Button _recordButton;
    private readonly Button _openCapturesButton;
    private readonly Label _captureStatusLabel;

    public DiagnosticsForm(DualSenseHidService hidService)
    {
        ArgumentNullException.ThrowIfNull(hidService);
        _hidService = hidService;
        _boldFont = new Font(Control.DefaultFont, FontStyle.Bold);

        Text = "DSTouchMouse — Diagnóstico";
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Padding = new Padding(14);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var root = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            Dock = DockStyle.Fill,
        };

        // --- Informações gerais ---
        var infoGroup = new GroupBox
        {
            Text = "Estado do controle e protocolo",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 8),
        };

        var infoTable = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 4,
            Dock = DockStyle.Fill,
            Padding = new Padding(8),
        };
        infoTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        infoTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 175));
        infoTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
        infoTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));

        _connectionValue = AddInfoCell(infoTable, 0, 0, "Conexão:");
        _controllersValue = AddInfoCell(infoTable, 0, 2, "Controles:");
        _reportIdValue = AddInfoCell(infoTable, 1, 0, "Report ID:");
        _reportRateValue = AddInfoCell(infoTable, 1, 2, "Taxa:");
        _invalidCrcValue = AddInfoCell(infoTable, 2, 0, "CRCs inválidos:");
        _batteryValue = AddInfoCell(infoTable, 2, 2, "Bateria:");
        _pauseReasonsValue = AddInfoCell(infoTable, 3, 0, "Pausa:");
        _versionValue = AddInfoCell(infoTable, 3, 2, "Versão do app:");
        _versionValue.Text = AppPaths.GetAppVersion();

        var steamTitle = new Label
        {
            Text = "Steam:",
            AutoSize = true,
            Font = _boldFont,
            Margin = new Padding(3, 3, 3, 3),
        };
        _steamValue = new Label
        {
            Text = "—",
            AutoSize = true,
            Margin = new Padding(3, 3, 8, 3),
        };
        infoTable.Controls.Add(steamTitle, 0, 4);
        infoTable.Controls.Add(_steamValue, 1, 4);
        infoTable.SetColumnSpan(_steamValue, 3);

        var startupTitle = new Label
        {
            Text = "Inicialização:",
            AutoSize = true,
            Font = _boldFont,
            Margin = new Padding(3, 3, 3, 3),
        };
        _startupValue = new Label
        {
            Text = "—",
            AutoSize = true,
            Margin = new Padding(3, 3, 8, 3),
        };
        infoTable.Controls.Add(startupTitle, 0, 5);
        infoTable.Controls.Add(_startupValue, 1, 5);
        infoTable.SetColumnSpan(_startupValue, 3);

        _alertValue = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(560, 0),
            ForeColor = Color.FromArgb(180, 83, 9),
            Margin = new Padding(3, 6, 3, 2),
            Visible = false,
        };
        infoTable.Controls.Add(_alertValue, 0, 6);
        infoTable.SetColumnSpan(_alertValue, 4);

        _steamTipLabel = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(560, 0),
            ForeColor = Color.FromArgb(71, 85, 105),
            Margin = new Padding(3, 4, 3, 2),
            Visible = false,
        };
        infoTable.Controls.Add(_steamTipLabel, 0, 7);
        infoTable.SetColumnSpan(_steamTipLabel, 4);

        infoGroup.Controls.Add(infoTable);
        root.Controls.Add(infoGroup);

        // --- Visualizador 1920x1080 do touchpad ---
        var padGroup = new GroupBox
        {
            Text = "Touchpad (1920 × 1080 em escala)",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 8),
        };

        var padLayout = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 1,
            Dock = DockStyle.Fill,
            Padding = new Padding(8),
        };

        _touchpadVisualizer = new TouchpadVisualizerPanel
        {
            Size = new Size(544, 306), // Exatamente 16:9 (1920x1080)
            Margin = new Padding(0, 0, 0, 6),
        };
        padLayout.Controls.Add(_touchpadVisualizer);

        _touch0Value = new Label { AutoSize = true, Margin = new Padding(2, 2, 2, 2) };
        _touch1Value = new Label { AutoSize = true, Margin = new Padding(2, 2, 2, 6) };
        padLayout.Controls.Add(_touch0Value);
        padLayout.Controls.Add(_touch1Value);

        var buttonsRow = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0),
        };
        buttonsRow.Controls.Add(new Label
        {
            Text = "Botões:",
            AutoSize = true,
            Margin = new Padding(2, 6, 8, 2),
        });
        _psIndicator = CreateButtonIndicator("PS");
        _muteIndicator = CreateButtonIndicator("Mute");
        _clickIndicator = CreateButtonIndicator("Clique do touchpad");
        buttonsRow.Controls.Add(_psIndicator);
        buttonsRow.Controls.Add(_muteIndicator);
        buttonsRow.Controls.Add(_clickIndicator);
        padLayout.Controls.Add(buttonsRow);

        padGroup.Controls.Add(padLayout);
        root.Controls.Add(padGroup);

        // --- Gravação .dscap (10 s) ---
        var captureGroup = new GroupBox
        {
            Text = "Captura bruta para diagnóstico (.dscap)",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 6),
        };

        var captureLayout = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 1,
            Dock = DockStyle.Fill,
            Padding = new Padding(8),
        };

        var captureButtons = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0, 0, 0, 4),
        };

        _recordButton = new Button
        {
            Text = "Gravar 10 s",
            AutoSize = true,
            MinimumSize = new Size(135, 30),
        };
        _recordButton.Click += OnRecordClicked;

        _openCapturesButton = new Button
        {
            Text = "Abrir pasta de capturas",
            AutoSize = true,
            MinimumSize = new Size(165, 30),
        };
        _openCapturesButton.Click += OnOpenCapturesClicked;

        var closeButton = new Button
        {
            Text = "Fechar",
            AutoSize = true,
            MinimumSize = new Size(90, 30),
            DialogResult = DialogResult.OK,
        };
        closeButton.Click += (_, _) => Close();

        captureButtons.Controls.Add(_recordButton);
        captureButtons.Controls.Add(_openCapturesButton);
        captureButtons.Controls.Add(closeButton);

        _captureStatusLabel = new Label
        {
            Text = $"Pasta: {AppPaths.CapturesDirectory}",
            AutoSize = true,
            MaximumSize = new Size(560, 0),
            ForeColor = Color.FromArgb(71, 85, 105),
        };

        captureLayout.Controls.Add(captureButtons);
        captureLayout.Controls.Add(_captureStatusLabel);
        captureGroup.Controls.Add(captureLayout);
        root.Controls.Add(captureGroup);

        Controls.Add(root);
        CancelButton = closeButton;

        // Timer de atualização só existe enquanto a janela de Diagnóstico está aberta.
        _refreshTimer = new System.Windows.Forms.Timer { Interval = 50 };
        _refreshTimer.Tick += (_, _) => RefreshDiagnostics();

        Shown += (_, _) =>
        {
            RefreshDiagnostics();
            _refreshTimer.Start();
        };

        FormClosed += (_, _) =>
        {
            _refreshTimer.Stop();
            _refreshTimer.Dispose();
            _boldFont.Dispose();
        };
    }

    private void OnRecordClicked(object? sender, EventArgs e)
    {
        try
        {
            string filePath = _hidService.StartCapture(AppPaths.CapturesDirectory, TimeSpan.FromSeconds(10));
            _captureStatusLabel.Text = $"Gravando reports brutos em: {filePath}";
            RefreshDiagnostics();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"Não foi possível iniciar a gravação .dscap:\n{ex.Message}",
                "DSTouchMouse — Diagnóstico",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void OnOpenCapturesClicked(object? sender, EventArgs e)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.CapturesDirectory);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{AppPaths.CapturesDirectory}\"",
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"Não foi possível abrir a pasta de capturas:\n{ex.Message}",
                "DSTouchMouse — Diagnóstico",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void RefreshDiagnostics()
    {
        _hidService.CheckCaptureTimeout();
        DiagnosticsSnapshot snap = _hidService.GetSnapshot();
        CultureInfo ptBr = CultureInfo.GetCultureInfo("pt-BR");

        if (snap.IsConnected)
        {
            string model = string.IsNullOrWhiteSpace(snap.ControllerName) ? "DualSense" : snap.ControllerName;
            _connectionValue.Text = $"{ControllerStatusFormatter.FormatConnectedLabel(snap.Connection)} — {model}";
        }
        else
        {
            _connectionValue.Text = "Desconectado";
        }

        _controllersValue.Text = snap.DetectedControllerCount switch
        {
            0 => "Nenhum",
            1 => "1 controle",
            _ => $"{snap.DetectedControllerCount} controles (usando o 1º)",
        };

        _reportIdValue.Text = snap.LastReportId.HasValue ? $"0x{snap.LastReportId.Value:X2}" : "—";
        _reportRateValue.Text = snap.IsConnected
            ? $"{snap.ReportsPerSecond.ToString("0.0", ptBr)} reports/s"
            : "0,0 reports/s";
        _invalidCrcValue.Text = snap.InvalidCrcCount.ToString(ptBr);
        _batteryValue.Text = snap.IsConnected
            ? ControllerStatusFormatter.FormatBattery(snap.Battery)
            : "—";
        _pauseReasonsValue.Text = PauseEvaluator.FormatStatusPtBr(snap.PauseReasons);

        long nowTicks = Stopwatch.GetTimestamp();
        if (_lastSystemCheckTicks == 0 ||
            Stopwatch.GetElapsedTime(_lastSystemCheckTicks, nowTicks).TotalSeconds >= 2.0)
        {
            _lastSystemCheckTicks = nowTicks;
            _cachedSteamState = SteamStatusInspector.Inspect();
            _cachedStartupStatus = WindowsStartupManager.InspectStatus();
        }

        bool pauseWhenSteam = _hidService.CurrentSettings.PauseWhenSteamRunning;
        _steamValue.Text = SteamCoexistenceFormatter.FormatDiagnosticsSummary(_cachedSteamState, pauseWhenSteam);
        _steamValue.ForeColor = _cachedSteamState == SteamCoexistenceState.RunningElevated
            ? Color.FromArgb(185, 28, 28)
            : Control.DefaultForeColor;

        _startupValue.Text = StartupRegistrationEvaluator.FormatDiagnosticsSummary(_cachedStartupStatus);
        _startupValue.ForeColor = _cachedStartupStatus.State is StartupRegistrationState.DisabledByWindows or StartupRegistrationState.StalePath
            ? Color.FromArgb(185, 28, 28)
            : Control.DefaultForeColor;

        string? startupWarning = StartupRegistrationEvaluator.FormatDiagnosticsWarning(_cachedStartupStatus);
        string? combinedAlert = !string.IsNullOrWhiteSpace(snap.AlertMessage)
            ? snap.AlertMessage
            : startupWarning;

        if (!string.IsNullOrWhiteSpace(combinedAlert))
        {
            _alertValue.Text = combinedAlert;
            _alertValue.Visible = true;
        }
        else
        {
            _alertValue.Visible = false;
        }

        string? steamMessage = SteamCoexistenceFormatter.FormatDiagnosticsMessage(_cachedSteamState, pauseWhenSteam);
        if (!string.IsNullOrWhiteSpace(steamMessage))
        {
            _steamTipLabel.Text = steamMessage;
            _steamTipLabel.ForeColor = _cachedSteamState == SteamCoexistenceState.RunningElevated
                ? Color.FromArgb(185, 28, 28)
                : Color.FromArgb(71, 85, 105);
            _steamTipLabel.Visible = true;
        }
        else
        {
            _steamTipLabel.Visible = false;
        }

        _touchpadVisualizer.UpdateState(snap.IsConnected, snap.Touch0, snap.Touch1, snap.TouchpadClick);
        _touch0Value.Text = FormatTouchLine("Toque 0", snap.Touch0);
        _touch1Value.Text = FormatTouchLine("Toque 1", snap.Touch1);

        UpdateIndicator(_psIndicator, snap.PsButton);
        UpdateIndicator(_muteIndicator, snap.MuteButton);
        UpdateIndicator(_clickIndicator, snap.TouchpadClick);

        if (snap.IsRecording)
        {
            _recordButton.Enabled = false;
            int secondsLeft = Math.Max(1, (int)Math.Ceiling(snap.RecordingRemainingSeconds));
            _recordButton.Text = $"Gravando... {secondsLeft} s";
        }
        else
        {
            _recordButton.Enabled = true;
            _recordButton.Text = "Gravar 10 s";
            if (!string.IsNullOrWhiteSpace(snap.LastCapturePath))
            {
                _captureStatusLabel.Text = $"Última captura salva: {snap.LastCapturePath}";
            }
        }
    }

    private static string FormatTouchLine(string label, TouchPoint touch) =>
        touch.IsActive
            ? $"{label}: Ativo | ID: {touch.TrackingId} | X: {touch.X}, Y: {touch.Y}"
            : $"{label}: Inativo (último ID: {touch.TrackingId}, X: {touch.X}, Y: {touch.Y})";

    private Label AddInfoCell(TableLayoutPanel table, int row, int col, string caption)
    {
        var titleLabel = new Label
        {
            Text = caption,
            AutoSize = true,
            Font = _boldFont,
            Margin = new Padding(3, 3, 3, 3),
        };

        var valueLabel = new Label
        {
            Text = "—",
            AutoSize = true,
            Margin = new Padding(3, 3, 8, 3),
        };

        table.Controls.Add(titleLabel, col, row);
        table.Controls.Add(valueLabel, col + 1, row);
        return valueLabel;
    }

    private static Label CreateButtonIndicator(string text) =>
        new()
        {
            Text = text,
            AutoSize = true,
            Padding = new Padding(10, 4, 10, 4),
            Margin = new Padding(0, 2, 8, 2),
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.FromArgb(241, 245, 249),
            ForeColor = Color.FromArgb(51, 65, 85),
        };

    private static void UpdateIndicator(Label indicator, bool pressed)
    {
        if (pressed)
        {
            indicator.BackColor = Color.FromArgb(22, 163, 74);
            indicator.ForeColor = Color.White;
        }
        else
        {
            indicator.BackColor = Color.FromArgb(241, 245, 249);
            indicator.ForeColor = Color.FromArgb(51, 65, 85);
        }
    }
}
