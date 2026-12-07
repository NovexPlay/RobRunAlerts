using System.IO;
using System.Windows;
using Hardcodet.Wpf.TaskbarNotification;
using RobRunAlertRelay.Models;
using RobRunAlertRelay.Services.Capture;
using RobRunAlertRelay.Services.Dedup;
using RobRunAlertRelay.Services.Discord;
using RobRunAlertRelay.Services.Monitor;
using RobRunAlertRelay.Services.Ocr;
using RobRunAlertRelay.ViewModels;

namespace RobRunAlertRelay;

public partial class App : Application
{
    private TaskbarIcon?   _trayIcon;
    private ChatMonitor?   _monitor;
    private DiscordClient? _discord;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // On first launch, eng.traineddata won't exist — download it before starting OCR.
        var tessDataFile = Path.Combine(AppContext.BaseDirectory, "tessdata", "eng.traineddata");
        if (!File.Exists(tessDataFile))
        {
            var dlg = new TessDataDownloadWindow();
            if (dlg.ShowDialog() != true)
            {
                Shutdown();
                return;
            }
        }

        var settings = AppSettings.Load();
        _discord = new DiscordClient(settings);

        _monitor = new ChatMonitor(
            new WindowsCaptureService(settings),
            new TesseractOcrEngine(),
            new DedupCache(),
            _discord,
            settings);

        var vm     = new MainViewModel(settings, _monitor, _discord);
        var window = new MainWindow { DataContext = vm };

        _trayIcon = (TaskbarIcon)FindResource("TrayIcon");
        SetupTray(window, vm);

        window.Show();

        if (settings.IsConfigured)
            vm.StartMonitoring();
    }

    private void SetupTray(MainWindow window, MainViewModel vm)
    {
        var menu = new System.Windows.Controls.ContextMenu();
        var open = new System.Windows.Controls.MenuItem { Header = "Open" };
        var exit = new System.Windows.Controls.MenuItem { Header = "Exit" };

        open.Click += (_, _) => ShowWindow(window);
        exit.Click += (_, _) => Shutdown();

        menu.Items.Add(open);
        menu.Items.Add(new System.Windows.Controls.Separator());
        menu.Items.Add(exit);

        _trayIcon!.ContextMenu = menu;
        _trayIcon.TrayMouseDoubleClick += (_, _) => ShowWindow(window);
    }

    private static void ShowWindow(Window w)
    {
        w.Show();
        w.WindowState = WindowState.Normal;
        w.Activate();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _monitor?.Dispose();
        _discord?.Dispose();
        _trayIcon?.Dispose();
        base.OnExit(e);
    }
}
