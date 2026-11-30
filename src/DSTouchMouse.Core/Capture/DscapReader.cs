using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using DSTouchMouse.Core.Protocol;

namespace DSTouchMouse.Core.Capture;

public static class DscapReader
{
    public const int MaxHeaderLineBytes = 256;
    public const int MaxRecordLength = 1024;

    public static DscapHeader ReadHeader(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        Span<byte> lineBuffer = stackalloc byte[MaxHeaderLineBytes];
        int length = 0;
        bool foundNewline = false;

        while (length < lineBuffer.Length)
        {
            int next = stream.ReadByte();
            if (next < 0)
            {
                break;
            }

            if (next == '\n')
            {
                foundNewline = true;
                break;
            }

            if (next != '\r')
            {
                lineBuffer[length++] = (byte)next;
            }
        }

        if (!foundNewline || length == 0)
        {
            throw new InvalidDataException("Cabeçalho .dscap ausente ou inválido.");
        }

        string line = Encoding.UTF8.GetString(lineBuffer.Slice(0, length));
        string[] tokens = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (tokens.Length < 3 || !string.Equals(tokens[0], DscapWriter.MagicPrefix, StringComparison.Ordinal))
        {
            throw new InvalidDataException($"Cabeçalho .dscap inválido: '{line}'.");
        }

        int? version = null;
        ConnectionType? connection = null;

        for (int i = 1; i < tokens.Length; i++)
        {
            int eq = tokens[i].IndexOf('=');
            if (eq <= 0 || eq >= tokens[i].Length - 1)
            {
                continue;
            }

            string key = tokens[i][..eq];
            string value = tokens[i][(eq + 1)..];

            if (string.Equals(key, "version", StringComparison.OrdinalIgnoreCase))
            {
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedVersion) &&
                    parsedVersion > 0)
                {
                    version = parsedVersion;
                }
            }
            else if (string.Equals(key, "connection", StringComparison.OrdinalIgnoreCase))
            {
                if (Enum.TryParse<ConnectionType>(value, ignoreCase: true, out ConnectionType parsedConnection))
                {
                    connection = parsedConnection;
                }
            }
        }

        if (version is null || connection is null)
        {
            throw new InvalidDataException($"Cabeçalho .dscap sem versão ou conexão válidas: '{line}'.");
        }

        return new DscapHeader(version.Value, connection.Value);
    }

    public static bool TryReadRecord(
        Stream stream,
        Span<byte> reportBuffer,
        out long timestampMs,
        out int reportLength)
    {
        ArgumentNullException.ThrowIfNull(stream);

        timestampMs = 0;
        reportLength = 0;

        Span<byte> prefix = stackalloc byte[12];
        int readTotal = 0;

        while (readTotal < prefix.Length)
        {
            int read = stream.Read(prefix.Slice(readTotal));
            if (read == 0)
            {
                if (readTotal == 0)
                {
                    return false;
                }

                throw new InvalidDataException("Bloco .dscap truncado no prefixo de timestamp/tamanho.");
            }

            readTotal += read;
        }

        timestampMs = BinaryPrimitives.ReadInt64LittleEndian(prefix.Slice(0, 8));
        reportLength = BinaryPrimitives.ReadInt32LittleEndian(prefix.Slice(8, 4));

        if (reportLength < 0 || reportLength > MaxRecordLength)
        {
            throw new InvalidDataException($"Tamanho de bloco .dscap inválido: {reportLength}.");
        }

        if (reportLength > reportBuffer.Length)
        {
            throw new ArgumentException(
                $"Buffer de leitura ({reportBuffer.Length} bytes) menor que o bloco ({reportLength} bytes).",
                nameof(reportBuffer));
        }

        int payloadRead = 0;
        while (payloadRead < reportLength)
        {
            int read = stream.Read(reportBuffer.Slice(payloadRead, reportLength - payloadRead));
            if (read == 0)
            {
                throw new InvalidDataException("Bloco .dscap truncado nos dados do report.");
            }

            payloadRead += read;
        }

        return true;
    }
}
