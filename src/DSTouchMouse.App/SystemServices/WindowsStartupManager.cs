using DSTouchMouse.Core.Diagnostics;
using DSTouchMouse.Core.Logging;
using Microsoft.Win32;

namespace DSTouchMouse.App.SystemServices;

public static class WindowsStartupManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupApprovedRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string ValueName = "DSTouchMouse";

    // Registro padrão do Windows para item habilitado em StartupApproved\Run (bit 0 == 0).
    private static readonly byte[] EnabledApprovalBytes = [0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00];

    public static StartupRegistrationStatus InspectStatus(string? currentProcessPath = null)
    {
        string? exePath = string.IsNullOrWhiteSpace(currentProcessPath)
            ? Environment.ProcessPath
            : currentProcessPath;

        if (!OperatingSystem.IsWindows())
        {
            return new StartupRegistrationStatus(StartupRegistrationState.NotRegistered, null, exePath);
        }

        try
        {
            string? runCommand = null;
            using (RegistryKey? runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false))
            {
                runCommand = runKey?.GetValue(ValueName) as string;
            }

            byte[]? approvalBytes = null;
            using (RegistryKey? approvedKey = Registry.CurrentUser.OpenSubKey(StartupApprovedRunKeyPath, writable: false))
            {
                approvalBytes = approvedKey?.GetValue(ValueName) as byte[];
            }

            return StartupRegistrationEvaluator.Evaluate(runCommand, approvalBytes, exePath);
        }
        catch
        {
            return new StartupRegistrationStatus(StartupRegistrationState.NotRegistered, null, exePath);
        }
    }

    public static bool IsEnabled() =>
        InspectStatus().State == StartupRegistrationState.ActiveCurrentPath;

    public static StartupRegistrationStatus EnsureRegistered(RollingFileLogger? logger = null)
    {
        StartupRegistrationStatus current = InspectStatus();
        if (current.State == StartupRegistrationState.ActiveCurrentPath)
        {
            logger?.Info($"Inicialização com o Windows confirmada: \"{current.RegisteredPath}\".");
            return current;
        }

        switch (current.State)
        {
            case StartupRegistrationState.StalePath:
                logger?.Info(
                    $"Caminho de inicialização desatualizado (\"{current.RegisteredPath}\"); atualizando para o executável atual.");
                break;

            case StartupRegistrationState.DisabledByWindows:
                logger?.Info(
                    "Inicialização do DSTouchMouse estava marcada como desativada em StartupApproved\\Run; reabilitando conforme configuração.");
                break;

            case StartupRegistrationState.NotRegistered:
                logger?.Info("Registrando inicialização automática com o Windows via HKCU\\...\\Run.");
                break;
        }

        _ = SetEnabled(true, logger);
        return InspectStatus();
    }

    public static bool SetEnabled(bool enabled, RollingFileLogger? logger = null)
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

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
                EnsureStartupApprovedEnabled(logger);
                logger?.Info($"Inicialização com o Windows ativada via HKCU: \"{exePath}\".");
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
                DeleteStartupApprovedEntry();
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

    private static void EnsureStartupApprovedEnabled(RollingFileLogger? logger)
    {
        try
        {
            using RegistryKey? approvedKey = Registry.CurrentUser.OpenSubKey(StartupApprovedRunKeyPath, writable: true);
            if (approvedKey is null)
            {
                return;
            }

            if (approvedKey.GetValue(ValueName) is byte[] existing &&
                !StartupRegistrationEvaluator.IsStartupApproved(existing))
            {
                approvedKey.SetValue(ValueName, EnabledApprovalBytes, RegistryValueKind.Binary);
                logger?.Info("Entrada de inicialização reabilitada em StartupApproved\\Run.");
            }
        }
        catch (Exception ex)
        {
            logger?.Warn($"Não foi possível verificar/reabilitar StartupApproved\\Run: {ex.Message}");
        }
    }

    private static void DeleteStartupApprovedEntry()
    {
        try
        {
            using RegistryKey? approvedKey = Registry.CurrentUser.OpenSubKey(StartupApprovedRunKeyPath, writable: true);
            approvedKey?.DeleteValue(ValueName, throwOnMissingValue: false);
        }
        catch
        {
            // Limpeza opcional; não impede desativação do autostart.
        }
    }
}
