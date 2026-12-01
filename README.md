# DSTouchMouse

Aplicativo leve de bandeja (system tray) para **Windows 10 e Windows 11 (x64)** que transforma exclusivamente o **touchpad** do controle de PS5 (**DualSense** e **DualSense Edge**), conectado por **Bluetooth ou USB**, em mouse — **sem instalar driver**, **sem depender da Steam** e **sem pedir privilégios de administrador**.

O controle continua funcionando normalmente nos seus jogos (Steam, jogos com suporte nativo ao DualSense e DS4Windows). **Botões, analógicos e gatilhos NÃO viram mouse.**

---

## O que o DSTouchMouse faz (e o que NÃO faz)

### O que faz

- Lê diretamente o touchpad do **DualSense** e **DualSense Edge** via HID compartilhado (USB e Bluetooth).
- Transforma o touchpad em mouse completo **100% do tempo** — inclusive com jogos abertos e com a Steam aberta — sem interferir nos analógicos, gatilhos ou botões padrão do controle.
- Oferece **pausa automática opcional** nas Configurações (jogos em tela cheia, Steam, DS4Windows ou lista personalizada de executáveis) e pausa manual rápida no controle (`Mute + clique`).
- Fica silencioso na bandeja do sistema com uso de CPU perto de **0%** quando o touchpad está parado.

### O que NÃO faz

- Não remapeia analógicos, gatilhos ou botões do controle como mouse/teclado.
- Não faz macros, perfis por jogo, vibração, gatilhos adaptativos ou controle de LED.
- Não instala drivers de kernel, drivers virtuais (ViGEm) nem oculta o controle.
- Não pede execução como Administrador.

---

## Download e Instalação

1. Acesse a página de **[Releases](https://github.com/JowFiu/JowFiu.github.io/releases)** do repositório e baixe o arquivo **`DSTouchMouse.exe`** da versão mais recente (ex.: `v1.3.1`).
   - O executável é **único e self-contained** (`win-x64`): você não precisa instalar o .NET nem nenhum driver.
   - Opcionalmente, verifique a integridade usando o arquivo `DSTouchMouse.exe.sha256` publicado junto ao Release.
2. Coloque `DSTouchMouse.exe` em uma pasta fixa de sua preferência (por exemplo, `C:\Apps\DSTouchMouse\`).
3. Execute `DSTouchMouse.exe`. O aplicativo não abre janela principal — ele aparece diretamente como um **ícone na bandeja do sistema** (ao lado do relógio):
   - **Verde**: controle conectado e touchpad ativo.
   - **Âmbar**: controle conectado, touchpad pausado (passe o mouse sobre o ícone para ver o motivo).
   - **Cinza**: controle desconectado ou aguardando atenção (ex.: HidHide ou modo exclusivo).

### Aviso do Windows SmartScreen e Antivírus

Por ser um projeto open-source distribuído como executável independente **sem certificado pago de assinatura digital**, o Windows pode exibir a tela azul do **SmartScreen** (*"O Windows protegeu o computador"*) na primeira execução:

1. Clique em **"Mais informações"**.
2. Clique em **"Executar assim mesmo"**.

Alguns antivírus também podem exibir um alerta preventivo (falso positivo) por o `.exe` empacotar o runtime do .NET em arquivo único. Se preferir, você pode inspecionar todo o código-fonte deste repositório e compilar o executável localmente com `dotnet publish`.

---

## Gestos do Touchpad

| Gesto | Ação no mouse |
| --- | --- |
| **Arrastar com 1 dedo** | Move o cursor (com acumulador de subpixel e filtro de tremor). |
| **Toque rápido com 1 dedo** (até 180 ms) | Clique esquerdo imediato ao soltar o dedo. |
| **Toque rápido com 2 dedos** | Clique direito. |
| **Arrastar com toque (`TapDrag`)** | Dê um toque rápido e, em até 250 ms, encoste o dedo novamente segurando (> 180 ms) ou deslizando (> 30 unidades) para arrastar janelas/arquivos sem apertar o clique físico; solte o dedo para largar. |
| **Duplo clique** | Dois toques rápidos seguidos em até 250 ms. |
| **Clique físico (metade esquerda)** | Botão esquerdo (segure para arrastar). |
| **Clique físico (metade direita)** | Botão direito (quando *Zona de clique direito* estiver ligada; segure para arrastar). |
| **Arrastar com 2 dedos juntos** | Rolagem vertical e horizontal (o cursor não se move durante a rolagem). |
| **Segurar Mute (microfone) + clique físico do touchpad** | **Pausa / reativa** o touchpad sem gerar clique de mouse e sem abrir nenhum programa. |
| **R1 + L1 + Quadrado + X** | **Abre / fecha** o Teclado Virtual Touch do Windows (solte todos os 4 botões antes de acionar novamente; ignorado enquanto o app estiver pausado). |
| **Botão PS (toque rápido ≤ 0,45 s)** | **Em jogos fora da Steam**: minimiza o jogo (com fallback automático `Win+D` para tela cheia exclusiva). **Em jogos da Steam**: nunca minimiza, preservando o **menu lateral da Steam** (ou enviando `Shift+Tab` no modo opcional). Segurar por ~10 s para desligar o controle nunca dispara. |

> **Dica**: apertar o clique físico do touchpad nunca dispara um clique extra por toque ao soltar o dedo. O atalho do teclado virtual usa o **Teclado Virtual Touch** moderno do Windows (`TabTip`) justamente para permitir clicar nas teclas usando o touchpad sem precisar executar como Administrador.

---

## Configurações

Clique com o botão direito no ícone da bandeja e escolha **Configurações...** (ou dê duplo clique no ícone). Todas as opções são aplicadas na hora e salvas automaticamente em `%APPDATA%\DSTouchMouse\settings.json`:

- **Cursor e rolagem**:
  - **Sensibilidade** (`0,20` a `3,00`, padrão `1,00`).
  - **Aceleração** (`0,00` desligada até `2,00`).
  - **Velocidade da rolagem** (`0,20` a `3,00`, padrão `1,00`) e **Inverter direção da rolagem**.
- **Toques e cliques**:
  - **Toque rápido para clicar** (padrão ligado).
  - **Arrastar com toque (`TapDrag`)** (padrão ligado).
  - **Zona de clique direito** na metade direita do touchpad (padrão ligado).
- **Atalhos no controle**:
  - **Pausar/reativar**: **Mute + clique do touchpad** (padrão recomendado), **PS + clique** ou **Nenhum**.
  - **Teclado virtual**: **Atalho R1 + L1 + Quadrado + X para abrir/fechar teclado virtual** (padrão ligado).
  - **Botão PS (toque rápido em jogos)**:
    - **Minimizar jogos fora da Steam; na Steam deixar o menu lateral nativo** *(padrão)* — minimiza jogos fora da Steam (Epic, Game Pass, emuladores, etc.) e deixa a Steam abrir seu menu lateral nativo sem duplo disparo.
    - **Minimizar jogos fora da Steam; na Steam enviar Shift+Tab para abrir o painel** — útil se algum jogo da Steam não abrir o menu lateral nativamente ao apertar PS.
    - **Desativado** — não interfere no botão PS.
- **Pausa automática (opcional — desligada por padrão)**:
  - **Pausar em jogos/apps em tela cheia em primeiro plano** (padrão desligado — quando ligado, detecta tela cheia exclusiva, janela sem borda e múltiplos monitores, ignorando área de trabalho, Explorer e o próprio app).
  - **Pausar enquanto a Steam estiver aberta** (padrão desligado).
  - **Pausar enquanto o DS4Windows estiver aberto** (padrão desligado).
  - **Lista de executáveis (`AlwaysPauseFor`)**: adicione manualmente (ex.: `EldenRing.exe`) ou clique em **"Adicionar o jogo em primeiro plano agora"** e alterne para a janela do jogo — o `.exe` ativo é capturado automaticamente após **5 segundos**.
- **Bluetooth e sistema**:
  - **Ativar modo completo no Bluetooth (`0x05 → 0x31`)** (padrão ligado).
  - **Iniciar com o Windows** (padrão ligado; via `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, sem administrador — atualiza automaticamente o caminho do executável se você mover ou atualizar o `DSTouchMouse.exe` e reabilita entradas desativadas em `StartupApproved\Run`).

---

## Usando com Steam (e Steam Big Picture / Launchers de Jogos)

Por padrão, o DSTouchMouse **mantém o touchpad ativo 100% do tempo** — na área de trabalho, na Steam, no **Steam Big Picture**, em **launchers de jogos** (como o botão **"Play"** do Skyrim) e dentro dos jogos — sem interferir nos analógicos, gatilhos ou botões padrão do controle.

### Configuração recomendada na Steam (sem conflitos)

Se o controle ficar estranho ou o mouse duplicar/não clicar quando a Steam abre, desligue apenas o modo mouse da Steam fora dos jogos:

1. Abra a **Steam** com o controle conectado e vá em **Steam → Configurações → Controle**.
2. Role até a seção **Layouts de controle fora de jogos**.
3. Em **Layout da área de trabalho**, clique em **Editar → ícone de engrenagem (⚙) → Desativar Entrada Steam → Confirmar**.
4. *(Opcional)* Faça o mesmo em **Layout de atalhos do botão guia** para evitar atalhos acidentais.
5. Mantenha **Suporte a controles de PlayStation** (na mesma tela) em **Ativado em jogos sem suporte** (ou **Ativado**) para o controle continuar funcionando normalmente no Big Picture e em todos os jogos.
6. Garanta que a Steam **não** esteja marcada como **"Executar como administrador"** (clique direito no atalho da Steam → *Propriedades → Compatibilidade*), pois o Windows (UIPI) bloqueia cliques do touchpad sobre janelas de Administrador. O **Diagnóstico** do DSTouchMouse detecta e avisa automaticamente caso a Steam esteja rodando como Administrador.

### Menu lateral da Steam pelo botão PS (fechar e trocar de jogo só pelo controle)

Para abrir o **menu lateral de opções da Steam** (onde você pode clicar em *Sair do jogo* e abrir outro jogo usando apenas o DualSense) sempre que apertar o **botão PS** em jogos da Steam:

1. No **Windows**: vá em **Configurações → Jogos → Game Bar** e desative **"Abrir a Game Bar usando este botão em um controle"** (evita o Windows roubar o botão PS da Steam).
2. Na **Steam**:
   - Em **Configurações → Controle**, mantenha **O botão Guia coloca o Steam em foco** e **Suporte a controles de PlayStation** ativados.
   - Em **Configurações → Em jogo**, ative **Ativar o Painel Steam em jogos** e **Usar o Painel do modo Big Picture ao usar um controle**.
3. No **DSTouchMouse**, o padrão já é **"Minimizar jogos fora da Steam; na Steam deixar o menu lateral nativo"**. Se em algum jogo específico da Steam o botão PS não abrir o painel sozinho, troque para **"na Steam enviar Shift+Tab para abrir o painel"** nas Configurações do DSTouchMouse.

> Caso prefira que o DSTouchMouse pause automaticamente enquanto a Steam estiver aberta, basta marcar **"Pausar enquanto a Steam estiver aberta"** nas Configurações.

---

## Usando com DS4Windows e HidHide

O DSTouchMouse foi projetado para conviver com **DS4Windows** e **HidHide** sem conflitos:

1. **HidHide**: se você usa HidHide para ocultar o controle físico DualSense, abra o *HidHide Configuration Client*, vá na aba **Applications** e adicione o **`DSTouchMouse.exe`**. Sem isso, o DSTouchMouse mostrará na bandeja: *"Controle oculto pelo HidHide: adicione DSTouchMouse.exe na lista de aplicativos do HidHide"*.
2. **DS4Windows — touchpad**: no perfil usado pelo seu DualSense no DS4Windows, na aba **Touchpad**, altere o modo de saída do touchpad para **Passthrough** ou **Disabled** (desligue o mouse pelo touchpad no DS4Windows) para não duplicar movimentos/cliques.
3. **DS4Windows — não use modo exclusivo**: mantenha o acesso compartilhado (desative opções de modo exclusivo / *Hide DS4 Controller* legado; use o HidHide com `DSTouchMouse.exe` liberado se precisar evitar entrada dupla nos jogos). Caso outro programa abra o controle em modo exclusivo, o DSTouchMouse exibirá aviso e tentará reconectar a cada 5 s.
4. **Por que o atalho padrão é `Mute + clique` e não usa o botão `PS`**: com o DS4Windows aberto, o botão **PS** costuma acionar o botão Guide do Xbox e abrir a **Xbox Game Bar**; com a Steam aberta, o botão **PS** pode trazer a janela da **Steam** ou o modo Big Picture para a frente. O botão **Mute** (microfone) evita esse conflito.

---

## Limitações Conhecidas

### Bluetooth e jogos que usam DirectInput genérico

Por padrão, quando o DualSense conecta via Bluetooth no Windows, ele inicia no **modo simples (`0x01`)**, que **não envia dados do touchpad**. Para ler o touchpad, o DSTouchMouse lê o feature report `0x05`, ativando o **modo completo (`0x31`)** — exatamente o mesmo procedimento feito por Steam, DS4Windows e jogos com suporte nativo ao DualSense.

- **Consequência**: enquanto o controle permanecer nesse modo no Bluetooth, jogos ou aplicativos antigos que leem o controle apenas como **DirectInput genérico** deixam de enxergá-lo no Bluetooth.
- **Como resolver**:
  1. Para usar um jogo antigo DirectInput no Bluetooth: desligue e ligue o controle novamente (segure **PS** por ~10 s para desligar; ele volta em modo simples ao reconectar) **e** desmarque **"Ativar modo completo no Bluetooth"** nas Configurações do DSTouchMouse (ou conecte o controle por **USB**, que já oferece o touchpad no report padrão `0x01`).
  2. Steam, DS4Windows e jogos modernos com suporte nativo ao DualSense continuam funcionando normalmente no modo completo.

### Janelas executadas como Administrador (UIPI)

O DSTouchMouse **não pede nem exige privilégios de administrador**. Por segurança do Windows (**UIPI** — *User Interface Privilege Isolation*), eventos de mouse enviados por aplicativos comuns são bloqueados quando o cursor está sobre janelas elevadas como Administrador (ex.: prompts UAC, Gerenciador de Tarefas elevado ou instaladores elevados). Nesses momentos, use o mouse físico ou touchpad do notebook.

### "Aumentar precisão do ponteiro" do Windows

Como o DSTouchMouse envia movimentos relativos via `SendInput` (`MOUSEEVENTF_MOVE`), a opção nativa do Windows **"Aumentar precisão do ponteiro"** (*Configurações do Mouse → Opções do ponteiro*) também aplica a curva de aceleração do Windows sobre o touchpad. Se quiser resposta totalmente linear, desative essa opção no Windows ou ajuste a sensibilidade nas Configurações do DSTouchMouse.

---

## Diagnóstico e Relato de Problemas

Clique com o botão direito no ícone da bandeja e abra **Diagnóstico...** para ver em tempo real: conexão, quantidade de controles detectados, Report ID (`0x01` / `0x31`), taxa de reports/s, contador de CRCs inválidos, mapa `1920 × 1080` dos toques, botões PS/Mute/Clique, bateria, motivos de pausa e versão do app.

Se encontrar qualquer comportamento inesperado:

1. Clique em **"Gravar 10 s"** no Diagnóstico enquanto reproduz o problema.
2. O arquivo bruto `.dscap` será salvo em `%LOCALAPPDATA%\DSTouchMouse\captures`.
3. Abra uma issue anexando esse arquivo `.dscap` e o log mais recente de `%LOCALAPPDATA%\DSTouchMouse\logs` (menu da bandeja → **Abrir pasta de logs**).

---

## Como Desinstalar

O DSTouchMouse não cria serviços nem drivers no Windows. Para remover completamente:

1. No menu da bandeja, desmarque **"Iniciar com o Windows"** (remove a entrada em `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`).
2. Clique em **"Sair"** no menu da bandeja.
3. Apague o arquivo **`DSTouchMouse.exe`**.
4. Apague as pastas de configurações, logs e capturas:
   - `%APPDATA%\DSTouchMouse`
   - `%LOCALAPPDATA%\DSTouchMouse`

---

## Compilando a partir do Código-Fonte

Pré-requisito: **.NET 10 SDK** (`10.0.100` ou superior na linha `10.0.x`).

```bash
# Restaurar e compilar em Release (sem warnings)
dotnet restore DSTouchMouse.slnx
dotnet build DSTouchMouse.slnx -c Release --no-restore

# Rodar testes do Core (Linux ou Windows)
dotnet test tests/DSTouchMouse.Core.Tests/DSTouchMouse.Core.Tests.csproj -c Release --no-build

# No Windows, rodar toda a suíte (Core + App)
dotnet test DSTouchMouse.slnx -c Release --no-build

# No Windows, publicar executável único self-contained (win-x64)
dotnet publish src/DSTouchMouse.App/DSTouchMouse.App.csproj -c Release -p:PublishProfile=win-x64
```

---

## Créditos e Licenças

- **[HidSharp](https://www.zer7.com/software/hidsharp)** (Apache-2.0) — comunicação HID compartilhada no Windows.
- **[SDL](https://www.libsdl.org/)** (zlib) — referência permissiva de dispositivos e protocolo HID.
- **Protocolo HID DualSense / DualSense Edge**: implementado de forma independente com base na documentação pública do protocolo HID e do driver Linux **`hid-playstation`** (consultado apenas para compreensão de offsets e CRC-32, **sem cópia de código GPL**).