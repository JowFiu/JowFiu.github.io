---
name: windows-mouse-input
description: Especificação da injeção de eventos de mouse no Windows via SendInput com LibraryImport (structs corretos para x64), proibição de SetCursorPos e limitações documentadas (UIPI e aceleração do ponteiro do Windows).
---

# Windows Mouse Input (`windows-mouse-input`)

Esta skill define como `DSTouchMouse.App` traduz as ações geradas pelo `GestureEngine` em eventos reais de mouse no Windows 10/11.

## 1. API Obrigatória: `SendInput` (User32)

Todos os eventos de mouse devem ser enviados via Win32 `SendInput` (`user32.dll`):

- **Movimento relativo**: `MOUSEEVENTF_MOVE` (`0x0001`), **nunca** `MOUSEEVENTF_ABSOLUTE` e **nunca** `SetCursorPos`.
- **Botão esquerdo**: `MOUSEEVENTF_LEFTDOWN` (`0x0002`) e `MOUSEEVENTF_LEFTUP` (`0x0004`).
- **Botão direito**: `MOUSEEVENTF_RIGHTDOWN` (`0x0008`) e `MOUSEEVENTF_RIGHTUP` (`0x0010`).
- **Rolagem vertical**: `MOUSEEVENTF_WHEEL` (`0x0800`) com `mouseData = unchecked((uint)wheelDelta)`.
- **Rolagem horizontal**: `MOUSEEVENTF_HWHEEL` (`0x1000`) com `mouseData = unchecked((uint)wheelDelta)`.

## 2. P/Invoke Moderno e Structs para x64

- Usar source-generated P/Invoke com `[LibraryImport("user32.dll", SetLastError = true)]` (sem `[DllImport]` legado), com `Marshal.SizeOf<INPUT>()` / `sizeof(INPUT)` correto para **x64** (`40` bytes).
- Layout obrigatório em x64:
  - `INPUT` (`[StructLayout(LayoutKind.Sequential)]`):
    - `uint type` (`INPUT_MOUSE = 0`) — seguido implicitamente de 4 bytes de padding em x64 para alinhar a union em 8 bytes!
    - `INPUTUNION u` (`[StructLayout(LayoutKind.Explicit)]`) contendo `MOUSEINPUT mi` (`[FieldOffset(0)]`), `KEYBDINPUT ki` (`[FieldOffset(0)]`) e `HARDWAREINPUT hi` (`[FieldOffset(0)]`) — incluir os três membros na union garante que `sizeof(INPUT)` seja exatamente **40 bytes** em x64 (se faltar `KEYBDINPUT` ou o alinhamento de ponteiro, `SendInput` falha silenciosamente com `ERROR_INVALID_PARAMETER`).
  - `MOUSEINPUT` (`[StructLayout(LayoutKind.Sequential)]`):
    - `int dx`
    - `int dy`
    - `uint mouseData`
    - `uint dwFlags`
    - `uint time` (`0`)
    - `nint dwExtraInfo` (`0`)
- Validar em teste no CI Windows (`DSTouchMouse.App.Tests`) que `Marshal.SizeOf<INPUT>() == 40` em processo x64 (`Environment.Is64BitProcess`).
- **Zero alocação por envio**: usar `stackalloc INPUT[...]` ou referência a `INPUT` na stack ao chamar `SendInput`.

## 3. Segurança de Estado

- Ao pausar, desconectar o controle ou encerrar o app, enviar imediatamente os `ButtonUp` emitidos pelo `GestureEngine.Reset(...)` / `SetPaused(true, ...)` para garantir que nenhum botão de mouse fique preso no sistema.

## 4. Limitações Conhecidas (Documentar no `README.md`)

1. **UIPI (User Interface Privilege Isolation)**:
   - O `DSTouchMouse` **não exige nem solicita privilégios de administrador**.
   - Por segurança do Windows (UIPI), processos sem elevação não podem injetar cliques nem mover/interagir sobre janelas executadas como Administrador (ex.: Gerenciador de Tarefas elevado, prompts UAC, instaladores elevados).
2. **"Aumentar precisão do ponteiro" do Windows**:
   - Como os movimentos são enviados como `MOUSEEVENTF_MOVE` relativo, o Windows aplica sua própria curva de aceleração de mouse quando a opção *"Aumentar precisão do ponteiro"* (Enhance pointer precision) está ativada nas configurações do Windows — somando-se à sensibilidade/aceleração do `DSTouchMouse`. Isso deve ficar documentado no `README.md`.
