# Changelog

Todas as mudanças notáveis do **DSTouchMouse** serão documentadas neste arquivo.

O formato segue [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/) e o versionamento segue [Semantic Versioning](https://semver.org/lang/pt-BR/).

## [1.3.1] — 2026-12-01

### Corrigido

- **Inicialização automática com o Windows confiável após desligar/reiniciar o PC**:
  - `StartWithWindows` agora vem **ativado (`true`) por padrão** (com migração única `Version: 1/2 → 3` para quem atualiza de versões anteriores, preservando normalmente o desmarque manual caso o usuário opte por desativar).
  - **Auto-reparo do caminho em `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`**: a cada abertura do app com *Iniciar com o Windows* ativado, `WindowsStartupManager.EnsureRegistered` verifica se o registro aponta exatamente para o `DSTouchMouse.exe` atual — corrigindo automaticamente casos em que o usuário baixou uma versão nova (`DSTouchMouse (1).exe`), moveu o arquivo ou apagou a versão antiga.
  - **Detecção e reparo de `StartupApproved\Run`**: verifica o sinalizador binário do Gerenciador de Tarefas do Windows (`HKCU\...\Explorer\StartupApproved\Run`) e reabilita a entrada quando marcada como desativada pelo Windows, evitando que o menu mostre "Iniciar com o Windows" marcado enquanto o Windows bloqueia a inicialização.
  - **Encerramento limpo ao desligar o Windows**: `TrayApplicationContext` agora trata `SystemEvents.SessionEnding` para soltar botões pressionados e encerrar a thread de bandeja com segurança.
  - **Visibilidade no Diagnóstico**: nova linha **"Inicialização:"** na janela **Diagnóstico...** indicando em tempo real se a inicialização automática está ativa no caminho atual, desatualizada ou desativada no Gerenciador de Tarefas do Windows.

## [1.3.0] — 2026-12-01

### Adicionado

- **Ação inteligente do botão PS em jogos (`PsButtonAction`)**:
  - Detecção de **toque rápido do botão PS** (`≤ 450 ms` ao soltar) no `GestureEngine` com **zero alocação por frame**: nunca dispara ao segurar por ~10 s para desligar o controle no Bluetooth, nunca conflita com o atalho `PS + clique`, e fica suprimido enquanto o app estiver pausado.
  - Classificação pura no Core (`PsButtonActionClassifier`) + inspeção Win32 sem privilégios de administrador (`PsButtonGameActionService`, `[LibraryImport]` puro):
    - **Jogos fora da Steam** (Epic, Game Pass, emuladores, `.exe` avulso): minimiza a janela com `ShowWindowAsync(SW_MINIMIZE)` e, se o jogo em tela cheia exclusiva DirectX/Vulkan continuar em primeiro plano após 120 ms, aplica fallback assíncrono `Win + D` via `SendInput`.
    - **Jogos da Steam** (detectados por caminho `\steamapps\common\`, processo pai/ancestral `steam.exe` até 6 níveis ou DLLs `GameOverlayRenderer*.dll` / `steam_api*.dll`): nunca minimiza. No modo padrão (`MinimizeNonSteamNativeSteam`), deixa a Steam abrir nativamente o **menu lateral de opções** (sem duplo disparo de abrir/fechar); no modo alternativo (`MinimizeNonSteamSendShiftTab`), envia `Shift + Tab` via `SendInput` para jogos em que a Steam não captura o botão PS.
    - **Área de trabalho, Windows Shell, próprio DSTouchMouse e cliente/Big Picture da Steam**: ignorados com segurança para não minimizar janelas do sistema nem interferir na navegação do Big Picture.
  - Nova opção **"Botão PS (toque rápido em jogos)"** na janela **Configurações...** com os 3 modos (nativo Steam padrão, enviar `Shift+Tab` ou desativado).

## [1.2.0] — 2026-11-30

### Alterado

- **Touchpad ativo 100% do tempo em jogos, Steam Big Picture e launchers por padrão**:
  - `PauseInFullscreen` e `PauseWhenSteamRunning` agora vêm **desligados (`false`) por padrão**, mantendo o touchpad funcionando como mouse mesmo durante jogos em tela cheia, no **Steam Big Picture** e em launchers que exigem clique de mouse (ex.: botão *Play* do Skyrim), sem impactar analógicos, gatilhos ou botões padrão do controle (leitura HID compartilhada, zero eventos de mouse quando o touchpad não é tocado).
  - **Migração automática de `settings.json` (`Version: 1 → 2`)**: quem atualiza da `v1.0.0` ou `v1.1.0` tem essas duas pausas automáticas desligadas automaticamente preservando todas as demais preferências (sensibilidade, rolagem, *Iniciar com o Windows*, atalhos).
  - Todas as opções de pausa automática continuam disponíveis como **opcionais** na janela **Configurações...** (além da pausa manual por `Mute + clique` ou menu da bandeja).
  - Quando todas as pausas automáticas estão desligadas, o `AutoPauseMonitor` deixa de enumerar processos em segundo plano (0% de sobrecarga extra durante jogos).

### Adicionado

- **Diagnóstico e orientação de coexistência com a Steam**:
  - `SteamStatusInspector` e `SteamCoexistenceFormatter` exibem na janela **Diagnóstico...** se a Steam está fechada, aberta normalmente ou executando como **Administrador** (detectando bloqueio de cliques por UIPI sem exigir privilégios de administrador e sem polling quando o Diagnóstico está fechado).
  - Botão **"Como desativar o mouse da Steam..."** nas **Configurações...** com o passo a passo completo para desligar o *Layout da área de trabalho* da Steam sem afetar os controles dentro dos jogos.

## [1.1.0] — 2026-11-30

### Adicionado

- **Atalho para abrir/fechar o teclado virtual do Windows (`R1 + L1 + Quadrado + X`)**:
  - Decodificação com zero alocação dos botões `Quadrado`, `X`, `L1` e `R1` nos reports HID USB (`0x01`) e Bluetooth (`0x31`).
  - Detecção da combinação de 4 botões no `GestureEngine` com trava anti-repique (exige soltar todos os 4 botões antes de acionar novamente) e supressão automática enquanto o app estiver pausado (inclusive jogos em tela cheia ou Steam aberta).
  - Alternância (abrir e fechar) do **Teclado Virtual Touch** do Windows (`TabTip.exe` / `ITipInvocation`) na thread STA da interface, sem exigir privilégios de administrador e totalmente clicável pelo touchpad via `SendInput`.
  - Nova opção nas **Configurações** (`VirtualKeyboardShortcut`, ligada por padrão) para habilitar ou desabilitar o atalho na hora.

## [1.0.0] — 2026-11-30

Primeira versão estável do **DSTouchMouse** para Windows 10/11 (x64).

### Adicionado

- **Conexão DualSense e DualSense Edge (USB e Bluetooth)**:
  - Descoberta automática via HidSharp (`VID 0x054C`, `PID 0x0CE6` e `0x0DF2`) sem drivers adicionais e sempre em modo compartilhado.
  - Ativação opcional do modo completo no Bluetooth (feature report `0x05` → `0x31`) com validação de CRC-32 IEEE, retentativa automática e aviso claro de modo simples.
  - Leitura em thread dedicada com `Read` bloqueante (`ReadTimeout = 1000 ms`), zero alocação por report e uso de CPU perto de 0% com o touchpad parado.
  - Reconexão automática por `DeviceList.Changed`, ao desligar/religar o controle, ao retornar da suspensão e na troca USB ↔ Bluetooth com o app aberto.
  - Detecção de HidHide e de uso exclusivo (ex.: DS4Windows em modo exclusivo) com mensagens orientativas e retentativa a cada 5 s.
  - Suporte a múltiplos controles conectados (seleção determinística com exibição da contagem no Diagnóstico).
- **Motor de gestos do touchpad (`DSTouchMouse.Core`)**:
  - Movimento com 1 dedo, sensibilidade (`0,2` a `3,0`), acumulador de subpixel, filtro de tremor (`< 2` unidades) e aceleração opcional.
  - Toque rápido com 1 dedo (clique esquerdo) e com 2 dedos (clique direito), sem duplicar cliques ao usar o clique físico.
  - Arrastar com toque sem clique físico (`TapDrag`) e duplo clique natural.
  - Clique físico com zona esquerda/direita configurável (`RightClickZone`) e arrasto segurando o botão.
  - Rolagem vertical e horizontal com 2 dedos, velocidade configurável e opção de inversão.
  - Atalho liga/desliga no controle (`Mute + clique` padrão, `PS + clique` ou desligado), funcionando inclusive em pausa.
  - Garantia de nenhum botão preso após pausa, desconexão, suspensão ou encerramento (`Reset()`).
- **Injeção de mouse e bandeja do Windows (`DSTouchMouse.App`)**:
  - Injeção via Win32 `SendInput` (`LibraryImport`, structs x64, movimento relativo `MOUSEEVENTF_MOVE`).
  - Aplicativo exclusivo de bandeja com ícones distintos para ativo, pausado e desconectado, tooltip com conexão, bateria e motivo da pausa, instância única (`Mutex`), autostart via `HKCU` (sem administrador) e logs rotacionados (`1 MB × 3`).
  - **Pausas automáticas**: janela/jogo em tela cheia em primeiro plano (`SetWinEventHook` + `FullscreenClassifier`, incluindo janela sem borda e múltiplos monitores), lista `AlwaysPauseFor`, Steam aberta (padrão ligado), DS4Windows aberto (padrão desligado), sessão bloqueada e suspensão.
  - **Janela Configurações**: ajuste imediato salvo em `%APPDATA%\DSTouchMouse\settings.json` (com backup `.bak` se corrompido), incluindo os 3 interruptores de pausa e o botão **"Adicionar o jogo em primeiro plano agora"** (captura em 5 s).
  - **Janela Diagnóstico**: conexão, controles detectados, report ID, taxa de reports/s, CRCs inválidos, mapa `1920 × 1080` em escala dos toques, botões PS/Mute/Clique, bateria, motivos de pausa, versão do app e botão **"Gravar 10 s"** (`.dscap`) com leitor/reprodutor no Core.
- **Publicação**:
  - Workflow de Release no GitHub Actions gerando executável único self-contained `win-x64` (`DSTouchMouse.exe`) e checksum SHA-256 ao criar tags `v*`.
