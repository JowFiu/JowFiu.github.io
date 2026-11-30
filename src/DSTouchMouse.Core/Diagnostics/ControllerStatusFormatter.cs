using DSTouchMouse.Core.Pause;
using DSTouchMouse.Core.Protocol;

namespace DSTouchMouse.Core.Diagnostics;

public static class ControllerStatusFormatter
{
    public const int MaxTrayTooltipLength = 63;

    public const string HidHideHiddenStatus =
        "Controle oculto pelo HidHide: adicione DSTouchMouse.exe na lista de aplicativos do HidHide";

    public const string ExclusiveUseStatus =
        "Controle em uso exclusivo por outro programa (ex.: DS4Windows em modo exclusivo)";

    public const string BluetoothSimpleModeStatus =
        "Controle em modo simples: touchpad indisponível";

    public static string FormatConnectionShort(ConnectionType connection) =>
        connection switch
        {
            ConnectionType.Usb => "USB",
            ConnectionType.Bluetooth => "Bluetooth",
            _ => "Desconhecida",
        };

    public static string FormatConnectedLabel(ConnectionType connection) =>
        connection switch
        {
            ConnectionType.Usb => "Conectado (USB)",
            ConnectionType.Bluetooth => "Conectado (Bluetooth)",
            _ => "Conectado",
        };

    public static string FormatBattery(BatteryStatus battery) =>
        battery.State switch
        {
            BatteryChargeState.Discharging when battery.Percentage.HasValue => $"{battery.Percentage.Value}% (Descarregando)",
            BatteryChargeState.Charging when battery.Percentage.HasValue => $"{battery.Percentage.Value}% (Carregando)",
            BatteryChargeState.Full => "100% (Cheia)",
            _ => "Desconhecida",
        };

    public static string FormatBatteryCompact(BatteryStatus battery) =>
        battery.State switch
        {
            BatteryChargeState.Discharging when battery.Percentage.HasValue => $"{battery.Percentage.Value}%",
            BatteryChargeState.Charging when battery.Percentage.HasValue => $"{battery.Percentage.Value}% carreg.",
            BatteryChargeState.Full => "100%",
            _ => "N/D",
        };

    public static string FormatTrayMenuStatus(
        bool isConnected,
        ConnectionType connection,
        BatteryStatus battery,
        PauseReason pauseReasons,
        string? alertMessage)
    {
        if (!string.IsNullOrWhiteSpace(alertMessage))
        {
            return alertMessage;
        }

        if (!isConnected)
        {
            return "Desconectado";
        }

        string connText = FormatConnectedLabel(connection);
        string batText = FormatBatteryCompact(battery);
        string pauseText = PauseEvaluator.FormatStatusPtBr(pauseReasons);
        return $"{connText} | Bateria: {batText} | {pauseText}";
    }

    public static string FormatTrayTooltip(
        bool isConnected,
        ConnectionType connection,
        BatteryStatus battery,
        PauseReason pauseReasons,
        string? alertMessage)
    {
        string text;
        if (!isConnected)
        {
            text = string.IsNullOrWhiteSpace(alertMessage)
                ? "DSTouchMouse — Desconectado"
                : $"DSTouchMouse — {alertMessage}";
        }
        else if (!string.IsNullOrWhiteSpace(alertMessage))
        {
            text = $"DSTouchMouse — {alertMessage}";
        }
        else
        {
            string connText = FormatConnectedLabel(connection);
            string batText = FormatBatteryCompact(battery);
            string stateText = PauseEvaluator.IsPaused(pauseReasons) ? "Pausado" : "Ativo";
            text = $"DSTouchMouse — {connText} | {batText} | {stateText}";
        }

        if (text.Length > MaxTrayTooltipLength)
        {
            return string.Concat(text.AsSpan(0, MaxTrayTooltipLength - 3), "...");
        }

        return text;
    }
}
