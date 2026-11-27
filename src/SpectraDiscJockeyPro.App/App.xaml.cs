using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace SpectraDiscJockeyPro.App;

public partial class App : Application
{
    private Mutex? _singleInstanceMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += App_DispatcherUnhandledException;

        _singleInstanceMutex = new Mutex(true, @"Local\SpectraDiscJockeyPro_SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            MessageBox.Show(
                "Spectra Disc Jockey Pro is already running.",
                "Spectra Disc Jockey Pro",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown(0);
            return;
        }

        var mainWindow = new MainWindow();
        MainWindow = mainWindow;
        mainWindow.Show();
    }

    private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            string logDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SpectraDiscJockeyPro");
            Directory.CreateDirectory(logDir);
            string logPath = Path.Combine(logDir, "error.log");
            File.AppendAllText(logPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {e.Exception}\r\n\r\n");

            if (MainWindow is MainWindow mw)
            {
                mw.SetStatus($"Warning: {e.Exception.Message}");
                e.Handled = true;
                return;
            }
        }
        catch
        {
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            _singleInstanceMutex?.ReleaseMutex();
            _singleInstanceMutex?.Dispose();
        }
        catch
        {
        }
        base.OnExit(e);
    }
}
