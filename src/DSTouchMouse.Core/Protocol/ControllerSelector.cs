namespace DSTouchMouse.Core.Protocol;

public static class ControllerSelector
{
    public static int SelectPrimaryIndex(ReadOnlySpan<ControllerCandidate> candidates)
    {
        if (candidates.IsEmpty)
        {
            return -1;
        }

        // Prefere USB quando houver USB e Bluetooth simultâneos (ex.: troca Bluetooth -> USB
        // enquanto o Windows ainda mantém o endpoint Bluetooth em cache).
        for (int i = 0; i < candidates.Length; i++)
        {
            if (candidates[i].Connection == ConnectionType.Usb)
            {
                return i;
            }
        }

        return 0;
    }

    public static bool ShouldSwitchToBetterConnection(
        ConnectionType activeConnection,
        string activeDevicePath,
        ReadOnlySpan<ControllerCandidate> availableCandidates)
    {
        if (availableCandidates.IsEmpty)
        {
            return true;
        }

        bool activeStillPresent = false;
        bool hasUsbCandidate = false;

        for (int i = 0; i < availableCandidates.Length; i++)
        {
            ControllerCandidate c = availableCandidates[i];
            if (string.Equals(c.DevicePath, activeDevicePath, StringComparison.OrdinalIgnoreCase))
            {
                activeStillPresent = true;
            }

            if (c.Connection == ConnectionType.Usb)
            {
                hasUsbCandidate = true;
            }
        }

        if (!activeStillPresent)
        {
            return true;
        }

        // Se estava em Bluetooth e sofreu timeout de leitura enquanto um controle USB apareceu,
        // encerra a sessão Bluetooth para assumir imediatamente o USB.
        return activeConnection == ConnectionType.Bluetooth && hasUsbCandidate;
    }
}
