using System.IO;
using System.Windows;
using Hardcodet.Wpf.TaskbarNotification;
using RobRunRaidAlerts.Models;
using RobRunRaidAlerts.Services.Capture;
using RobRunRaidAlerts.Services.Discord;
using RobRunRaidAlerts.Services.Monitor;
using RobRunRaidAlerts.Services.Ocr;
using RobRunRaidAlerts.ViewModels;

namespace RobRunRaidAlerts;

public partial class App : Application
{
    private TaskbarIcon?   _trayIcon;
    private ChatMonitor?   _monitor;
    private DiscordClient? _discord;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Release build check (release.yml): can the OCR engine load? Exit code 0 = yes.
        if (e.Args.Contains("--selftest"))
        {
            try
            {
                using var engine = TesseractOcrEngine.CreateEngine(
                    Path.Combine(AppContext.BaseDirectory, "tessdata"));
                // Load both windows' XAML (styles, icons, templates) without showing them,
                // so a XAML error fails the release build instead of the user's first launch.
                var main = new MainWindow();
                main.SelfTestLayout();
                _ = new TessDataDownloadWindow();
                Shutdown(0);
            }
            catch (Exception ex)
            {
                File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "selftest-error.txt"), ex.ToString());
                Shutdown(1);
            }
            return;
        }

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

        // Run below the game's priority: OCR uses CPU in bursts every few seconds, and the
        // game should always win when both want the CPU.
        try { System.Diagnostics.Process.GetCurrentProcess().PriorityClass =
                  System.Diagnostics.ProcessPriorityClass.BelowNormal; }
        catch { }

        var settings = AppSettings.Load();
        _discord = new DiscordClient(settings);

        _monitor = new ChatMonitor(
            new WindowsCaptureService(settings),
            new TesseractOcrEngine(settings),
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
