---
name: dualsense-hid
description: Especificação completa do protocolo HID do DualSense e DualSense Edge (USB e Bluetooth), descoberta via HidSharp, ativação do modo completo Bluetooth (0x05 -> 0x31), offsets de payload, decodificação de toques e bateria, validação de CRC-32 IEEE e regras de coexistência.
---

# DualSense HID Protocol (`dualsense-hid`)

Esta skill especifica como o **DSTouchMouse** descobre, abre e interpreta input reports HID dos controles **DualSense** e **DualSense Edge** em USB e Bluetooth, sem drivers adicionais e sem interferir em jogos.

Consulte também [`reference.md`](reference.md) para os vetores de teste sintéticos completos (USB e Bluetooth com CRC-32 calculado).

## 1. Identificação do Dispositivo (VID / PID)

- **Vendor ID (Sony)**: `0x054C`
- **DualSense PID**: `0x0CE6`
- **DualSense Edge PID**: `0x0DF2`

Descoberta via HidSharp:

```csharp
var devices = DeviceList.Local.GetHidDevices(0x054C)
    .Where(d => d.ProductID is 0x0CE6 or 0x0DF2);
```

## 2. Detecção de Conexão (USB vs Bluetooth)

- `GetMaxInputReportLength() == 64` → **USB**
- `GetMaxInputReportLength() == 78` → **Bluetooth**
- Checagem adicional para Bluetooth: `DevicePath` contém o GUID de serviço HID Bluetooth `00001124-0000-1000-8000-00805f9b34fb` (comparação case-insensitive).

## 3. Ativação do Modo Completo no Bluetooth (`0x05` → `0x31`)

Por padrão, o DualSense em Bluetooth inicia no **modo simples** (report ID `0x01`), que **não inclui dados do touchpad**.

1. A troca para o modo completo só deve ser realizada quando a configuração `ActivateFullBluetoothMode` estiver habilitada (`true`, padrão).
2. Para solicitar reports completos `0x31` (78 bytes), leia o **feature report `0x05`**:
   - Aloque/reaproveite um buffer com tamanho `device.GetMaxFeatureReportLength()`.
   - Defina `buf[0] = 0x05`.
   - Execute `stream.GetFeature(buf)`.
3. **Retentativa e fallback**:
   - Se após a leitura do feature report `0x05` continuarem chegando reports `0x01` por aproximadamente **1 segundo**, tente ler o feature report `0x05` **mais uma vez**.
   - Se ainda assim continuar em modo simples (`0x01`), atualize o status para:
     `"Controle em modo simples: touchpad indisponível"`.
4. **Consequência a documentar ao usuário**:
   - A troca para o modo completo permanece ativa até o controle ser desligado ou reconectado.
   - Enquanto o controle estiver nesse modo em Bluetooth, aplicativos que o leem apenas como **DirectInput genérico** deixam de enxergá-lo no Bluetooth.
   - **Steam**, **jogos com suporte nativo** e **DS4Windows** fazem exatamente a mesma troca e continuam funcionando normalmente.

## 4. Decisão pelo Report ID (Nunca pelo Tamanho Retornado)

No Windows, `HidStream.Read` sempre preenche/retorna o buffer no tamanho máximo do report de entrada do dispositivo (por exemplo, 78 bytes no Bluetooth), **mesmo quando o controle envia um report simples `0x01`**.

- **Regra obrigatória**: identifique o tipo do report exclusivamente por `buf[0]` (Report ID), **nunca** pela quantidade de bytes lidos.

## 5. Layout dos Input Reports e Offsets do Payload

| Conexão | Report ID (`buf[0]`) | Início do payload | Comportamento |
| --- | --- | --- | --- |
| USB | `0x01` | `buf[1]` | Parsear payload (comprimento total ≥ 64 bytes) |
| Bluetooth | `0x31` | `buf[2]` (`buf[1]` é sequência/tag) | Validar CRC-32 e parsear payload (comprimento total ≥ 78 bytes) |
| Bluetooth | `0x01` | — | **Ignorar** (reportar como modo simples / `BluetoothSimpleMode`) |

### Offsets dentro do payload (relativos ao início do payload)

| Offset no payload | Campo | Detalhes | Índice em USB (`+1`) | Índice em BT (`+2`) |
| --- | --- | --- | --- | --- |
| `0..5` | Eixos e gatilhos | `LX`, `LY`, `RX`, `RY`, `L2`, `R2` | `buf[1..6]` | `buf[2..7]` |
| `6` | Contador | Contador de sequência | `buf[7]` | `buf[8]` |
| `7` | Botões 0 | Bits `0..3`: hat (`8` = neutro); bit `4`: Quadrado; bit `5`: X; bit `6`: Círculo; bit `7`: Triângulo | `buf[8]` | `buf[9]` |
| `8` | Botões 1 | Bit `0`: L1; `1`: R1; `2`: L2; `3`: R2; `4`: Create; `5`: Options; `6`: L3; `7`: R3 | `buf[9]` | `buf[10]` |
| `9` | **Botões 2** | Bit `0`: **PS** (`0x01`); bit `1`: **Clique do touchpad** (`0x02`); bit `2`: **Mute** (`0x04`) | **`buf[10]`** | **`buf[11]`** |
| `32..35` | **Toque 0** | 4 bytes do ponto de toque 0 | **`buf[33..36]`** | **`buf[34..37]`** |
| `36..39` | **Toque 1** | 4 bytes do ponto de toque 1 | **`buf[37..40]`** | **`buf[38..41]`** |
| `52` | **Status / Bateria** | Bits `0..3`: nível de bateria (`0..15`); bits `4..7`: estado de carga | **`buf[53]`** | **`buf[54]`** |

> Nota: `DSTouchMouse` lê apenas os dados necessários do touchpad, botões de controle (`PS`, `Mute`, `TouchpadClick`), contador e bateria. Não usa analógicos/gatilhos/botões de jogo como mouse e nunca envia output reports.

## 6. Decodificação de Ponto de Toque (4 bytes: `b0`, `b1`, `b2`, `b3`)

- **Ativo / Inativo**: `b0` bit `7` (`0x80`) igual a `1` significa **inativo** (`isActive = (b0 & 0x80) == 0`).
- **ID do toque**: `trackingId = (byte)(b0 & 0x7F)` (bits `0..6`; incrementa/muda a cada novo contato de dedo).
- **Coordenada X** (12 bits, `0..1919`):
  ```csharp
  ushort x = (ushort)(b1 | ((b2 & 0x0F) << 8));
  ```
- **Coordenada Y** (12 bits, `0..1079`):
  ```csharp
  ushort y = (ushort)((b2 >> 4) | (b3 << 4));
  ```
- **Origem**: canto superior esquerdo `(0, 0)` até canto inferior direito `(1919, 1079)`.

## 7. Decodificação da Bateria (payload offset `52`)

- `level = status & 0x0F` (bits `0..3`)
- `chargeState = (status >> 4) & 0x0F` (bits `4..7`)

| `chargeState` | Estado | Porcentagem |
| --- | --- | --- |
| `0` | Descarregando (`Discharging`) | `min(level * 10 + 5, 100)%` |
| `1` | Carregando (`Charging`) | `min(level * 10 + 5, 100)%` |
| `2` | Cheia (`Full`) | `100%` |
| Outros (`3..15`) | Desconhecido (`Unknown`) | `null` (desconhecido) |

## 8. Validação de CRC-32 no Bluetooth

Todo report Bluetooth `0x31` (78 bytes) carrega um **CRC-32 IEEE** nos últimos 4 bytes:

- **Entrada do CRC**: 1 byte semente `0xA1` seguido de `buf[0..73]` (74 bytes — índices `0` até `73` inclusive; total de 75 bytes).
- **Algoritmo**: `System.IO.Hashing.Crc32` (CRC-32 IEEE, zero alocação via `stackalloc byte[75]` + `Crc32.HashToUInt32`).
- **Valor esperado**: `uint32` little-endian em `buf[74..77]` (`BinaryPrimitives.ReadUInt32LittleEndian(buf.Slice(74, 4))`).
- **Erro de CRC**: report com CRC inválido deve ser **descartado** (`ReportParseStatus.InvalidCrc`) e **contabilizado no diagnóstico**.

## 9. Coexistência e Tratamento de Erros de Abertura

- Abrir o dispositivo sempre em **modo compartilhado** com `device.TryOpen(out var stream)` (nunca modo exclusivo).
- Nunca enviar output reports (LED, vibração, gatilhos) e nunca ocultar o dispositivo.
- **Detecção de HidHide**:
  - Se nenhum controle compatível aparecer na enumeração **e** o HidHide estiver instalado (serviço do Windows `"HidHide"` existir ou a pasta de instalação do HidHide existir), exibir status:
    `"Controle oculto pelo HidHide: adicione DSTouchMouse.exe na lista de aplicativos do HidHide"`.
- **Acesso negado / dispositivo em uso exclusivo**:
  - Se `TryOpen` falhar por acesso negado ou dispositivo em uso exclusivo, exibir status:
    `"Controle em uso exclusivo por outro programa (ex.: DS4Windows em modo exclusivo)"`
  - Tentar reconectar novamente a cada **5 segundos** (sem loop apertado e sem encerrar o app).
