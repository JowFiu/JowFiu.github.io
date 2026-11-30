using DSTouchMouse.Core.Diagnostics;
using DSTouchMouse.Core.Pause;
using DSTouchMouse.Core.Protocol;
using Xunit;

namespace DSTouchMouse.Core.Tests.Diagnostics;

public sealed class ControllerStatusFormatterTests
{
    [Fact]
    public void ExactSkillStatusMessages_MatchSpecification()
    {
        Assert.Equal(
            "Controle oculto pelo HidHide: adicione DSTouchMouse.exe na lista de aplicativos do HidHide",
            ControllerStatusFormatter.HidHideHiddenStatus);

        Assert.Equal(
            "Controle em uso exclusivo por outro programa (ex.: DS4Windows em modo exclusivo)",
            ControllerStatusFormatter.ExclusiveUseStatus);

        Assert.Equal(
            "Controle em modo simples: touchpad indisponível",
            ControllerStatusFormatter.BluetoothSimpleModeStatus);
    }

    [Fact]
    public void FormatTrayTooltip_AlwaysFitsWithin63CharactersAndIncludesConnectionAndBattery()
    {
        var battery = new BatteryStatus(BatteryChargeState.Discharging, 85, 8, 0);

        string usbTooltip = ControllerStatusFormatter.FormatTrayTooltip(true, ConnectionType.Usb, battery, PauseReason.None, null);
        Assert.Contains("Conectado (USB)", usbTooltip, StringComparison.Ordinal);
        Assert.Contains("85%", usbTooltip, StringComparison.Ordinal);
        Assert.True(usbTooltip.Length <= ControllerStatusFormatter.MaxTrayTooltipLength);

        string btTooltip = ControllerStatusFormatter.FormatTrayTooltip(true, ConnectionType.Bluetooth, battery, PauseReason.Manual, null);
        Assert.Contains("Conectado (Bluetooth)", btTooltip, StringComparison.Ordinal);
        Assert.Contains("85%", btTooltip, StringComparison.Ordinal);
        Assert.Contains("Manual", btTooltip, StringComparison.Ordinal);
        Assert.True(btTooltip.Length <= ControllerStatusFormatter.MaxTrayTooltipLength);

        string fullscreenTooltip = ControllerStatusFormatter.FormatTrayTooltip(
            true,
            ConnectionType.Usb,
            battery,
            PauseReason.FullscreenApp | PauseReason.SteamRunning,
            null);
        Assert.Contains("Tela cheia", fullscreenTooltip, StringComparison.Ordinal);
        Assert.Contains("Steam", fullscreenTooltip, StringComparison.Ordinal);
        Assert.True(fullscreenTooltip.Length <= ControllerStatusFormatter.MaxTrayTooltipLength);

        string alertTooltip = ControllerStatusFormatter.FormatTrayTooltip(
            false,
            ConnectionType.Unknown,
            default,
            PauseReason.None,
            ControllerStatusFormatter.HidHideHiddenStatus);
        Assert.True(alertTooltip.Length <= ControllerStatusFormatter.MaxTrayTooltipLength);
    }

    [Fact]
    public void FormatTrayMenuStatus_IncludesConnectionBatteryAndPauseState()
    {
        var battery = new BatteryStatus(BatteryChargeState.Charging, 75, 7, 1);

        string status = ControllerStatusFormatter.FormatTrayMenuStatus(
            true,
            ConnectionType.Bluetooth,
            battery,
            PauseReason.Manual,
            null);

        Assert.Contains("Conectado (Bluetooth)", status, StringComparison.Ordinal);
        Assert.Contains("75%", status, StringComparison.Ordinal);
        Assert.Contains("Pausado (Manual)", status, StringComparison.Ordinal);
    }
}
