using System.Buffers.Binary;
using System.Text;
using DSTouchMouse.Core.Capture;
using DSTouchMouse.Core.Protocol;
using DSTouchMouse.Core.Tests.Protocol;
using Xunit;

namespace DSTouchMouse.Core.Tests.Capture;

public sealed class DscapTests
{
    [Fact]
    public void WriteAndRead_RoundtripsTextHeaderAndBinaryBlocks()
    {
        using var stream = new MemoryStream();
        DscapWriter.WriteHeader(stream, ConnectionType.Bluetooth, version: 1);

        byte[] report1 = DualSenseReportBuilder.BuildBluetoothFullReport(
            new TouchPoint(true, 1, 500, 500),
            TouchPoint.Inactive,
            counter: 1);
        byte[] report2 = DualSenseReportBuilder.BuildBluetoothFullReport(
            new TouchPoint(true, 1, 560, 500),
            TouchPoint.Inactive,
            counter: 2);

        DscapWriter.WriteRecord(stream, 100L, report1);
        DscapWriter.WriteRecord(stream, 112L, report2);

        stream.Position = 0;
        DscapHeader header = DscapReader.ReadHeader(stream);
        Assert.Equal(1, header.Version);
        Assert.Equal(ConnectionType.Bluetooth, header.Connection);

        byte[] buffer = new byte[256];
        Assert.True(DscapReader.TryReadRecord(stream, buffer, out long ts1, out int len1));
        Assert.Equal(100L, ts1);
        Assert.Equal(78, len1);
        Assert.Equal(report1, buffer[..len1]);

        Assert.True(DscapReader.TryReadRecord(stream, buffer, out long ts2, out int len2));
        Assert.Equal(112L, ts2);
        Assert.Equal(78, len2);
        Assert.Equal(report2, buffer[..len2]);

        Assert.False(DscapReader.TryReadRecord(stream, buffer, out _, out _));
    }

    [Fact]
    public void Replay_UsbCaptureEndingMidClick_ReleasesButtonsAndThrowsNoException()
    {
        using var stream = new MemoryStream();
        DscapWriter.WriteHeader(stream, ConnectionType.Usb);

        // Touch down + move + press physical right-half click, then capture cuts off abruptly!
        DscapWriter.WriteRecord(stream, 0, DualSenseReportBuilder.BuildUsbReport(new TouchPoint(true, 1, 1200, 500), TouchPoint.Inactive, counter: 1));
        DscapWriter.WriteRecord(stream, 8, DualSenseReportBuilder.BuildUsbReport(new TouchPoint(true, 1, 1240, 500), TouchPoint.Inactive, counter: 2));
        DscapWriter.WriteRecord(stream, 16, DualSenseReportBuilder.BuildUsbReport(new TouchPoint(true, 1, 1240, 500), TouchPoint.Inactive, touchpadClick: true, counter: 3));

        stream.Position = 0;
        DscapReplaySummary summary = DscapReplayer.Replay(stream);

        Assert.Equal(ConnectionType.Usb, summary.Header.Connection);
        Assert.Equal(3, summary.TotalRecords);
        Assert.Equal(3, summary.ValidReports);
        Assert.Equal(0, summary.InvalidCrcReports);
        Assert.True(summary.EmittedActions >= 2);
        Assert.Equal(1, summary.ResetReleasedButtons);
        Assert.False(summary.AnyButtonStillHeld);
    }

    [Fact]
    public void Replay_BluetoothCaptureWithValidInvalidCrcAndSimpleMode_HandlesAllWithoutError()
    {
        using var stream = new MemoryStream();
        DscapWriter.WriteHeader(stream, ConnectionType.Bluetooth);

        // Simple mode 0x01, invalid CRC 0x31, then valid tap + toggle
        DscapWriter.WriteRecord(stream, 0, DualSenseReportBuilder.BuildBluetoothSimpleReport(78));
        DscapWriter.WriteRecord(stream, 10, DualSenseReportBuilder.BuildBluetoothFullReport(
            new TouchPoint(true, 1, 500, 500),
            TouchPoint.Inactive,
            corruptCrc: true));
        DscapWriter.WriteRecord(stream, 20, DualSenseReportBuilder.BuildBluetoothFullReport(
            new TouchPoint(true, 2, 500, 500),
            TouchPoint.Inactive));
        DscapWriter.WriteRecord(stream, 60, DualSenseReportBuilder.BuildBluetoothFullReport(
            TouchPoint.Inactive,
            TouchPoint.Inactive));
        DscapWriter.WriteRecord(stream, 100, DualSenseReportBuilder.BuildBluetoothFullReport(
            TouchPoint.Inactive,
            TouchPoint.Inactive,
            mute: true,
            touchpadClick: true));

        stream.Position = 0;
        DscapReplaySummary summary = DscapReplayer.Replay(stream);

        Assert.Equal(ConnectionType.Bluetooth, summary.Header.Connection);
        Assert.Equal(5, summary.TotalRecords);
        Assert.Equal(3, summary.ValidReports);
        Assert.Equal(1, summary.InvalidCrcReports);
        Assert.Equal(1, summary.SimpleModeReports);
        Assert.False(summary.AnyButtonStillHeld);
    }

    [Fact]
    public void ReadHeader_InvalidHeader_ThrowsInvalidDataException()
    {
        using var badStream = new MemoryStream(Encoding.UTF8.GetBytes("NOT_A_DSCAP_HEADER\n"));
        Assert.Throws<InvalidDataException>(() => DscapReader.ReadHeader(badStream));
    }

    [Fact]
    public void TryReadRecord_TruncatedBlock_ThrowsInvalidDataException()
    {
        using var stream = new MemoryStream();
        DscapWriter.WriteHeader(stream, ConnectionType.Usb);

        // Write header declaring 64 bytes, but only 10 bytes follow
        byte[] prefix = new byte[12];
        BinaryPrimitives.WriteInt64LittleEndian(prefix.AsSpan(0, 8), 50);
        BinaryPrimitives.WriteInt32LittleEndian(prefix.AsSpan(8, 4), 64);
        stream.Write(prefix);
        stream.Write(new byte[10]);

        stream.Position = 0;
        _ = DscapReader.ReadHeader(stream);
        byte[] buffer = new byte[128];

        Assert.Throws<InvalidDataException>(() => DscapReader.TryReadRecord(stream, buffer, out _, out _));
    }

    [Fact]
    public void ReplayAllCapturesInTestsCapturesDirectory_SucceedsWithoutExceptionOrStuckButtons()
    {
        string capturesDirectory = FindTestsCapturesDirectory();
        Assert.True(Directory.Exists(capturesDirectory), $"Diretório esperado não encontrado: {capturesDirectory}");

        string[] captureFiles = Directory.GetFiles(capturesDirectory, "*.dscap", SearchOption.AllDirectories);
        Array.Sort(captureFiles, StringComparer.OrdinalIgnoreCase);

        foreach (string file in captureFiles)
        {
            DscapReplaySummary summary = DscapReplayer.ReplayFile(file);
            Assert.True(summary.Header.Version >= 1, $"Versão inválida em {file}");
            Assert.False(summary.AnyButtonStillHeld, $"Botão preso ao reproduzir {file}");
        }
    }

    private static string FindTestsCapturesDirectory()
    {
        string? dir = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(dir))
        {
            if (File.Exists(Path.Combine(dir, "DSTouchMouse.slnx")))
            {
                return Path.Combine(dir, "tests", "captures");
            }

            dir = Directory.GetParent(dir)?.FullName;
        }

        throw new DirectoryNotFoundException("Não foi possível localizar a raiz do repositório (DSTouchMouse.slnx).");
    }
}
