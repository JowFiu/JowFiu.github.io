using System.Buffers.Binary;
using System.Text;
using DSTouchMouse.Core.Protocol;

namespace DSTouchMouse.Core.Capture;

public static class DscapWriter
{
    public const int CurrentVersion = 1;
    public const string MagicPrefix = "DSCAP";

    public static void WriteHeader(Stream stream, ConnectionType connection, int version = CurrentVersion)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (version <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(version), "Version must be positive.");
        }

        string headerLine = $"{MagicPrefix} version={version} connection={connection}\n";
        byte[] bytes = Encoding.UTF8.GetBytes(headerLine);
        stream.Write(bytes, 0, bytes.Length);
    }

    public static void WriteRecord(Stream stream, long timestampMs, ReadOnlySpan<byte> reportBytes)
    {
        ArgumentNullException.ThrowIfNull(stream);

        Span<byte> prefix = stackalloc byte[12];
        BinaryPrimitives.WriteInt64LittleEndian(prefix.Slice(0, 8), timestampMs);
        BinaryPrimitives.WriteInt32LittleEndian(prefix.Slice(8, 4), reportBytes.Length);

        stream.Write(prefix);
        if (!reportBytes.IsEmpty)
        {
            stream.Write(reportBytes);
        }
    }
}
