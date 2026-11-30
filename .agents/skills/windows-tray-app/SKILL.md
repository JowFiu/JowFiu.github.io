---
name: windows-tray-app
description: Especificação do app WinForms de bandeja (sem janela principal), instância única via Mutex, autostart via HKCU, configurações JSON versionadas com backup .bak, regras de pausa baseadas em eventos, reconexão e publicação self-contained single-file win-x64.
---

# Windows Tray Application (`windows-tray-app`)

Esta skill especifica a arquitetura do aplicativo Windows `DSTouchMouse.App` (`net10.0-windows`, WinForms).

## 1. Interface somente na Bandeja (System Tray)

- O aplicativo inicia e opera **apenas como ícone na bandeja do sistema** (usando `ApplicationContext` sem `Form` principal visível ao iniciar).
- Todos os textos visíveis ao usuário e logs devem estar em **português do Brasil (pt-BR)**.
- **Itens obrigatórios do menu de contexto da bandeja**:
  1. **Status** (item informativo desabilitado): estado de conexão (`Conectado via USB` / `Conectado via Bluetooth` / `Desconectado`), nível/estado da bateria, e estado operacional (`Ativo` ou `Pausado` com a lista de motivos).
  2. **Ativar / Pausar** (alterna a pausa manual).
  3. **Configurações** (abre janela modal/auxiliar sob demanda).
  4. **Diagnóstico** (exibe informações do dispositivo, modo Bluetooth, contador de erros de CRC, motivos de pausa, etc.).
  5. **Iniciar com o Windows** (item com marca de seleção).
  6. **Abrir pasta de logs** (`%LOCALAPPDATA%\DSTouchMouse\logs`).
  7. **Sair** (solta botões pressionados, encerra threads e fecha o app limpo).

## 2. Instância Única e Inicialização com o Windows

- **Instância única**: garantida por `Mutex` nomeado (escopo de usuário, ex.: `Local\DSTouchMouse_SingleInstance`). Se outra instância já estiver ativa, encerrar silenciosamente sem duplicar o ícone na bandeja.
- **Iniciar com o Windows** (sem privilégios de administrador):
  - Chave de registro: `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`
  - Valor: `"DSTouchMouse"` apontando para o executável atual (`Environment.ProcessPath`).

## 3. Configurações e Logs

- **Configurações**: `%APPDATA%\DSTouchMouse\settings.json`.
  - JSON com campo de versão (`Version = 1`).
  - Se o arquivo estiver corrompido ou ilegível: renomear para `settings.json.bak`, carregar os valores padrão e avisar o usuário **uma única vez** (notificação/balão na bandeja).
- **Logs**: `%LOCALAPPDATA%\DSTouchMouse\logs`.
  - Rotação de **1 MB × 3 arquivos**.
  - **Nunca** logar por report HID (apenas eventos de ciclo de vida, conexão/desconexão, erros, trocas de modo e mudanças de pausa).
- **Resiliência**: exceções não tratadas na thread HID ou eventos devem ser registradas no log e acionar reconexão segura; o aplicativo nunca pode encerrar em silêncio.

## 4. Regras de Pausa (Motivos Somados)

Os motivos de pausa são combinados por flags (`PauseReason`). O touchpad fica **ativo somente quando nenhum motivo está presente** (`ActiveReasons == PauseReason.None`):

1. **Manual**: acionado pelo menu da bandeja ou pelo atalho do controle (`ToggleCombo`).
2. **Jogo/app em tela cheia em primeiro plano** (`PauseInFullscreen`, padrão `true`):
   - Janela em primeiro plano cobrindo todo o monitor, **exceto** área de trabalho (`Progman`, `WorkerW`), Windows Explorer (`explorer.exe`) e o próprio `DSTouchMouse`.
3. **Executável na lista `AlwaysPauseFor`** (padrão vazia `[]`): pausa enquanto qualquer executável listado estiver ativo/em execução.
4. **Steam aberta (`steam.exe`)** (`PauseWhenSteamRunning`, padrão `true`):
   - Com a Steam aberta, a própria Steam costuma transformar o touchpad do DualSense em mouse, fazendo o cursor andar em dobro.
   - Documentar no `README.md` que quem deixa a Steam aberta o dia todo sem usar o touchpad da Steam pode desativar essa opção.
5. **DS4Windows aberto** (`PauseWhenDs4WindowsRunning`, padrão `false`):
   - Documentar no `README.md` que o usuário deve desativar o mouse pelo touchpad no perfil do DS4Windows ao usar ambos simultaneamente.
6. **Sessão bloqueada**: via `SystemEvents.SessionSwitch` (`SessionLock` / `SessionUnlock`).
7. **Suspensão do sistema**: via `SystemEvents.PowerModeChanged` (`Suspend` / `Resume`).

### Detecção Eficiente (Sem Polling Rápido)

- Janela em primeiro plano: orientada a eventos via `SetWinEventHook` (`EVENT_SYSTEM_FOREGROUND`).
- Bloqueio de sessão e suspensão: orientados a eventos via `Microsoft.Win32.SystemEvents` (`SessionSwitch` e `PowerModeChanged`).
- Verificação da lista de processos (`steam.exe`, `DS4Windows.exe`, `AlwaysPauseFor`): no máximo **a cada 3 segundos** (nunca polling rápido).

## 5. Reconexão Automática

- Ouvir `DeviceList.Local.Changed` (HidSharp) para detectar conexão/desconexão de dispositivos HID.
- Reavaliar e reconectar automaticamente ao retornar da suspensão (`PowerModes.Resume`) e em caso de erro de leitura ou dispositivo temporariamente em uso exclusivo (retentativa a cada 5 s).
- Sempre chamar `GestureEngine.Reset(...)` ao pausar, desconectar ou sair, enviando `ButtonUp` para qualquer botão que estivesse pressionado.

## 6. Publicação (Single-File `win-x64`)

O perfil/configuração de publicação deve produzir um único `.exe` self-contained para `win-x64`:

- `<RuntimeIdentifier>win-x64</RuntimeIdentifier>`
- `<SelfContained>true</SelfContained>`
- `<PublishSingleFile>true</PublishSingleFile>`
- `<IncludeNativeLibrariesForSelfExtract>true</IncludeNativeLibrariesForSelfExtract>`
- `<EnableCompressionInSingleFile>true</EnableCompressionInSingleFile>`
- `<PublishTrimmed>false</PublishTrimmed>` (WinForms não suporta trimming).
