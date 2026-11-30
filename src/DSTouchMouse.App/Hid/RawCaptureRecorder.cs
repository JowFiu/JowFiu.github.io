using System.Diagnostics;
using System.Globalization;
using DSTouchMouse.Core.Capture;
using DSTouchMouse.Core.Logging;
using DSTouchMouse.Core.Protocol;

namespace DSTouchMouse.App.Hid;

public sealed class RawCaptureRecorder : IDisposable
{
    private readonly Lock _sync = new();
    private readonly RollingFileLogger? _logger;

    private volatile bool _isActive;
    private FileStream? _stream;
    private string? _currentFilePath;
    private string? _lastCompletedPath;
    private long _startTicks;
    private double _durationMs;
    private int _recordCount;

    public RawCaptureRecorder(RollingFileLogger? logger = null)
    {
        _logger = logger;
    }

    public event Action<string, int>? RecordingCompleted;

    public bool IsRecording => _isActive;

    public string? LastCompletedPath
    {
        get
        {
            lock (_sync)
            {
                return _lastCompletedPath;
            }
        }
    }

    public double GetRemainingSeconds()
    {
        if (!_isActive)
        {
            return 0.0;
        }

        lock (_sync)
        {
            if (!_isActive)
            {
                return 0.0;
            }

            double elapsedMs = Stopwatch.GetElapsedTime(_startTicks).TotalMilliseconds;
            double remainingMs = Math.Max(0.0, _durationMs - elapsedMs);
            return remainingMs / 1000.0;
        }
    }

    public string Start(string capturesDirectory, ConnectionType connection, TimeSpan duration)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(capturesDirectory);
        if (duration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(duration));
        }

        lock (_sync)
        {
            if (_isActive)
            {
                return _currentFilePath!;
            }

            Directory.CreateDirectory(capturesDirectory);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string filePath = Path.Combine(capturesDirectory, $"capture-{stamp}.dscap");

            FileStream stream = new(filePath, FileMode.Create, FileAccess.Write, FileShare.Read, bufferSize: 16384);
            try
            {
                DscapWriter.WriteHeader(stream, connection);
            }
            catch
            {
                stream.Dispose();
                throw;
            }

            _stream = stream;
            _currentFilePath = filePath;
            _startTicks = Stopwatch.GetTimestamp();
            _durationMs = duration.TotalMilliseconds;
            _recordCount = 0;
            _isActive = true;

            _logger?.Info($"Iniciada gravação de captura bruta ({duration.TotalSeconds:F0} s, {connection}): {filePath}");
            return filePath;
        }
    }

    public void RecordIfActive(ReadOnlySpan<byte> rawReport)
    {
        if (!_isActive)
        {
            return;
        }

        string? completedPath = null;
        int completedCount = 0;

        lock (_sync)
        {
            if (!_isActive || _stream is null)
            {
                return;
            }

            double elapsedMs = Stopwatch.GetElapsedTime(_startTicks).TotalMilliseconds;
            if (elapsedMs >= _durationMs)
            {
                FinishLocked(out completedPath, out completedCount);
            }
            else
            {
                try
                {
                    DscapWriter.WriteRecord(_stream, (long)elapsedMs, rawReport);
                    _recordCount++;
                }
                catch (Exception ex)
                {
                    _logger?.Error("Erro ao gravar bloco na captura .dscap; gravação encerrada.", ex);
                    FinishLocked(out completedPath, out completedCount);
                }
            }
        }

        if (completedPath is not null)
        {
            RecordingCompleted?.Invoke(completedPath, completedCount);
        }
    }

    public void CheckTimeout()
    {
        if (!_isActive)
        {
            return;
        }

        string? completedPath = null;
        int completedCount = 0;

        lock (_sync)
        {
            if (!_isActive)
            {
                return;
            }

            double elapsedMs = Stopwatch.GetElapsedTime(_startTicks).TotalMilliseconds;
            if (elapsedMs >= _durationMs)
            {
                FinishLocked(out completedPath, out completedCount);
            }
        }

        if (completedPath is not null)
        {
            RecordingCompleted?.Invoke(completedPath, completedCount);
        }
    }

    public void Stop()
    {
        string? completedPath = null;
        int completedCount = 0;

        lock (_sync)
        {
            if (_isActive)
            {
                FinishLocked(out completedPath, out completedCount);
            }
        }

        if (completedPath is not null)
        {
            RecordingCompleted?.Invoke(completedPath, completedCount);
        }
    }

    public void Dispose()
    {
        Stop();
    }

    private void FinishLocked(out string? completedPath, out int completedCount)
    {
        _isActive = false;
        completedPath = _currentFilePath;
        completedCount = _recordCount;

        try
        {
            _stream?.Flush();
        }
        catch (Exception ex)
        {
            _logger?.Error("Falha ao fazer flush do arquivo .dscap.", ex);
        }
        finally
        {
            _stream?.Dispose();
            _stream = null;
            _currentFilePath = null;
        }

        if (completedPath is not null)
        {
            _lastCompletedPath = completedPath;
            _logger?.Info($"Gravação .dscap finalizada ({completedCount} reports): {completedPath}");
        }
    }
}
