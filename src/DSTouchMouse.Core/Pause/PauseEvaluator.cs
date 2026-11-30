using DSTouchMouse.Core.Configuration;

namespace DSTouchMouse.Core.Pause;

public static class PauseEvaluator
{
    public const string SteamProcessName = "steam";
    public const string Ds4WindowsProcessName = "ds4windows";

    public static PauseReason Evaluate(in PauseSignals signals, Settings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        PauseReason reasons = PauseReason.None;

        if (signals.IsManualPaused)
        {
            reasons |= PauseReason.Manual;
        }

        if (settings.PauseInFullscreen && signals.IsFullscreenForeground)
        {
            reasons |= PauseReason.FullscreenApp;
        }

        if (signals.IsAlwaysPauseProcessRunning)
        {
            reasons |= PauseReason.AlwaysPauseProcess;
        }

        if (settings.PauseWhenSteamRunning && signals.IsSteamRunning)
        {
            reasons |= PauseReason.SteamRunning;
        }

        if (settings.PauseWhenDs4WindowsRunning && signals.IsDs4WindowsRunning)
        {
            reasons |= PauseReason.Ds4WindowsRunning;
        }

        if (signals.IsSessionLocked)
        {
            reasons |= PauseReason.SessionLocked;
        }

        if (signals.IsSystemSuspended)
        {
            reasons |= PauseReason.SystemSuspended;
        }

        return reasons;
    }

    public static bool IsPaused(PauseReason reasons) => reasons != PauseReason.None;

    public static (bool IsSteamRunning, bool IsDs4WindowsRunning, bool IsAlwaysPauseProcessRunning) InspectProcesses(
        ReadOnlySpan<string> runningProcessNames,
        Settings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        bool steamRunning = false;
        bool ds4WindowsRunning = false;
        bool alwaysPauseRunning = false;

        for (int i = 0; i < runningProcessNames.Length; i++)
        {
            ReadOnlySpan<char> normalized = NormalizeProcessName(runningProcessNames[i]);
            if (normalized.IsEmpty)
            {
                continue;
            }

            if (!steamRunning && normalized.Equals(SteamProcessName, StringComparison.OrdinalIgnoreCase))
            {
                steamRunning = true;
            }

            if (!ds4WindowsRunning && normalized.Equals(Ds4WindowsProcessName, StringComparison.OrdinalIgnoreCase))
            {
                ds4WindowsRunning = true;
            }

            if (!alwaysPauseRunning && MatchesAlwaysPauseList(normalized, settings.AlwaysPauseFor))
            {
                alwaysPauseRunning = true;
            }
        }

        return (steamRunning, ds4WindowsRunning, alwaysPauseRunning);
    }

    public static string FormatStatusPtBr(PauseReason reasons)
    {
        if (reasons == PauseReason.None)
        {
            return "Ativo";
        }

        var parts = new List<string>(7);

        if (reasons.HasFlag(PauseReason.Manual))
        {
            parts.Add("Manual");
        }

        if (reasons.HasFlag(PauseReason.FullscreenApp))
        {
            parts.Add("Tela cheia");
        }

        if (reasons.HasFlag(PauseReason.AlwaysPauseProcess))
        {
            parts.Add("Aplicativo na lista de pausa");
        }

        if (reasons.HasFlag(PauseReason.SteamRunning))
        {
            parts.Add("Steam aberta");
        }

        if (reasons.HasFlag(PauseReason.Ds4WindowsRunning))
        {
            parts.Add("DS4Windows aberto");
        }

        if (reasons.HasFlag(PauseReason.SessionLocked))
        {
            parts.Add("Sessão bloqueada");
        }

        if (reasons.HasFlag(PauseReason.SystemSuspended))
        {
            parts.Add("Sistema suspenso");
        }

        return $"Pausado ({string.Join(", ", parts)})";
    }

    private static bool MatchesAlwaysPauseList(ReadOnlySpan<char> normalizedProcessName, IReadOnlyList<string> alwaysPauseFor)
    {
        for (int i = 0; i < alwaysPauseFor.Count; i++)
        {
            ReadOnlySpan<char> candidate = NormalizeProcessName(alwaysPauseFor[i]);
            if (!candidate.IsEmpty && normalizedProcessName.Equals(candidate, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static ReadOnlySpan<char> NormalizeProcessName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return ReadOnlySpan<char>.Empty;
        }

        ReadOnlySpan<char> span = name.AsSpan().Trim();
        int slashIndex = span.LastIndexOfAny('\\', '/');
        if (slashIndex >= 0)
        {
            span = span.Slice(slashIndex + 1);
        }

        if (span.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            span = span.Slice(0, span.Length - 4);
        }

        return span;
    }
}
