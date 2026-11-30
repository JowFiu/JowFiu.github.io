# Capturas `.dscap` para Testes de Regressão

Qualquer arquivo `.dscap` gravado pelo botão **"Gravar 10 s"** na janela **Diagnóstico** (`%LOCALAPPDATA%\DSTouchMouse\captures`) e colocado nesta pasta é reproduzido automaticamente pelo teste `DscapTests.ReplayAllCapturesInTestsCapturesDirectory` em `DSTouchMouse.Core.Tests`.

O teste valida que:
- O cabeçalho e todos os blocos binários `[timestamp em ms: int64][tamanho: int32][bytes]` são lidos sem exceção.
- Todos os reports são processados pelo `DualSenseReportParser` e `GestureEngine` sem lançar exceções.
- Após o término e `Reset()`, nenhum botão de mouse permanece preso.
