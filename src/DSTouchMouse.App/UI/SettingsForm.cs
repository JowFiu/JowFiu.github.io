using System.Globalization;
using DSTouchMouse.Core.Configuration;

namespace DSTouchMouse.App.UI;

internal sealed class SettingsForm : Form
{
    private readonly Action<Settings> _onSettingsChanged;
    private readonly Func<string?> _captureForegroundExecutable;
    private readonly System.Windows.Forms.Timer _captureCountdownTimer;

    private Settings _currentSettings;
    private bool _suppressEvents;
    private int _captureSecondsLeft;

    private readonly TrackBar _sensitivityTrack;
    private readonly Label _sensitivityValueLabel;

    private readonly TrackBar _accelerationTrack;
    private readonly Label _accelerationValueLabel;

    private readonly TrackBar _scrollSpeedTrack;
    private readonly Label _scrollSpeedValueLabel;

    private readonly CheckBox _scrollInvertCheck;
    private readonly CheckBox _tapToClickCheck;
    private readonly CheckBox _tapDragCheck;
    private readonly CheckBox _rightClickZoneCheck;

    private readonly RadioButton _toggleMuteRadio;
    private readonly RadioButton _togglePsRadio;
    private readonly RadioButton _toggleOffRadio;
    private readonly CheckBox _virtualKeyboardShortcutCheck;
    private readonly ComboBox _psButtonActionCombo;

    private readonly CheckBox _fullBluetoothCheck;
    private readonly CheckBox _startWithWindowsCheck;

    private readonly CheckBox _pauseInFullscreenCheck;
    private readonly CheckBox _pauseWhenSteamCheck;
    private readonly CheckBox _pauseWhenDs4WindowsCheck;
    private readonly ListBox _alwaysPauseList;
    private readonly TextBox _addExecutableTextBox;
    private readonly Button _addExecutableButton;
    private readonly Button _removeExecutableButton;
    private readonly Button _captureForegroundButton;
    private readonly Label _captureFeedbackLabel;

    public SettingsForm(
        Settings initialSettings,
        Action<Settings> onSettingsChanged,
        Func<string?> captureForegroundExecutable)
    {
        ArgumentNullException.ThrowIfNull(initialSettings);
        ArgumentNullException.ThrowIfNull(onSettingsChanged);
        ArgumentNullException.ThrowIfNull(captureForegroundExecutable);

        _currentSettings = initialSettings.Normalize();
        _onSettingsChanged = onSettingsChanged;
        _captureForegroundExecutable = captureForegroundExecutable;

        Text = "DSTouchMouse — Configurações";
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Padding = new Padding(12);

        int maxHeight = Screen.PrimaryScreen is not null
            ? Math.Min(760, Screen.PrimaryScreen.WorkingArea.Height - 60)
            : 700;
        ClientSize = new Size(590, Math.Max(520, maxHeight));

        var outerLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
        };
        outerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        outerLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var scrollPanel = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            Padding = new Padding(0, 0, 8, 0),
        };

        var content = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            Dock = DockStyle.Top,
        };

        // --- Cursor e rolagem ---
        var pointerGroup = CreateGroupBox("Cursor e rolagem");
        var pointerLayout = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 3,
            Dock = DockStyle.Fill,
            Padding = new Padding(6),
        };
        pointerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 165));
        pointerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 215));
        pointerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));

        (_sensitivityTrack, _sensitivityValueLabel) = AddSliderRow(pointerLayout, 0, "Sensibilidade:", 20, 300, 20);
        (_accelerationTrack, _accelerationValueLabel) = AddSliderRow(pointerLayout, 1, "Aceleração:", 0, 200, 20);
        (_scrollSpeedTrack, _scrollSpeedValueLabel) = AddSliderRow(pointerLayout, 2, "Velocidade da rolagem:", 20, 300, 20);

        _scrollInvertCheck = new CheckBox
        {
            Text = "Inverter direção da rolagem (rolagem natural)",
            AutoSize = true,
            Margin = new Padding(3, 6, 3, 2),
        };
        pointerLayout.Controls.Add(_scrollInvertCheck, 0, 3);
        pointerLayout.SetColumnSpan(_scrollInvertCheck, 3);

        pointerGroup.Controls.Add(pointerLayout);
        content.Controls.Add(pointerGroup);

        // --- Toques e cliques ---
        var gesturesGroup = CreateGroupBox("Toques e cliques");
        var gesturesLayout = CreateVerticalFlow();

        _tapToClickCheck = new CheckBox
        {
            Text = "Toque rápido para clicar (1 dedo = esquerdo, 2 dedos = direito)",
            AutoSize = true,
            Margin = new Padding(3, 3, 3, 4),
        };
        _tapDragCheck = new CheckBox
        {
            Text = "Arrastar com toque sem clique físico (TapDrag)",
            AutoSize = true,
            Margin = new Padding(22, 0, 3, 4),
        };
        _rightClickZoneCheck = new CheckBox
        {
            Text = "Zona de clique direito (metade direita do touchpad faz clique direito físico)",
            AutoSize = true,
            Margin = new Padding(3, 2, 3, 2),
        };

        gesturesLayout.Controls.Add(_tapToClickCheck);
        gesturesLayout.Controls.Add(_tapDragCheck);
        gesturesLayout.Controls.Add(_rightClickZoneCheck);
        gesturesGroup.Controls.Add(gesturesLayout);
        content.Controls.Add(gesturesGroup);

        // --- Atalhos no controle ---
        var toggleGroup = CreateGroupBox("Atalhos no controle");
        var toggleLayout = CreateVerticalFlow();

        _toggleMuteRadio = new RadioButton
        {
            Text = "Pausar/reativar: Mute (microfone) + clique do touchpad (padrão)",
            AutoSize = true,
            Margin = new Padding(3, 2, 3, 3),
        };
        _togglePsRadio = new RadioButton
        {
            Text = "Pausar/reativar: Botão PS + clique do touchpad",
            AutoSize = true,
            Margin = new Padding(3, 2, 3, 1),
        };
        var psWarningLabel = CreateWarningLabel(
            "Aviso: com o DS4Windows aberto o botão PS pode abrir a Xbox Game Bar e, com a Steam aberta, pode abrir a Steam.");
        _toggleOffRadio = new RadioButton
        {
            Text = "Pausar/reativar: Nenhum (desativar atalho liga/desliga)",
            AutoSize = true,
            Margin = new Padding(3, 4, 3, 6),
        };

        _virtualKeyboardShortcutCheck = new CheckBox
        {
            Text = "Atalho R1 + L1 + Quadrado + X para abrir/fechar teclado virtual",
            AutoSize = true,
            Margin = new Padding(3, 4, 3, 1),
        };
        var virtualKeyboardNote = CreateNoteLabel(
            "Abre e fecha o Teclado Virtual Touch do Windows (permite clicar nas teclas com o touchpad sem administrador). Ignorado quando pausado.");

        var psActionCaption = new Label
        {
            Text = "Botão PS (toque rápido em jogos):",
            AutoSize = true,
            Margin = new Padding(3, 8, 3, 3),
        };
        _psButtonActionCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 505,
            Margin = new Padding(3, 0, 3, 2),
        };
        _psButtonActionCombo.Items.AddRange(
        [
            "Minimizar jogos fora da Steam; na Steam deixar o menu lateral nativo (padrão)",
            "Minimizar jogos fora da Steam; na Steam enviar Shift+Tab para abrir o painel",
            "Desativado (não interferir no botão PS)",
        ]);
        var psActionNote = CreateNoteLabel(
            "Toque rápido (até 0,45 s): minimiza jogos fora da Steam (Epic, Game Pass, etc.) e preserva ou abre o menu lateral da Steam em jogos da Steam. Segurar para desligar o controle nunca dispara.");

        toggleLayout.Controls.Add(_toggleMuteRadio);
        toggleLayout.Controls.Add(_togglePsRadio);
        toggleLayout.Controls.Add(psWarningLabel);
        toggleLayout.Controls.Add(_toggleOffRadio);
        toggleLayout.Controls.Add(_virtualKeyboardShortcutCheck);
        toggleLayout.Controls.Add(virtualKeyboardNote);
        toggleLayout.Controls.Add(psActionCaption);
        toggleLayout.Controls.Add(_psButtonActionCombo);
        toggleLayout.Controls.Add(psActionNote);
        toggleGroup.Controls.Add(toggleLayout);
        content.Controls.Add(toggleGroup);

        // --- Pausa automática (opcional) ---
        var pauseGroup = CreateGroupBox("Pausa automática (opcional — desligada por padrão)");
        var pauseLayout = CreateVerticalFlow();

        _pauseInFullscreenCheck = new CheckBox
        {
            Text = "Pausar em jogos ou aplicativos em tela cheia em primeiro plano",
            AutoSize = true,
            Margin = new Padding(3, 2, 3, 4),
        };
        _pauseWhenSteamCheck = new CheckBox
        {
            Text = "Pausar enquanto a Steam estiver aberta",
            AutoSize = true,
            Margin = new Padding(3, 2, 3, 1),
        };
        var steamNote = CreateNoteLabel(
            "Por padrão o touchpad continua ativo 100% do tempo, inclusive em jogos (sem interferir nos botões/analógicos). Se a Steam duplicar o mouse na área de trabalho, desative o touchpad no Layout da área de trabalho da Steam ou marque esta opção.");
        var steamGuideButton = new Button
        {
            Text = "Como desativar o mouse da Steam...",
            AutoSize = true,
            MinimumSize = new Size(230, 26),
            Margin = new Padding(22, 2, 3, 6),
        };
        steamGuideButton.Click += (_, _) => MessageBox.Show(
            this,
            DSTouchMouse.Core.Diagnostics.SteamCoexistenceFormatter.SteamSetupGuideTextPtBr,
            "DSTouchMouse — Usando com a Steam",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
        _pauseWhenDs4WindowsCheck = new CheckBox
        {
            Text = "Pausar enquanto o DS4Windows estiver aberto",
            AutoSize = true,
            Margin = new Padding(3, 4, 3, 6),
        };

        var alwaysPauseCaption = new Label
        {
            Text = "Sempre pausar para estes executáveis:",
            AutoSize = true,
            Margin = new Padding(3, 4, 3, 3),
        };

        _alwaysPauseList = new ListBox
        {
            Width = 505,
            Height = 76,
            Margin = new Padding(3, 0, 3, 6),
        };

        var manualRow = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0, 0, 0, 4),
        };

        _addExecutableTextBox = new TextBox
        {
            Width = 265,
            PlaceholderText = "ex.: EldenRing.exe",
            Margin = new Padding(3, 3, 6, 3),
        };
        _addExecutableButton = new Button
        {
            Text = "Adicionar",
            AutoSize = true,
            MinimumSize = new Size(90, 26),
            Margin = new Padding(0, 2, 6, 2),
        };
        _removeExecutableButton = new Button
        {
            Text = "Remover",
            AutoSize = true,
            MinimumSize = new Size(90, 26),
            Margin = new Padding(0, 2, 0, 2),
        };

        manualRow.Controls.Add(_addExecutableTextBox);
        manualRow.Controls.Add(_addExecutableButton);
        manualRow.Controls.Add(_removeExecutableButton);

        var captureRow = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0, 2, 0, 2),
        };

        _captureForegroundButton = new Button
        {
            Text = "Adicionar o jogo em primeiro plano agora",
            AutoSize = true,
            MinimumSize = new Size(270, 28),
            Margin = new Padding(3, 2, 8, 2),
        };

        _captureFeedbackLabel = new Label
        {
            Text = "Aguarda 5 s após clicar para você mudar para a janela do jogo.",
            AutoSize = true,
            MaximumSize = new Size(235, 0),
            ForeColor = Color.FromArgb(71, 85, 105),
            Margin = new Padding(0, 6, 0, 2),
        };

        captureRow.Controls.Add(_captureForegroundButton);
        captureRow.Controls.Add(_captureFeedbackLabel);

        pauseLayout.Controls.Add(_pauseInFullscreenCheck);
        pauseLayout.Controls.Add(_pauseWhenSteamCheck);
        pauseLayout.Controls.Add(steamNote);
        pauseLayout.Controls.Add(steamGuideButton);
        pauseLayout.Controls.Add(_pauseWhenDs4WindowsCheck);
        pauseLayout.Controls.Add(alwaysPauseCaption);
        pauseLayout.Controls.Add(_alwaysPauseList);
        pauseLayout.Controls.Add(manualRow);
        pauseLayout.Controls.Add(captureRow);
        pauseGroup.Controls.Add(pauseLayout);
        content.Controls.Add(pauseGroup);

        // --- Bluetooth e Sistema ---
        var systemGroup = CreateGroupBox("Bluetooth e sistema");
        var systemLayout = CreateVerticalFlow();

        _fullBluetoothCheck = new CheckBox
        {
            Text = "Ativar modo completo no Bluetooth (feature report 0x05 → 0x31)",
            AutoSize = true,
            Margin = new Padding(3, 2, 3, 1),
        };
        var btWarningLabel = CreateWarningLabel(
            "Aviso: vale até o controle desligar/reconectar. Apps que leem o controle apenas como DirectInput genérico deixam de vê-lo no Bluetooth (Steam, jogos nativos e DS4Windows continuam funcionando).");

        _startWithWindowsCheck = new CheckBox
        {
            Text = "Iniciar com o Windows (usuário atual, sem administrador)",
            AutoSize = true,
            Margin = new Padding(3, 8, 3, 1),
        };
        var startupNote = CreateNoteLabel(
            "Ligado por padrão: mantém o registro HKCU atualizado automaticamente se você mover ou atualizar o DSTouchMouse.exe.");

        systemLayout.Controls.Add(_fullBluetoothCheck);
        systemLayout.Controls.Add(btWarningLabel);
        systemLayout.Controls.Add(_startWithWindowsCheck);
        systemLayout.Controls.Add(startupNote);
        systemGroup.Controls.Add(systemLayout);
        content.Controls.Add(systemGroup);

        scrollPanel.Controls.Add(content);
        outerLayout.Controls.Add(scrollPanel, 0, 0);

        // --- Rodapé fixo ---
        var buttonsPanel = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 8, 0, 0),
        };

        var closeButton = new Button
        {
            Text = "Fechar",
            AutoSize = true,
            MinimumSize = new Size(92, 30),
            DialogResult = DialogResult.OK,
        };
        closeButton.Click += (_, _) => Close();

        var restoreButton = new Button
        {
            Text = "Restaurar padrões",
            AutoSize = true,
            MinimumSize = new Size(135, 30),
        };
        restoreButton.Click += (_, _) => ApplyAndRefresh(Settings.Default);

        buttonsPanel.Controls.Add(closeButton);
        buttonsPanel.Controls.Add(restoreButton);
        outerLayout.Controls.Add(buttonsPanel, 0, 1);

        Controls.Add(outerLayout);
        AcceptButton = closeButton;
        CancelButton = closeButton;

        _captureCountdownTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _captureCountdownTimer.Tick += OnCaptureCountdownTick;

        FormClosed += (_, _) =>
        {
            _captureCountdownTimer.Stop();
            _captureCountdownTimer.Dispose();
        };

        WireEvents();
        RefreshFromSettings(_currentSettings);
    }

    public void RefreshFromSettings(Settings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _currentSettings = settings.Normalize();

        _suppressEvents = true;
        try
        {
            _sensitivityTrack.Value = Math.Clamp((int)Math.Round(_currentSettings.Sensitivity * 100.0), 20, 300);
            _accelerationTrack.Value = Math.Clamp((int)Math.Round(_currentSettings.Acceleration * 100.0), 0, 200);
            _scrollSpeedTrack.Value = Math.Clamp((int)Math.Round(_currentSettings.ScrollSpeed * 100.0), 20, 300);

            _scrollInvertCheck.Checked = _currentSettings.ScrollInvert;
            _tapToClickCheck.Checked = _currentSettings.TapToClick;
            _tapDragCheck.Checked = _currentSettings.TapDrag;
            _tapDragCheck.Enabled = _currentSettings.TapToClick;
            _rightClickZoneCheck.Checked = _currentSettings.RightClickZone;

            _toggleMuteRadio.Checked = _currentSettings.ToggleCombo == ToggleCombo.MuteClick;
            _togglePsRadio.Checked = _currentSettings.ToggleCombo == ToggleCombo.PsClick;
            _toggleOffRadio.Checked = _currentSettings.ToggleCombo == ToggleCombo.Off;
            _virtualKeyboardShortcutCheck.Checked = _currentSettings.VirtualKeyboardShortcut;
            _psButtonActionCombo.SelectedIndex = PsButtonModeToComboIndex(_currentSettings.PsButtonAction);

            _pauseInFullscreenCheck.Checked = _currentSettings.PauseInFullscreen;
            _pauseWhenSteamCheck.Checked = _currentSettings.PauseWhenSteamRunning;
            _pauseWhenDs4WindowsCheck.Checked = _currentSettings.PauseWhenDs4WindowsRunning;

            RefreshAlwaysPauseListBox(_currentSettings.AlwaysPauseFor);

            _fullBluetoothCheck.Checked = _currentSettings.ActivateFullBluetoothMode;
            _startWithWindowsCheck.Checked = _currentSettings.StartWithWindows;

            UpdateSliderLabels();
        }
        finally
        {
            _suppressEvents = false;
        }
    }

    private void WireEvents()
    {
        _sensitivityTrack.ValueChanged += OnControlChanged;
        _accelerationTrack.ValueChanged += OnControlChanged;
        _scrollSpeedTrack.ValueChanged += OnControlChanged;
        _scrollInvertCheck.CheckedChanged += OnControlChanged;
        _tapToClickCheck.CheckedChanged += OnControlChanged;
        _tapDragCheck.CheckedChanged += OnControlChanged;
        _rightClickZoneCheck.CheckedChanged += OnControlChanged;
        _toggleMuteRadio.CheckedChanged += OnControlChanged;
        _togglePsRadio.CheckedChanged += OnControlChanged;
        _toggleOffRadio.CheckedChanged += OnControlChanged;
        _virtualKeyboardShortcutCheck.CheckedChanged += OnControlChanged;
        _psButtonActionCombo.SelectedIndexChanged += OnControlChanged;
        _pauseInFullscreenCheck.CheckedChanged += OnControlChanged;
        _pauseWhenSteamCheck.CheckedChanged += OnControlChanged;
        _pauseWhenDs4WindowsCheck.CheckedChanged += OnControlChanged;
        _fullBluetoothCheck.CheckedChanged += OnControlChanged;
        _startWithWindowsCheck.CheckedChanged += OnControlChanged;

        _addExecutableButton.Click += (_, _) => AddExecutableFromInput();
        _removeExecutableButton.Click += (_, _) => RemoveSelectedExecutable();
        _captureForegroundButton.Click += (_, _) => StartForegroundCaptureCountdown();
    }

    private void OnControlChanged(object? sender, EventArgs e)
    {
        if (_suppressEvents)
        {
            return;
        }

        if (sender is RadioButton { Checked: false })
        {
            return;
        }

        _tapDragCheck.Enabled = _tapToClickCheck.Checked;
        UpdateSliderLabels();

        ToggleCombo combo = _togglePsRadio.Checked
            ? ToggleCombo.PsClick
            : _toggleOffRadio.Checked
                ? ToggleCombo.Off
                : ToggleCombo.MuteClick;

        Settings updated = _currentSettings with
        {
            Sensitivity = _sensitivityTrack.Value / 100.0,
            Acceleration = _accelerationTrack.Value / 100.0,
            ScrollSpeed = _scrollSpeedTrack.Value / 100.0,
            ScrollInvert = _scrollInvertCheck.Checked,
            TapToClick = _tapToClickCheck.Checked,
            TapDrag = _tapDragCheck.Checked,
            RightClickZone = _rightClickZoneCheck.Checked,
            ToggleCombo = combo,
            VirtualKeyboardShortcut = _virtualKeyboardShortcutCheck.Checked,
            PsButtonAction = ComboIndexToPsButtonMode(_psButtonActionCombo.SelectedIndex),
            PauseInFullscreen = _pauseInFullscreenCheck.Checked,
            PauseWhenSteamRunning = _pauseWhenSteamCheck.Checked,
            PauseWhenDs4WindowsRunning = _pauseWhenDs4WindowsCheck.Checked,
            ActivateFullBluetoothMode = _fullBluetoothCheck.Checked,
            StartWithWindows = _startWithWindowsCheck.Checked,
        };

        Settings normalized = updated.Normalize();
        _currentSettings = normalized;
        _onSettingsChanged(normalized);
    }

    private static int PsButtonModeToComboIndex(PsButtonActionMode mode) =>
        mode switch
        {
            PsButtonActionMode.MinimizeNonSteamNativeSteam => 0,
            PsButtonActionMode.MinimizeNonSteamSendShiftTab => 1,
            PsButtonActionMode.Off => 2,
            _ => 0,
        };

    private static PsButtonActionMode ComboIndexToPsButtonMode(int index) =>
        index switch
        {
            0 => PsButtonActionMode.MinimizeNonSteamNativeSteam,
            1 => PsButtonActionMode.MinimizeNonSteamSendShiftTab,
            2 => PsButtonActionMode.Off,
            _ => PsButtonActionMode.MinimizeNonSteamNativeSteam,
        };

    private void AddExecutableFromInput()
    {
        string raw = _addExecutableTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return;
        }

        string exeName = EnsureExeSuffix(raw);
        if (AddExecutableToSettings(exeName))
        {
            _addExecutableTextBox.Clear();
            _captureFeedbackLabel.Text = $"Adicionado: {exeName}";
        }
    }

    private void RemoveSelectedExecutable()
    {
        if (_alwaysPauseList.SelectedItem is not string selected)
        {
            return;
        }

        List<string> updated = [.. _currentSettings.AlwaysPauseFor.Where(
            item => !string.Equals(item, selected, StringComparison.OrdinalIgnoreCase))];
        ApplyAndRefresh(_currentSettings with { AlwaysPauseFor = updated });
        _captureFeedbackLabel.Text = $"Removido: {selected}";
    }

    private void StartForegroundCaptureCountdown()
    {
        _captureSecondsLeft = 5;
        _captureForegroundButton.Enabled = false;
        _captureForegroundButton.Text = $"Capturando em {_captureSecondsLeft} s...";
        _captureFeedbackLabel.Text = "Mude agora para a janela do jogo ou aplicativo.";
        _captureCountdownTimer.Start();
    }

    private void OnCaptureCountdownTick(object? sender, EventArgs e)
    {
        _captureSecondsLeft--;
        if (_captureSecondsLeft > 0)
        {
            _captureForegroundButton.Text = $"Capturando em {_captureSecondsLeft} s...";
            return;
        }

        _captureCountdownTimer.Stop();
        _captureForegroundButton.Enabled = true;
        _captureForegroundButton.Text = "Adicionar o jogo em primeiro plano agora";

        string? captured = _captureForegroundExecutable();
        if (string.IsNullOrWhiteSpace(captured) ||
            captured.Equals("DSTouchMouse.exe", StringComparison.OrdinalIgnoreCase) ||
            captured.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase))
        {
            _captureFeedbackLabel.Text = "Nenhum outro aplicativo detectado em primeiro plano.";
            return;
        }

        string exeName = EnsureExeSuffix(captured);
        if (AddExecutableToSettings(exeName))
        {
            _captureFeedbackLabel.Text = $"Adicionado: {exeName}";
        }
        else
        {
            _captureFeedbackLabel.Text = $"Já está na lista: {exeName}";
        }
    }

    private bool AddExecutableToSettings(string exeName)
    {
        bool alreadyExists = _currentSettings.AlwaysPauseFor.Any(
            item => string.Equals(item, exeName, StringComparison.OrdinalIgnoreCase));
        if (alreadyExists)
        {
            return false;
        }

        List<string> updated = [.. _currentSettings.AlwaysPauseFor, exeName];
        ApplyAndRefresh(_currentSettings with { AlwaysPauseFor = updated });
        return true;
    }

    private void RefreshAlwaysPauseListBox(IReadOnlyList<string> entries)
    {
        _alwaysPauseList.BeginUpdate();
        try
        {
            _alwaysPauseList.Items.Clear();
            for (int i = 0; i < entries.Count; i++)
            {
                _alwaysPauseList.Items.Add(entries[i]);
            }
        }
        finally
        {
            _alwaysPauseList.EndUpdate();
        }
    }

    private void ApplyAndRefresh(Settings settings)
    {
        Settings normalized = settings.Normalize();
        _currentSettings = normalized;
        RefreshFromSettings(normalized);
        _onSettingsChanged(normalized);
    }

    private void UpdateSliderLabels()
    {
        CultureInfo ptBr = CultureInfo.GetCultureInfo("pt-BR");
        double sensitivity = _sensitivityTrack.Value / 100.0;
        double acceleration = _accelerationTrack.Value / 100.0;
        double scrollSpeed = _scrollSpeedTrack.Value / 100.0;

        _sensitivityValueLabel.Text = sensitivity.ToString("0.00", ptBr);
        _accelerationValueLabel.Text = acceleration <= 0.001
            ? "0,00 (desligada)"
            : acceleration.ToString("0.00", ptBr);
        _scrollSpeedValueLabel.Text = scrollSpeed.ToString("0.00", ptBr);
    }

    private static string EnsureExeSuffix(string name)
    {
        string trimmed = Path.GetFileName(name.Trim());
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return name.Trim();
        }

        return trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? trimmed
            : $"{trimmed}.exe";
    }

    private static FlowLayoutPanel CreateVerticalFlow() =>
        new()
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Dock = DockStyle.Fill,
            Padding = new Padding(6),
        };

    private static GroupBox CreateGroupBox(string title) =>
        new()
        {
            Text = title,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 8),
        };

    private static Label CreateWarningLabel(string text) =>
        new()
        {
            Text = text,
            AutoSize = true,
            MaximumSize = new Size(495, 0),
            ForeColor = Color.FromArgb(146, 64, 14),
            Margin = new Padding(22, 0, 3, 4),
        };

    private static Label CreateNoteLabel(string text) =>
        new()
        {
            Text = text,
            AutoSize = true,
            MaximumSize = new Size(495, 0),
            ForeColor = Color.FromArgb(71, 85, 105),
            Margin = new Padding(22, 0, 3, 4),
        };

    private static (TrackBar Track, Label ValueLabel) AddSliderRow(
        TableLayoutPanel layout,
        int rowIndex,
        string caption,
        int min,
        int max,
        int tickFrequency)
    {
        var label = new Label
        {
            Text = caption,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(3, 6, 3, 6),
        };

        var track = new TrackBar
        {
            Minimum = min,
            Maximum = max,
            TickFrequency = tickFrequency,
            SmallChange = 5,
            LargeChange = 20,
            TickStyle = TickStyle.None,
            AutoSize = false,
            Size = new Size(205, 26),
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            Margin = new Padding(3, 2, 3, 2),
        };

        var valueLabel = new Label
        {
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(6, 6, 3, 6),
        };

        layout.Controls.Add(label, 0, rowIndex);
        layout.Controls.Add(track, 1, rowIndex);
        layout.Controls.Add(valueLabel, 2, rowIndex);

        return (track, valueLabel);
    }
}
