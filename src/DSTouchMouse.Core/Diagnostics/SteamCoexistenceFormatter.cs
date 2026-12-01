namespace DSTouchMouse.Core.Diagnostics;

public static class SteamCoexistenceFormatter
{
    public const string SteamSetupGuideTextPtBr =
        "Para usar o DSTouchMouse sem conflito com a Steam (mantendo o controle normal dentro dos jogos):\n\n" +
        "1. Na Steam, clique em Steam (canto superior esquerdo) → Configurações → Controle.\n" +
        "2. Role até o fim, na seção \"Layouts de controle fora de jogos\".\n" +
        "3. Em \"Layout da área de trabalho\", clique em Editar → ícone de engrenagem (⚙) → Desativar Entrada Steam → Confirmar.\n" +
        "4. (Opcional) Faça o mesmo em \"Layout de atalhos do botão guia\" para evitar atalhos acidentais.\n" +
        "5. Verifique se a Steam NÃO está marcada como \"Executar como administrador\" (clique direito no atalho da Steam → Propriedades → Compatibilidade), pois o Windows (UIPI) bloqueia cliques do touchpad em janelas de Administrador.\n\n" +
        "Dentro dos jogos da Steam, o DualSense continua funcionando normalmente.";

    public static string FormatDiagnosticsSummary(SteamCoexistenceState state, bool pauseWhenSteamRunning) =>
        state switch
        {
            SteamCoexistenceState.NotRunning => "Fechada",
            SteamCoexistenceState.RunningElevated => "Aberta como Administrador (UIPI)",
            SteamCoexistenceState.RunningNormal => pauseWhenSteamRunning
                ? "Aberta (pausado por opção)"
                : "Aberta (touchpad ativo)",
            _ => "Desconhecida",
        };

    public static string? FormatDiagnosticsMessage(SteamCoexistenceState state, bool pauseWhenSteamRunning) =>
        state switch
        {
            SteamCoexistenceState.RunningElevated =>
                "A Steam está executando como Administrador: o Windows (UIPI) bloqueia cliques do touchpad na janela da Steam. Desmarque \"Executar como administrador\" nas propriedades da Steam e reinicie a Steam.",
            SteamCoexistenceState.RunningNormal when !pauseWhenSteamRunning =>
                "Steam aberta com touchpad ativo. Se o cursor ficar estranho ou não clicar na Steam, desative o Layout da área de trabalho (Steam → Configurações → Controle → Layout da área de trabalho → Editar → ⚙ → Desativar Entrada Steam).",
            _ => null,
        };
}
