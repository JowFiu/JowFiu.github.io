namespace DSTouchMouse.Core.Diagnostics;

public enum StartupRegistrationState
{
    NotRegistered = 0,
    DisabledByWindows = 1,
    StalePath = 2,
    ActiveCurrentPath = 3,
}

public readonly record struct StartupRegistrationStatus(
    StartupRegistrationState State,
    string? RegisteredPath,
    string? CurrentPath);

public static class StartupRegistrationEvaluator
{
    public static StartupRegistrationStatus Evaluate(
        string? registryCommand,
        ReadOnlySpan<byte> startupApprovedBytes,
        string? currentProcessPath)
    {
        string? registeredPath = ExtractExecutablePath(registryCommand);
        if (string.IsNullOrWhiteSpace(registeredPath))
        {
            return new StartupRegistrationStatus(StartupRegistrationState.NotRegistered, null, currentProcessPath);
        }

        if (!IsStartupApproved(startupApprovedBytes))
        {
            return new StartupRegistrationStatus(StartupRegistrationState.DisabledByWindows, registeredPath, currentProcessPath);
        }

        if (!PathsMatch(registeredPath, currentProcessPath))
        {
            return new StartupRegistrationStatus(StartupRegistrationState.StalePath, registeredPath, currentProcessPath);
        }

        return new StartupRegistrationStatus(StartupRegistrationState.ActiveCurrentPath, registeredPath, currentProcessPath);
    }

    public static string? ExtractExecutablePath(string? registryCommand)
    {
        if (string.IsNullOrWhiteSpace(registryCommand))
        {
            return null;
        }

        ReadOnlySpan<char> trimmed = registryCommand.AsSpan().Trim();
        if (trimmed.IsEmpty)
        {
            return null;
        }

        if (trimmed[0] == '"')
        {
            ReadOnlySpan<char> afterOpen = trimmed.Slice(1);
            int closeQuote = afterOpen.IndexOf('"');
            ReadOnlySpan<char> quoted = closeQuote >= 0 ? afterOpen.Slice(0, closeQuote) : afterOpen;
            quoted = quoted.Trim();
            return quoted.IsEmpty ? null : new string(quoted);
        }

        int exeIndex = trimmed.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exeIndex >= 0)
        {
            int endOfExe = exeIndex + 4;
            if (endOfExe == trimmed.Length || char.IsWhiteSpace(trimmed[endOfExe]))
            {
                return new string(trimmed.Slice(0, endOfExe));
            }
        }

        int firstSpace = trimmed.IndexOf(' ');
        ReadOnlySpan<char> unquoted = firstSpace >= 0 ? trimmed.Slice(0, firstSpace) : trimmed;
        return unquoted.IsEmpty ? null : new string(unquoted);
    }

    public static bool IsStartupApproved(ReadOnlySpan<byte> approvalBytes)
    {
        if (approvalBytes.IsEmpty)
        {
            return true;
        }

        // No Windows 10/11 (HKCU\...\Explorer\StartupApproved\Run), bit 0 == 0 (ex.: 0x02, 0x06) indica habilitado;
        // bit 0 == 1 (ex.: 0x03, 0x07) indica desativado pelo Gerenciador de Tarefas / Aplicativos de inicialização.
        return (approvalBytes[0] & 0x01) == 0;
    }

    public static bool PathsMatch(string? registeredPath, string? currentPath)
    {
        if (string.IsNullOrWhiteSpace(registeredPath) || string.IsNullOrWhiteSpace(currentPath))
        {
            return false;
        }

        string normalizedRegistered = NormalizePathForComparison(registeredPath);
        string normalizedCurrent = NormalizePathForComparison(currentPath);
        return string.Equals(normalizedRegistered, normalizedCurrent, StringComparison.OrdinalIgnoreCase);
    }

    public static string FormatDiagnosticsSummary(StartupRegistrationStatus status) =>
        status.State switch
        {
            StartupRegistrationState.ActiveCurrentPath => "Ativo (HKCU\\...\\Run)",
            StartupRegistrationState.StalePath => "Caminho desatualizado (outro executável)",
            StartupRegistrationState.DisabledByWindows => "Desativado no Gerenciador de Tarefas do Windows",
            StartupRegistrationState.NotRegistered => "Desativado",
            _ => "Desconhecido",
        };

    public static string? FormatDiagnosticsWarning(StartupRegistrationStatus status) =>
        status.State switch
        {
            StartupRegistrationState.DisabledByWindows =>
                "O Windows desativou o DSTouchMouse nos Aplicativos de inicialização. Reative \"Iniciar com o Windows\" no menu da bandeja ou habilite no Gerenciador de Tarefas → Aplicativos de inicialização.",
            StartupRegistrationState.StalePath =>
                $"A inicialização do Windows aponta para outro caminho ({status.RegisteredPath}). Reative \"Iniciar com o Windows\" ou reinicie o app para atualizar automaticamente.",
            _ => null,
        };

    private static string NormalizePathForComparison(string path) =>
        path.Trim().Trim('"').Replace('/', '\\');
}
