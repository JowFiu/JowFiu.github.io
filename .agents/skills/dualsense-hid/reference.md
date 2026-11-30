# Vetores de Teste Sintéticos — DualSense HID (`dualsense-hid`)

Este arquivo reúne o construtor em C# e os vetores de teste sintéticos para validar o `DualSenseReportParser` em **USB** (`0x01`, 64 bytes) e **Bluetooth** (`0x31`, 78 bytes com CRC-32 IEEE; e modo simples `0x01` em buffer de 78 bytes).

## 1. Construtor de Reports Sintéticos em C#

```csharp
using System.Buffers.Binary;
using System.IO.Hashing;

public static class DualSenseReportBuilder
{
    public static void WriteTouchPoint(Span<byte> dest, bool active, byte trackingId, ushort x, ushort y)
    {
        dest[0] = (byte)((trackingId & 0x7F) | (active ? 0x00 : 0x80));
        dest[1] = (byte)(x & 0xFF);
        dest[2] = (byte)(((x >> 8) & 0x0F) | ((y & 0x0F) << 4));
        dest[3] = (byte)((y >> 4) & 0xFF);
    }

    public static byte[] BuildUsbReport(
        (bool Active, byte Id, ushort X, ushort Y) touch0,
        (bool Active, byte Id, ushort X, ushort Y) touch1,
        bool ps = false,
        bool touchpadClick = false,
        bool mute = false,
        byte batteryLevel = 5,
        byte chargeState = 0,
        byte counter = 0)
    {
        byte[] buf = new byte[64];
        buf[0] = 0x01; // USB report ID (payload começa em buf[1])
        buf[1 + 6] = counter;
        buf[1 + 7] = 0x08; // D-pad neutro
        buf[1 + 9] = EncodeButtons2(ps, touchpadClick, mute); // buf[10]
        WriteTouchPoint(buf.AsSpan(1 + 32, 4), touch0.Active, touch0.Id, touch0.X, touch0.Y); // buf[33..36]
        WriteTouchPoint(buf.AsSpan(1 + 36, 4), touch1.Active, touch1.Id, touch1.X, touch1.Y); // buf[37..40]
        buf[1 + 52] = (byte)(((chargeState & 0x0F) << 4) | (batteryLevel & 0x0F)); // buf[53]
        return buf;
    }

    public static byte[] BuildBluetoothFullReport(
        (bool Active, byte Id, ushort X, ushort Y) touch0,
        (bool Active, byte Id, ushort X, ushort Y) touch1,
        bool ps = false,
        bool touchpadClick = false,
        bool mute = false,
        byte batteryLevel = 5,
        byte chargeState = 0,
        byte counter = 0,
        byte sequenceTag = 0x02,
        bool corruptCrc = false)
    {
        byte[] buf = new byte[78];
        buf[0] = 0x31; // Bluetooth full report ID (payload começa em buf[2])
        buf[1] = sequenceTag;
        buf[2 + 6] = counter;
        buf[2 + 7] = 0x08; // D-pad neutro
        buf[2 + 9] = EncodeButtons2(ps, touchpadClick, mute); // buf[11]
        WriteTouchPoint(buf.AsSpan(2 + 32, 4), touch0.Active, touch0.Id, touch0.X, touch0.Y); // buf[34..37]
        WriteTouchPoint(buf.AsSpan(2 + 36, 4), touch1.Active, touch1.Id, touch1.X, touch1.Y); // buf[38..41]
        buf[2 + 52] = (byte)(((chargeState & 0x0F) << 4) | (batteryLevel & 0x0F)); // buf[54]

        Span<byte> crcInput = stackalloc byte[75];
        crcInput[0] = 0xA1;
        buf.AsSpan(0, 74).CopyTo(crcInput.Slice(1));
        uint crc = Crc32.HashToUInt32(crcInput);
        if (corruptCrc)
        {
            crc ^= 0x00000001u;
        }

        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(74, 4), crc);
        return buf;
    }

    public static byte[] BuildBluetoothSimpleReport(int bufferLength = 78)
    {
        // No Windows, HidStream.Read retorna 78 bytes mesmo para o report simples 0x01.
        byte[] buf = new byte[bufferLength];
        buf[0] = 0x01;
        return buf;
    }

    private static byte EncodeButtons2(bool ps, bool touchpadClick, bool mute)
    {
        byte value = 0;
        if (ps) value |= 0x01;
        if (touchpadClick) value |= 0x02;
        if (mute) value |= 0x04;
        return value;
    }
}
```

## 2. Vetores de Referência (USB e Bluetooth)

Todos os CRCs abaixo foram calculados como **CRC-32 IEEE** sobre `[0xA1] + buf[0..73]` (75 bytes) e gravados em **little-endian** em `buf[74..77]`.

### V1 — 0 dedos (ambos inativos) + bateria descarregando (`state = 0`, `level = 5` → `55%`)

- **Toque 0**: `80 00 00 00` (`IsActive = false`, `Id = 0`, `X = 0`, `Y = 0`)
- **Toque 1**: `80 00 00 00` (`IsActive = false`, `Id = 0`, `X = 0`, `Y = 0`)
- **Botões 2**: `0x00` (`PS = false`, `TouchpadClick = false`, `Mute = false`)
- **Status bateria**: `0x05` → `Discharging`, `55%` (`min(5*10+5, 100)`)
- **USB**: `buf[0] = 0x01`, `buf[7] = 0x01`, `buf[8] = 0x08`, `buf[10] = 0x00`, `buf[33..36] = 80 00 00 00`, `buf[37..40] = 80 00 00 00`, `buf[53] = 0x05`
- **Bluetooth (`seqTag = 0x02`, `counter = 1`)**: `buf[0] = 0x31`, `buf[1] = 0x02`, `buf[8] = 0x01`, `buf[9] = 0x08`, `buf[11] = 0x00`, `buf[34..37] = 80 00 00 00`, `buf[38..41] = 80 00 00 00`, `buf[54] = 0x05`, **CRC-32** = `0x3B511D66` (`66 1D 51 3B`)

### V2 — 1 dedo na origem `(0, 0)` + toque 1 inativo + clique físico + bateria carregando (`state = 1`, `level = 8` → `85%`)

- **Toque 0**: `0C 00 00 00` (`IsActive = true`, `Id = 12`, `X = 0`, `Y = 0`)
- **Toque 1**: `8D 00 00 00` (`IsActive = false`, `Id = 13`, `X = 0`, `Y = 0`)
- **Botões 2**: `0x02` (`PS = false`, `TouchpadClick = true`, `Mute = false`)
- **Status bateria**: `0x18` → `Charging`, `85%` (`min(8*10+5, 100)`)
- **Bluetooth (`seqTag = 0x02`, `counter = 2`)**: **CRC-32** = `0xAB146B8F` (`8F 6B 14 AB`)

### V3 — 2 dedos nos limites `(1919, 1079)` e centro `(960, 540)` + PS + Mute + bateria cheia (`state = 2` → `100%`)

- **Toque 0**: `2A 7F 77 43` (`IsActive = true`, `Id = 42`, `X = 1919`, `Y = 1079`)
  - Verificação: `x = 0x7F | ((0x77 & 0x0F) << 8) = 0x77F = 1919`; `y = (0x77 >> 4) | (0x43 << 4) = 0x437 = 1079`.
- **Toque 1**: `2B C0 C3 21` (`IsActive = true`, `Id = 43`, `X = 960`, `Y = 540`)
  - Verificação: `x = 0xC0 | ((0xC3 & 0x0F) << 8) = 0x3C0 = 960`; `y = (0xC3 >> 4) | (0x21 << 4) = 0x21C = 540`.
- **Botões 2**: `0x05` (`PS = true`, `TouchpadClick = false`, `Mute = true`)
- **Status bateria**: `0x2A` → `Full`, `100%`
- **Bluetooth (`seqTag = 0x02`, `counter = 3`)**: **CRC-32** = `0xDF5ABB0B` (`0B BB 5A DF`)

### V4 — Mudança de Tracking ID (`42 -> 44`), toque 1 inativo preservando coordenadas antigas, todos os 3 botões (`PS + Click + Mute`), bateria em estado desconhecido (`state = 3`)

- **Toque 0**: `2C F4 C1 12` (`IsActive = true`, `Id = 44`, `X = 500`, `Y = 300`)
- **Toque 1**: `AB C0 C3 21` (`IsActive = false`, `Id = 43`, `X = 960`, `Y = 540`)
- **Botões 2**: `0x07` (`PS = true`, `TouchpadClick = true`, `Mute = true`)
- **Status bateria**: `0x3F` → `Unknown`, `Percentage = null`
- **Bluetooth (`seqTag = 0x02`, `counter = 4`)**: **CRC-32** = `0xAF55AB60` (`60 AB 55 AF`)

### V5 — Bluetooth `0x31` com CRC-32 inválido

- Mesma estrutura de `0x31` com `Toque 0 = 05 64 80 0C` (`Id = 5`, `X = 100`, `Y = 200`), `Toque 1 = 80 00 00 00`, `counter = 5`, `battery = 0x05`, mas com 1 bit invertido no CRC (`0x2568C1C9`, bytes `C9 C1 68 25` em vez de `0x2568C1C8`).
- Resultado esperado: `ReportParseStatus.InvalidCrc` (report descartado e contado no diagnóstico).

### V6 — Bluetooth modo simples (`0x01`) em buffer de 78 bytes

- `buf = new byte[78]` com `buf[0] = 0x01` (simulando `HidStream.Read` no Windows que sempre retorna 78 bytes).
- Resultado esperado: `ReportParseStatus.BluetoothSimpleMode` (report ignorado; nunca interpretado como USB ou `0x31`).

### V7 — Teto de bateria (`level = 10`, `state = 0` → `min(10*10+5, 100) = 100%`) e mínimo (`level = 0`, `state = 0` → `5%`)

- `battery = 0x0A` → `Discharging`, `100%` (clamped em 100).
- `battery = 0x00` → `Discharging`, `5%`.
- `battery = 0x10` → `Charging`, `5%`.
- `battery = 0x1A` → `Charging`, `100%`.
