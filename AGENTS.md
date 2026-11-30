# AGENTS.md — Regras Permanentes do Projeto DSTouchMouse

Este documento define as diretrizes permanentes de arquitetura, código, licenças e fluxo de trabalho para o **DSTouchMouse**. Ele se aplica a esta e a todas as próximas tarefas no repositório.

## 1. Objetivo e Escopo

O **DSTouchMouse** é um aplicativo de bandeja (system tray) para Windows 10/11 que transforma exclusivamente o **touchpad** do controle de PS5 (**DualSense** e **DualSense Edge**), conectado por **Bluetooth ou USB**, em mouse — sem instalar driver e sem depender da Steam.

O controle deve continuar funcionando normalmente em jogos (Steam, jogos com suporte nativo ao DualSense e DS4Windows).

### O que NÃO entra no escopo

- Remapeamento de analógicos, gatilhos ou botões como mouse/teclado.
- Macros, perfis por jogo ou emulação de controle.
- Controle de vibração (rumble/haptics), gatilhos adaptativos ou LED/lightbar.
- Drivers de kernel, drivers virtuais ou **ViGEm** (nem ocultação via HidHide).
- Execução exigindo privilégios de administrador.

## 2. Stack e Estrutura da Solução

- **Linguagem e Runtime**: C# 14, **.NET 10 (LTS)**.
- **Solução**: `DSTouchMouse.slnx` contendo 4 projetos:
  - `src/DSTouchMouse.Core` (`net10.0`): biblioteca pura sem nenhuma API do Windows (parser do protocolo HID, motor de gestos, regras de pausa, configurações).
  - `src/DSTouchMouse.App` (`net10.0-windows`, WinForms): ícone de bandeja, comunicação HID via HidSharp, injeção de mouse via `SendInput`, detecção de janelas/sessão/energia.
  - `tests/DSTouchMouse.Core.Tests` (`net10.0`, xUnit): testes unitários do Core; executam no Linux e no Windows.
  - `tests/DSTouchMouse.App.Tests` (`net10.0-windows`, xUnit): testes específicos do App Windows; executam somente no CI Windows.

### Configuração global de build (`Directory.Build.props`)

- `<Nullable>enable</Nullable>`
- `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`
- `<LangVersion>latest</LangVersion>`
- `<EnableWindowsTargeting>true</EnableWindowsTargeting>` (permite compilar o App no contêiner Linux).

### Pacotes NuGet permitidos

Somente os pacotes abaixo são permitidos:

- `HidSharp` versão exata `2.6.4`
- `System.IO.Hashing`
- `xUnit` (`xunit`, `xunit.runner.visualstudio`) e `Microsoft.NET.Test.Sdk`

**Regra estrita**: não adicione nenhum outro pacote NuGet. Se sentir necessidade de outro pacote, não o adicione — registre a justificativa na seção **"Decisões"** do PR.

## 3. Regras de Código e Arquitetura

- **Idioma**:
  - Identificadores de código (classes, métodos, propriedades, namespaces, variáveis) em **inglês**.
  - Textos da interface, mensagens de status, logs e `README.md` em **português do Brasil (pt-BR)**.
- **Leitura HID e desempenho**:
  - Leitura do controle em **thread dedicada** com `Read` bloqueante (nunca usar `Thread.Sleep` em loop de leitura e nunca usar timer rápido).
  - Uso de CPU com o touchpad parado deve ficar **perto de 0%**.
  - **Zero alocação por report** no caminho quente (buffers reaproveitados, `readonly struct`, `Span<byte>` / `ReadOnlySpan<byte>`).
- **Coexistência não invasiva**:
  - Nunca abrir o dispositivo HID em modo exclusivo.
  - Nunca enviar output reports (LED, vibração, gatilhos adaptativos).
  - Nunca ocultar ou interceptar o dispositivo.
- **Segurança de estado do mouse**:
  - Ao pausar, desconectar o controle ou encerrar o app, **soltar imediatamente todo botão de mouse pressionado** (`ButtonUp`) para nunca deixar botão preso.
- **Persistência e logs**:
  - Configurações em `%APPDATA%\DSTouchMouse\settings.json`.
  - Logs em `%LOCALAPPDATA%\DSTouchMouse\logs` com rotação de **1 MB x 3 arquivos**. Nunca gerar log por report HID.
- **Resiliência e privilégios**:
  - Exceções não tratadas devem ser registradas em log e disparar reconexão; o app nunca pode morrer em silêncio.
  - Não exigir privilégios de administrador.

## 4. Ambiente de Desenvolvimento (Contêiner Linux)

1. Rode `dotnet --list-sdks` e verifique se existe um SDK `10.0.x`.
2. Se não houver um SDK `10.0.x`, instale via script oficial:
   ```bash
   curl -sSL https://dot.net/v1/dotnet-install.sh | bash /dev/stdin --channel 10.0
   export PATH="$HOME/.dotnet:$PATH"
   ```
3. Se a instalação do SDK ou o `dotnet restore` falharem **2 vezes** (por exemplo, ambiente sem acesso à internet), não insista: escreva o código e os testes normalmente, confie no CI do GitHub Actions para compilar e testar, e registre isso claramente no PR.
4. Nunca afirme que algo funciona no controle físico ou no Windows se você rodou apenas em Linux; tudo que depende de hardware/Windows deve constar no checklist manual do PR.

## 5. Licenças e Referências

- É permitido **ler** o driver Linux `hid-playstation` (**GPL-2.0**) e o `DS4Windows` (**GPL-3.0**) apenas para compreender o protocolo HID do DualSense, mas é **proibido copiar código** desses projetos.
- Código de **SDL** (**zlib**) e **HidSharp** (**Apache-2.0**) pode ser adaptado, desde que com o devido crédito registrado no `README.md`.

## 6. Fluxo de Trabalho

- Crie uma branch `feat/<nome>` por tarefa a partir da branch padrão (`main`).
- Faça commits pequenos, focados e descritivos.
- Antes de abrir o PR:
  - `dotnet build -c Release` sem warnings (com `TreatWarningsAsErrors=true`).
  - `dotnet test tests/DSTouchMouse.Core.Tests/DSTouchMouse.Core.Tests.csproj -c Release` verde no contêiner (ou, caso o ambiente local falhe conforme seção 4, garantir CI verde no PR).
- Todo PR deve conter:
  1. **Resumo técnico** do que foi implementado.
  2. **O que os testes validaram** (listando os cenários automatizados executados).
  3. **Decisões** (toda escolha de design, trade-off ou resolução de ambiguidade).
  4. **Checklist manual** (itens para validação no Windows 10/11 com o controle DualSense / DualSense Edge físico).

## 7. Skills deste Projeto

Antes de trabalhar em qualquer área abaixo, consulte a skill correspondente em `.agents/skills/`:

| Skill | Caminho | Escopo |
| --- | --- | --- |
| `dualsense-hid` | [`.agents/skills/dualsense-hid/SKILL.md`](.agents/skills/dualsense-hid/SKILL.md) | Descoberta HID, modo completo Bluetooth (`0x05` → `0x31`), offsets de payload, decodificação de toques/bateria, CRC-32 IEEE, coexistência com HidHide/DS4Windows e vetores de teste ([`reference.md`](.agents/skills/dualsense-hid/reference.md)). |
| `touchpad-gestures` | [`.agents/skills/touchpad-gestures/SKILL.md`](.agents/skills/touchpad-gestures/SKILL.md) | Motor puro de gestos no Core: movimento com sensibilidade/aceleração/subpixel/anti-tremor, tap 1 e 2 dedos, TapDrag, clique físico por zona, rolagem vertical/horizontal, atalho liga/desliga, `Reset()` e critérios de aceitação. |
| `windows-mouse-input` | [`.agents/skills/windows-mouse-input/SKILL.md`](.agents/skills/windows-mouse-input/SKILL.md) | Injeção de mouse no Windows via `SendInput` com `LibraryImport`, structs x64, proibições (`SetCursorPos`) e limitações documentadas (UIPI e aceleração do ponteiro do Windows). |
| `windows-tray-app` | [`.agents/skills/windows-tray-app/SKILL.md`](.agents/skills/windows-tray-app/SKILL.md) | App WinForms só na bandeja, instância única (`Mutex`), autostart via `HKCU`, configurações versionadas com backup `.bak`, regras de pausa por eventos, reconexão e publicação single-file `win-x64`. |
