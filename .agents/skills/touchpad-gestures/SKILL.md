---
name: touchpad-gestures
description: Especificação do motor puro de gestos do touchpad no DSTouchMouse.Core — movimento com sensibilidade/aceleração/subpixel/anti-tremor, toques de 1 e 2 dedos, TapDrag, clique físico por zona, rolagem vertical/horizontal, atalho liga/desliga, Reset() e critérios de aceitação.
---

# Touchpad Gesture Engine (`touchpad-gestures`)

O `GestureEngine` vive em `DSTouchMouse.Core` como um motor **puro, determinístico e sem alocação por frame**: recebe um `TouchFrame` (contendo o carimbo de tempo fornecido pelo chamador, sem acessar o relógio do sistema) e escreve ações (`GestureAction`) em um `Span<GestureAction>` reaproveitado.

## 1. Regras de Movimento (1 dedo)

- **Escala base**:
  `deltaPixels = deltaTouchpad * 0.45 * Sensitivity`
  - `Sensitivity`: padrão `1.0`, faixa válida `0.2` a `3.0`.
- **Aceleração opcional** (padrão desligada: `Acceleration = 0.0`):
  - Fator multiplicativo: `1 + Acceleration * min(velocidade / 800, 2)`
  - `velocidade` é medida em **unidades de touchpad por segundo** (`distância / dtSegundos`).
- **Acumulador de subpixel**:
  - Frações decimais de pixel são acumuladas entre frames; emite-se apenas a parte inteira (`Move(dx, dy)`) e o resto permanece no acumulador.
- **Filtro de tremor (jitter)**:
  - Ignorar deltas menores que **2 unidades** de touchpad (`dx*dx + dy*dy < 4`) em relação à posição de referência atual, mantendo a referência até que o deslocamento atinja `>= 2` unidades (elimina micro-tremores sem bloquear movimentos lentos contínuos).
- **Troca de dedo / novo toque**:
  - Quando um dedo acaba de encostar ou seu `TrackingId` muda, a referência de posição é imediatamente reiniciada para a coordenada atual (**nunca** gera salto de cursor).
  - O mesmo vale na transição entre 2 dedos e 1 dedo (mesmo que o dedo restante esteja no slot `Touch1`).

## 2. Toque Rápido (1 dedo — Tap-to-Click)

- Habilitado quando `TapToClick == true` (padrão `true`).
- Condições para gerar clique esquerdo:
  1. Um único dedo encosta e solta em **até 180 ms** (`<= 180 ms`).
  2. O deslocamento máximo em relação ao ponto inicial é **menor que 30 unidades** (`< 30`, ou `dist² < 900`).
  3. Nenhum clique físico do touchpad ocorreu enquanto o dedo esteve encostado.
  4. Nenhum atalho liga/desliga (`ToggleRequested`) ocorreu durante o contato.
- O clique (`ButtonDown(Left)` seguido imediatamente de `ButtonUp(Left)`) é emitido **ao soltar o dedo**, sem atraso de espera.

## 3. Toque com 2 Dedos (Clique Direito)

- Habilitado quando `TapToClick == true`.
- Condições para gerar clique direito (`ButtonDown(Right)` + `ButtonUp(Right)` ao soltar os dedos):
  1. Os dois dedos encostam com **até 100 ms** de diferença entre si (`<= 100 ms`).
  2. Ambos soltam dentro de **até 180 ms** (`<= 180 ms` desde o primeiro contato).
  3. Nenhum dos dois dedos se move **mais de 30 unidades** (`<= 30`) em relação ao seu ponto inicial.
  4. Nenhuma ação de rolagem, clique físico ou atalho liga/desliga foi emitida durante o contato.
- Caso qualquer condição falhe, o gesto de 2 dedos é tratado exclusivamente como **rolagem** (sem clique direito e sem clique esquerdo residual ao levantar o primeiro dedo).

## 4. Exclusão Mútua entre Clique Físico e Tap

- **Regra crítica**: um toque **NUNCA** gera clique (nem esquerdo, nem direito, nem ativa `TapDrag`) se o clique físico do touchpad foi apertado em qualquer momento enquanto o dedo estava encostado. O clique físico já emite o clique real; sem essa trava sairiam dois cliques.

## 5. Arrastar sem Clique Físico (`TapDrag`)

- Habilitado quando `TapDrag == true` (padrão `true`) e `TapToClick == true`.
- Quando um toque de 1 dedo gera um clique esquerdo por tap, abre-se uma janela de **250 ms** (`<= 250 ms`).
- Se um novo toque de 1 dedo iniciar dentro desses **250 ms**:
  - Se o dedo permanecer encostado por **mais de 180 ms** (`> 180 ms`) **OU** se mover **mais de 30 unidades** (`> 30`):
    - Emita `ButtonDown(Left)` e mova o cursor normalmente enquanto o dedo estiver encostado.
    - Emita `ButtonUp(Left)` ao soltar o dedo (sem gerar clique de tap extra).
  - Se esse segundo contato for solto como um toque rápido (`<= 180 ms` e `< 30` unidades):
    - Ele gera normalmente um segundo clique esquerdo (**duplo clique normal**).
- Se um segundo dedo encostar ou ocorrer clique físico enquanto o `TapDrag` está pendente, o candidato a `TapDrag` é cancelado.

## 6. Clique Físico do Touchpad

- Ao pressionar o clique físico do touchpad:
  - Se `RightClickZone == true` (padrão `true`) e a coordenada `X` do dedo ativo estiver na **metade direita** (`X >= 960`, de `0..1919`): botão **direito** (`Right`).
  - Caso contrário (metade esquerda `X < 960`, nenhum dedo detectado, ou `RightClickZone == false`): botão **esquerdo** (`Left`).
- Emite `ButtonDown` ao pressionar e `ButtonUp` do **mesmo botão** ao soltar, permitindo arrastar segurando o clique físico (mesmo se o dedo cruzar a linha central durante o arraste).

## 7. Rolagem com 2 Dedos (Vertical e Horizontal)

- Quando 2 dedos se movem juntos no touchpad:
  - Calcula-se o delta médio dos dois dedos (`avgDx`, `avgDy`).
  - Proporção: **120 unidades de roda (`WHEEL_DELTA`) a cada 60 unidades de touchpad × `ScrollSpeed`** (padrão `1.0`), com acumulador para cada eixo.
  - Convenção de sinal:
    - `ScrollInvert == false` (padrão): dedos para baixo (`dy > 0`) → `VerticalScroll` negativo (`-120`, rolar para baixo no Windows); dedos para a direita (`dx > 0`) → `HorizontalScroll` positivo (`+120`, rolar para a direita).
    - `ScrollInvert == true`: inverte o sinal de ambos os eixos.
  - Acumulação em passos discretos de `120` unidades de roda garante compatibilidade universal com apps Win32/modernos e evita rolagem acidental durante micro-movimentos de um toque de 2 dedos.
- **Durante a rolagem (2 dedos ativos), o cursor nunca se move.**

## 8. Atalho Liga/Desliga (`ToggleCombo`) e Pausa

- Valores possíveis de `ToggleCombo`:
  - `MuteClick` (padrão): segurar o botão **Mute** (microfone) e apertar o clique físico do touchpad.
  - `PsClick`: segurar o botão **PS** e apertar o clique físico do touchpad (documentar no `README.md` que com DS4Windows o botão PS pode abrir a Game Bar e com a Steam aberta pode abrir a Steam).
  - `Off`: atalho desabilitado.
- Ao disparar o atalho:
  - Emite apenas `ToggleRequested` e **nenhum** clique de mouse (mesmo se o modificador for solto antes do clique do touchpad).
  - Funciona **mesmo com `Paused == true`**.
- Com `Paused == true`:
  - Nenhuma ação além de `ToggleRequested` (e eventual liberação de botões que estavam pressionados ao entrar em pausa) é emitida.
- Ao sair da pausa (`Paused: true → false`):
  - Qualquer dedo que já estava encostado é **ignorado até ser levantado** (e um clique físico que já estava pressionado é ignorado até ser solto).

## 9. `Reset()` e Garantia de Nenhum Botão Preso

- `Reset(Span<GestureAction> output)` emite `ButtonUp` para todo botão atualmente pressionado (seja por clique físico ou por `TapDrag`) e zera todos os estados internos, temporizadores e acumuladores (incluindo `TapDrag` em andamento e janelas pendentes).
- A mesma garantia se aplica ao pausar e ao desconectar o controle.

## 10. Testes de Aceitação Obrigatórios

Cada regra abaixo deve ter teste unitário dedicado em `tests/DSTouchMouse.Core.Tests`:

1. **Movimento 1 dedo**: escala `0,45 × Sensitivity` (incluindo limites `0,2` e `3,0`), acumulador de subpixel e aceleração opcional (desligada vs ligada com teto `2x`).
2. **Filtro de tremor**: deltas `< 2` unidades ignorados; movimentos `>= 2` unidades aplicados.
3. **Troca de dedo / novo toque**: novo toque e mudança de `TrackingId` zeram referência sem salto de cursor (incluindo transição 2 dedos → 1 dedo).
4. **Toque rápido (1 dedo)**: `<= 180 ms` e `< 30` unidades gera clique esquerdo imediato ao soltar; `> 180 ms`, `>= 30` unidades ou `TapToClick = false` não gera clique.
5. **Toque com 2 dedos**: ambos encostando com `<= 100 ms` de diferença, soltando em `<= 180 ms` e nenhum movendo `> 30` unidades gera clique direito; 2 dedos com movimento ou intervalo `> 100 ms` ou duração `> 180 ms` não gera clique direito.
6. **Clique físico não gera clique extra**: toque seguido de clique físico e soltura do dedo emite apenas o clique físico, nunca um segundo clique por tap.
7. **TapDrag**: segundo contato dentro de `250 ms` após tap que fica `> 180 ms` ou move `> 30` unidades emite `ButtonDown(Left)`, move o cursor e emite `ButtonUp(Left)` ao soltar; respeita `TapDrag = false` e expira após `250 ms`.
8. **Duplo clique**: segundo contato rápido dentro de `250 ms` (`<= 180 ms` e `< 30` unidades) emite segundo clique esquerdo normal.
9. **Clique físico por zona**: metade esquerda (`X < 960`) gera botão esquerdo; metade direita (`X >= 960`) gera botão direito com `RightClickZone = true` e esquerdo com `RightClickZone = false`; arrastar segurando o clique mantém o mesmo botão até soltar.
10. **Rolagem com 2 dedos**: 120 unidades de roda a cada 60 unidades de touchpad × `ScrollSpeed`, vertical e horizontal, acumulador, `ScrollInvert` (`false` e `true`), sem mover o cursor durante a rolagem.
11. **Os 3 valores de `ToggleCombo`**: `MuteClick`, `PsClick` e `Off` — emite `ToggleRequested` sem clique de mouse, funciona em pausa, e em pausa nada além disso é emitido.
12. **Sair da pausa com dedo encostado**: dedo já encostado ao desativar pausa é ignorado até levantar, voltando a funcionar no próximo toque.
13. **Zero alocação por frame**: `GC.GetAllocatedBytesForCurrentThread()` antes e depois de **10.000 frames** processados = **0 bytes**.
14. **Nenhum botão fica preso**: após `Reset()`, simulação de desconexão e entrada em pausa (tanto com clique físico segurado quanto durante `TapDrag`), todo botão segurado recebe exatamente um `ButtonUp` e nenhum botão permanece pressionado.
