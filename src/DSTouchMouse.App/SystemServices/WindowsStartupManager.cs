using DSTouchMouse.Core.Logging;
using Microsoft.Win32;

namespace DSTouchMouse.App.SystemServices;

public static class WindowsStartupManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "DSTouchMouse";

    public static bool IsEnabled()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            string? value = key?.GetValue(ValueName) as string;
            return !string.IsNullOrWhiteSpace(value);
        }
        catch
        {
            return false;
        }
    }

    public static bool SetEnabled(bool enabled, RollingFileLogger? logger = null)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                ?? Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);

            if (key is null)
            {
                logger?.Warn("Não foi possível abrir a chave HKCU\\...\\Run para configurar inicialização com o Windows.");
                return false;
            }

            if (enabled)
            {
                string? exePath = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(exePath))
                {
                    logger?.Warn("Não foi possível determinar o caminho do executável para o autostart.");
                    return false;
                }

                key.SetValue(ValueName, $"\"{exePath}\"", RegistryValueKind.String);
                logger?.Info("Inicialização com o Windows ativada via HKCU.");
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
                logger?.Info("Inicialização com o Windows desativada.");
            }

            return true;
        }
        catch (Exception ex)
        {
            logger?.Error("Falha ao atualizar a configuração de inicialização com o Windows.", ex);
            return false;
        }
    }
}
