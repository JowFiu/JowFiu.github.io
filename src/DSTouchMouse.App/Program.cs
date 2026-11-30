using DSTouchMouse.App.SystemServices;
using DSTouchMouse.App.UI;
using DSTouchMouse.Core.Logging;

namespace DSTouchMouse.App;

internal static class Program
{
    public const string ApplicationName = "DSTouchMouse";
    private const string SingleInstanceMutexName = @"Local\DSTouchMouse_SingleInstance";

    [STAThread]
    private static void Main()
    {
        using var singleInstanceMutex = new Mutex(initiallyOwned: true, name: SingleInstanceMutexName, out bool createdNew);
        if (!createdNew)
        {
            return;
        }

        var logger = new RollingFileLogger(AppPaths.LogsDirectory);
        logger.Info($"DSTouchMouse {AppPaths.GetAppVersion()} iniciado.");

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

        TrayApplicationContext? context = null;

        Application.ThreadException += (_, e) =>
        {
            if (context is not null)
            {
                context.HandleUnexpectedException("Thread UI", e.Exception);
            }
            else
            {
                logger.Error("Exceção não tratada na thread UI.", e.Exception);
            }
        };

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            Exception ex = e.ExceptionObject as Exception
                ?? new InvalidOperationException($"Exceção não tratada: {e.ExceptionObject}");
            if (context is not null)
            {
                context.HandleUnexpectedException("AppDomain", ex);
            }
            else
            {
                logger.Error("Exceção não tratada no AppDomain.", ex);
            }
        };

        try
        {
            using (context = new TrayApplicationContext(logger))
            {
                Application.Run(context);
            }
        }
        catch (Exception ex)
        {
            logger.Error("Erro fatal durante a execução do DSTouchMouse.", ex);
            throw;
        }
        finally
        {
            logger.Info("DSTouchMouse encerrado.");
        }
    }
}
