using System.Globalization;
using System.Text;

namespace DSTouchMouse.Core.Logging;

public sealed class RollingFileLogger
{
    public const long DefaultMaxFileSizeBytes = 1024 * 1024; // 1 MB
    public const int DefaultMaxFileCount = 3;
    public const string DefaultBaseFileName = "dstouchmouse.log";

    private readonly Lock _sync = new();
    private readonly string _logDirectory;
    private readonly string _baseFileName;
    private readonly long _maxFileSizeBytes;
    private readonly int _maxFileCount;

    public RollingFileLogger(
        string logDirectory,
        long maxFileSizeBytes = DefaultMaxFileSizeBytes,
        int maxFileCount = DefaultMaxFileCount,
        string baseFileName = DefaultBaseFileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(logDirectory);
        if (maxFileSizeBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxFileSizeBytes));
        }

        if (maxFileCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxFileCount));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(baseFileName);

        _logDirectory = logDirectory;
        _maxFileSizeBytes = maxFileSizeBytes;
        _maxFileCount = maxFileCount;
        _baseFileName = baseFileName;
    }

    public string LogDirectory => _logDirectory;

    public string CurrentLogFilePath => Path.Combine(_logDirectory, _baseFileName);

    public bool HasWriteError { get; private set; }

    public string? LastWriteError { get; private set; }

    public void Info(string message) => Write("INFO", message, null);

    public void Warn(string message) => Write("AVISO", message, null);

    public void Error(string message, Exception? exception = null) => Write("ERRO", message, exception);

    private void Write(string level, string message, Exception? exception)
    {
        string timestamp = DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture);
        string line = exception is null
            ? $"[{timestamp}] [{level}] {message}{Environment.NewLine}"
            : $"[{timestamp}] [{level}] {message}{Environment.NewLine}{exception}{Environment.NewLine}";

        byte[] payload = Encoding.UTF8.GetBytes(line);

        lock (_sync)
        {
            try
            {
                Directory.CreateDirectory(_logDirectory);
                string currentPath = CurrentLogFilePath;

                if (File.Exists(currentPath))
                {
                    var info = new FileInfo(currentPath);
                    if (info.Length + payload.Length > _maxFileSizeBytes)
                    {
                        RotateLocked();
                    }
                }

                using FileStream stream = new(currentPath, FileMode.Append, FileAccess.Write, FileShare.Read);
                stream.Write(payload, 0, payload.Length);
                HasWriteError = false;
                LastWriteError = null;
            }
            catch (Exception ex)
            {
                // Nunca encerrar o aplicativo por falha de escrita ou falta de permissão na pasta de logs.
                HasWriteError = true;
                LastWriteError = ex.Message;
            }
        }
    }

    private void RotateLocked()
    {
        if (_maxFileCount == 1)
        {
            string onlyPath = CurrentLogFilePath;
            if (File.Exists(onlyPath))
            {
                File.Delete(onlyPath);
            }

            return;
        }

        // Remove the oldest rotated file (e.g., .log.2 when maxFileCount == 3)
        string oldestPath = GetRotatedFilePath(_maxFileCount - 1);
        if (File.Exists(oldestPath))
        {
            File.Delete(oldestPath);
        }

        // Shift .log.(i-1) -> .log.i
        for (int i = _maxFileCount - 1; i >= 2; i--)
        {
            string source = GetRotatedFilePath(i - 1);
            string destination = GetRotatedFilePath(i);
            if (File.Exists(source))
            {
                File.Move(source, destination, overwrite: true);
            }
        }

        // Move active .log -> .log.1
        string activePath = CurrentLogFilePath;
        if (File.Exists(activePath))
        {
            File.Move(activePath, GetRotatedFilePath(1), overwrite: true);
        }
    }

    private string GetRotatedFilePath(int index) => Path.Combine(_logDirectory, $"{_baseFileName}.{index}");
}
