using System.Windows;
using Hardcodet.Wpf.TaskbarNotification;
using RobRunAlertRelay.Models;
using RobRunAlertRelay.Services.Capture;
using RobRunAlertRelay.Services.Dedup;
using RobRunAlertRelay.Services.Discord;
using RobRunAlertRelay.Services.Monitor;
using RobRunAlertRelay.Services.Ocr;
using RobRunAlertRelay.Services.Parser;
using RobRunAlertRelay.ViewModels;

namespace RobRunAlertRelay;

public partial class App : Application
{
    private TaskbarIcon?  _trayIcon;
    private ChatMonitor?  _monitor;
    private DiscordClient? _discord;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var settings = AppSettings.Load();
        _discord = new DiscordClient(settings.BotToken);

        _monitor = new ChatMonitor(
            new WindowsCaptureService(),
            new WindowsOcrEngine(),
            new RobRunParser(),
            new DedupCache(),
            _discord,
            settings);

        var vm     = new MainViewModel(settings, _monitor);
        var window = new MainWindow { DataContext = vm };

        _trayIcon = (TaskbarIcon)FindResource("TrayIcon");
        SetupTray(window, vm);

        window.Show();
    }

    private void SetupTray(MainWindow window, MainViewModel vm)
    {
        var menu   = new System.Windows.Controls.ContextMenu();
        var open   = new System.Windows.Controls.MenuItem { Header = "Open" };
        var toggle = new System.Windows.Controls.MenuItem();
        var exit   = new System.Windows.Controls.MenuItem { Header = "Exit" };

        toggle.SetBinding(
            System.Windows.Controls.HeaderedItemsControl.HeaderProperty,
            new System.Windows.Data.Binding(nameof(vm.IsMonitoring))
            {
                Source = vm,
                Converter = new BoolToStringConverter("Stop Monitoring", "Start Monitoring")
            });

        open.Click   += (_, _) => ShowWindow(window);
        toggle.Click += (_, _) => vm.ToggleMonitoringCommand.Execute(null);
        exit.Click   += (_, _) => Shutdown();

        menu.Items.Add(open);
        menu.Items.Add(toggle);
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
