using DSTouchMouse.Core.Logging;
using Xunit;

namespace DSTouchMouse.Core.Tests.Logging;

public sealed class RollingFileLoggerTests
{
    [Fact]
    public void Write_RotatesAtMaxSizeAndKeepsAtMostThreeFiles()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"dstouchmouse-logs-{Guid.NewGuid():N}");

        try
        {
            var logger = new RollingFileLogger(tempDir, maxFileSizeBytes: 256, maxFileCount: 3);

            for (int i = 0; i < 40; i++)
            {
                logger.Info($"Evento de teste número {i:D3} — conteúdo para forçar rotação");
            }

            string[] files = Directory.GetFiles(tempDir, "dstouchmouse.log*");
            Assert.True(files.Length <= 3, $"Esperado no máximo 3 arquivos de log, encontrado {files.Length}.");
            Assert.True(File.Exists(Path.Combine(tempDir, "dstouchmouse.log")));
            Assert.True(File.Exists(Path.Combine(tempDir, "dstouchmouse.log.1")));
            Assert.True(File.Exists(Path.Combine(tempDir, "dstouchmouse.log.2")));
            Assert.False(File.Exists(Path.Combine(tempDir, "dstouchmouse.log.3")));

            string activeContent = File.ReadAllText(logger.CurrentLogFilePath);
            Assert.Contains("039", activeContent, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
