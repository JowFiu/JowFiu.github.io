using System.Globalization;
using DSTouchMouse.Core.Configuration;

namespace DSTouchMouse.App.UI;

internal sealed class SettingsForm : Form
{
    private readonly Action<Settings> _onSettingsChanged;
    private Settings _currentSettings;
    private bool _suppressEvents;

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

    private readonly CheckBox _fullBluetoothCheck;
    private readonly CheckBox _startWithWindowsCheck;

    public SettingsForm(Settings initialSettings, Action<Settings> onSettingsChanged)
    {
        ArgumentNullException.ThrowIfNull(initialSettings);
        ArgumentNullException.ThrowIfNull(onSettingsChanged);

        _currentSettings = initialSettings.Normalize();
        _onSettingsChanged = onSettingsChanged;

        Text = "DSTouchMouse — Configurações";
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
            MaximumSize = new Size(560, 0),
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
        pointerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
        pointerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));

        (_sensitivityTrack, _sensitivityValueLabel) = AddSliderRow(
            pointerLayout, 0, "Sensibilidade:", 20, 300, 20);
        (_accelerationTrack, _accelerationValueLabel) = AddSliderRow(
            pointerLayout, 1, "Aceleração:", 0, 200, 20);
        (_scrollSpeedTrack, _scrollSpeedValueLabel) = AddSliderRow(
            pointerLayout, 2, "Velocidade da rolagem:", 20, 300, 20);

        _scrollInvertCheck = new CheckBox
        {
            Text = "Inverter direção da rolagem (rolagem natural)",
            AutoSize = true,
            Margin = new Padding(3, 6, 3, 2),
        };
        pointerLayout.Controls.Add(_scrollInvertCheck, 0, 3);
        pointerLayout.SetColumnSpan(_scrollInvertCheck, 3);

        pointerGroup.Controls.Add(pointerLayout);
        root.Controls.Add(pointerGroup);

        // --- Toques e cliques ---
        var gesturesGroup = CreateGroupBox("Toques e cliques");
        var gesturesLayout = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Dock = DockStyle.Fill,
            Padding = new Padding(6),
        };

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
        root.Controls.Add(gesturesGroup);

        // --- Atalho liga/desliga ---
        var toggleGroup = CreateGroupBox("Atalho liga/desliga no controle");
        var toggleLayout = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Dock = DockStyle.Fill,
            Padding = new Padding(6),
        };

        _toggleMuteRadio = new RadioButton
        {
            Text = "Mute (microfone) + clique do touchpad (padrão)",
            AutoSize = true,
            Margin = new Padding(3, 2, 3, 3),
        };
        _togglePsRadio = new RadioButton
        {
            Text = "Botão PS + clique do touchpad",
            AutoSize = true,
            Margin = new Padding(3, 2, 3, 1),
        };
        var psWarningLabel = CreateWarningLabel(
            "Aviso: com o DS4Windows aberto o botão PS pode abrir a Xbox Game Bar e, com a Steam aberta, pode abrir a Steam.");
        _toggleOffRadio = new RadioButton
        {
            Text = "Nenhum (desativar atalho no controle)",
            AutoSize = true,
            Margin = new Padding(3, 4, 3, 2),
        };

        toggleLayout.Controls.Add(_toggleMuteRadio);
        toggleLayout.Controls.Add(_togglePsRadio);
        toggleLayout.Controls.Add(psWarningLabel);
        toggleLayout.Controls.Add(_toggleOffRadio);
        toggleGroup.Controls.Add(toggleLayout);
        root.Controls.Add(toggleGroup);

        // --- Bluetooth e Sistema ---
        var systemGroup = CreateGroupBox("Bluetooth e sistema");
        var systemLayout = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Dock = DockStyle.Fill,
            Padding = new Padding(6),
        };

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
            Margin = new Padding(3, 8, 3, 2),
        };

        systemLayout.Controls.Add(_fullBluetoothCheck);
        systemLayout.Controls.Add(btWarningLabel);
        systemLayout.Controls.Add(_startWithWindowsCheck);
        systemGroup.Controls.Add(systemLayout);
        root.Controls.Add(systemGroup);

        // --- Botões de rodapé ---
        var buttonsPanel = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 10, 0, 0),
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
        restoreButton.Click += (_, _) => ApplyAndSave(Settings.Default);

        buttonsPanel.Controls.Add(closeButton);
        buttonsPanel.Controls.Add(restoreButton);
        root.Controls.Add(buttonsPanel);

        Controls.Add(root);
        AcceptButton = closeButton;
        CancelButton = closeButton;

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
        _fullBluetoothCheck.CheckedChanged += OnControlChanged;
        _startWithWindowsCheck.CheckedChanged += OnControlChanged;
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
            ActivateFullBluetoothMode = _fullBluetoothCheck.Checked,
            StartWithWindows = _startWithWindowsCheck.Checked,
        };

        Settings normalized = updated.Normalize();
        _currentSettings = normalized;
        _onSettingsChanged(normalized);
    }

    private void ApplyAndSave(Settings settings)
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
            Size = new Size(210, 26),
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
