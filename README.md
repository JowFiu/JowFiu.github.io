# DSTouchMouse

Aplicativo de bandeja para **Windows 10/11** que transforma exclusivamente o **touchpad** do controle de PS5 (**DualSense** e **DualSense Edge**), via **Bluetooth ou USB**, em mouse — **sem instalar driver** e **sem depender da Steam**.

O controle continua funcionando normalmente nos jogos (Steam, jogos com suporte nativo ao DualSense e DS4Windows). **Botões, analógicos e gatilhos NÃO viram mouse.**

> **Status atual (Fundação / Core)**: esta entrega contém a arquitetura do repositório, as especificações permanentes (`AGENTS.md` e `.agents/skills/`), o CI no GitHub Actions (Windows e Linux), o parser do protocolo HID (`DualSenseReportParser`), o motor de gestos sem alocação (`GestureEngine`), as configurações versionadas (`Settings` / `SettingsStore`), as regras de pausa (`PauseEvaluator`) e a suíte de testes unitários do Core. A interface na bandeja, a leitura real via HidSharp e a injeção de mouse via `SendInput` ainda não foram implementadas.

---

## O que o projeto faz (e o que NÃO faz)

### Escopo

- Movimento de cursor com 1 dedo (sensibilidade configurável, acumulador de subpixel, filtro de tremor e aceleração opcional).
- Toque rápido de 1 dedo (clique esquerdo) e de 2 dedos (clique direito).
- Arrastar sem clique físico (`TapDrag`) e duplo clique natural.
- Clique físico do touchpad com zona direita opcional (`RightClickZone`) e arrasto segurando o botão.
- Rolagem vertical e horizontal com 2 dedos.
- Atalho liga/desliga no próprio controle (`Mute + clique` por padrão).
- Pausa automática em tela cheia, bloqueio de sessão, suspensão, Steam aberta ou processos definidos pelo usuário.
- Operação leve em segundo plano, sem privilégios de administrador.

### Fora de escopo

- Transformar botões, analógicos ou gatilhos em mouse/teclado.
- Macros, vibração, gatilhos adaptativos ou controle de LED.
- Drivers de kernel, ViGEm ou ocultação de dispositivos.

---

## Coexistência com Jogos e Limitações Conhecidas

- **Modo completo no Bluetooth (`ActivateFullBluetoothMode`, padrão `true`)**: no Bluetooth, o DualSense inicia em modo simples (`0x01`), que não envia dados do touchpad. Ao ler o feature report `0x05`, o controle passa a enviar reports completos `0x31` (78 bytes) até ser desligado ou reconectado. Enquanto estiver nesse modo no Bluetooth, aplicativos antigos que leem o controle apenas como **DirectInput genérico** deixam de enxergá-lo. **Steam**, **jogos com suporte nativo** e **DS4Windows** fazem exatamente a mesma troca e continuam funcionando normalmente.
- **Steam (`PauseWhenSteamRunning`, padrão `true`)**: quando a Steam está aberta, ela própria costuma mapear o touchpad do DualSense como mouse, o que faria o cursor se mover em dobro. Se você costuma deixar a Steam aberta o dia inteiro mas não usa o touchpad pela Steam, basta desligar `PauseWhenSteamRunning` nas configurações.
- **DS4Windows (`PauseWhenDs4WindowsRunning`, padrão `false`)**: para usar o DSTouchMouse junto com o DS4Windows, desative o controle de mouse pelo touchpad no perfil do DS4Windows e não use modo exclusivo no DS4Windows.
- **HidHide**: se você usa HidHide para ocultar o controle físico, adicione `DSTouchMouse.exe` à lista de aplicativos autorizados no HidHide.
- **Atalho liga/desliga (`ToggleCombo`)**:
  - `MuteClick` (padrão): segurar o botão **Mute** (microfone) e apertar o clique físico do touchpad.
  - `PsClick`: segurar **PS** + clique físico do touchpad. **Aviso**: com o DS4Windows aberto, o botão PS pode abrir a Xbox Game Bar; com a Steam aberta, pode abrir a janela da Steam.
  - `Off`: desabilita o atalho no controle.
- **Janelas executadas como Administrador (UIPI)**: o DSTouchMouse não pede privilégios de administrador. Por isolamento de privilégios do Windows (UIPI), eventos de mouse enviados sem elevação não clicam em janelas elevadas como Administrador (por exemplo, prompts UAC ou Gerenciador de Tarefas elevado).
- **"Aumentar precisão do ponteiro" do Windows**: como os movimentos do cursor são enviados como deslocamentos relativos (`SendInput` com `MOUSEEVENTF_MOVE`), a opção *"Aumentar precisão do ponteiro"* nas configurações do mouse do Windows também aplica aceleração adicional sobre o movimento do touchpad.

---

## Estrutura do Repositório

```text
DSTouchMouse.slnx
├── AGENTS.md                          # Regras permanentes do projeto
├── Directory.Build.props              # Nullable, TreatWarningsAsErrors, LangVersion latest, EnableWindowsTargeting
├── global.json                        # Fixa SDK .NET 10.0.100 (rollForward: latestFeature)
├── .agents/skills/                    # Especificações detalhadas por domínio
│   ├── dualsense-hid/                 # Protocolo HID USB/BT, CRC-32 e vetores de teste (reference.md)
│   ├── touchpad-gestures/             # Regras e testes de aceitação do GestureEngine
│   ├── windows-mouse-input/           # SendInput x64 via LibraryImport e limitações do Windows
│   └── windows-tray-app/              # Bandeja WinForms, Mutex, HKCU Run, regras de pausa e publish win-x64
├── .github/workflows/ci.yml           # CI no Windows (build + Core/App tests) e Linux (cross-build + Core tests)
├── src/
│   ├── DSTouchMouse.Core/             # net10.0 — protocolo, gestos, pausa e configurações (sem API Windows)
│   └── DSTouchMouse.App/              # net10.0-windows — WinForms, HidSharp 2.6.4 (fundação sem UI ainda)
└── tests/
    ├── DSTouchMouse.Core.Tests/       # xUnit (roda em Linux e Windows)
    └── DSTouchMouse.App.Tests/        # xUnit net10.0-windows (roda no CI Windows)
```

---

## Como Compilar e Testar

Pré-requisito: **.NET 10 SDK** (`10.0.100` ou mais recente na linha `10.0.x`).

```bash
# Restaurar e compilar toda a solução em Release (sem warnings)
dotnet restore DSTouchMouse.slnx
dotnet build DSTouchMouse.slnx -c Release --no-restore

# Rodar os testes do Core (Linux ou Windows)
dotnet test tests/DSTouchMouse.Core.Tests/DSTouchMouse.Core.Tests.csproj -c Release --no-build

# No Windows, rodar toda a suíte (Core + App)
dotnet test DSTouchMouse.slnx -c Release --no-build
```

---

## Créditos e Licenças

- **[HidSharp](https://www.zer7.com/software/hidsharp)** (Apache-2.0) — biblioteca HID usada no aplicativo Windows.
- **[SDL](https://www.libsdl.org/)** (zlib) — referência permissiva de protocolo HID quando aplicável.
- Referências de estudo de protocolo: documentação pública do DualSense, `hid-playstation` (GPL-2.0) e `DS4Windows` (GPL-3.0) consultados **apenas para leitura do formato HID**, sem cópia de código.