using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RobRunAlertRelay.Models;
using RobRunAlertRelay.Services.Monitor;

namespace RobRunAlertRelay.ViewModels;

public sealed partial class MainViewModel : ViewModelBase
{
    private readonly AppSettings _settings;
    private readonly ChatMonitor _monitor;

    public MainViewModel(AppSettings settings, ChatMonitor monitor)
    {
        _settings = settings;
        _monitor  = monitor;

        _monitor.EventDetected += OnEventDetected;
        _monitor.StatusChanged += OnStatusChanged;

        IsConfigured = settings.IsConfigured;
    }

    [ObservableProperty] private bool   _isMonitoring;
    [ObservableProperty] private bool   _isConfigured;
    [ObservableProperty] private string _statusText = "Ready.";

    public ObservableCollection<EventHistoryItem> RecentEvents { get; } = [];

    [RelayCommand]
    private void ToggleMonitoring()
    {
        if (!_settings.IsConfigured)
        {
            StatusText = "Configure bot token and channel IDs in settings first.";
            return;
        }

        if (IsMonitoring)
        {
            _ = _monitor.StopAsync();
            IsMonitoring = false;
        }
        else
        {
            _monitor.Start();
            IsMonitoring = true;
        }
    }

    [RelayCommand]
    private void OpenSettings()
    {
        var win = new SettingsWindow(_settings);
        win.ShowDialog();
        IsConfigured = _settings.IsConfigured;
    }

    private void OnEventDetected(AlarmEvent ev)
    {
        App.Current.Dispatcher.Invoke(() =>
        {
            RecentEvents.Insert(0, new EventHistoryItem(
                ev.EventId, ev.EventType, ev.TargetNickname,
                ev.Location, ev.ObservedAtUtc, EventState.Sent));

            while (RecentEvents.Count > 50)
                RecentEvents.RemoveAt(RecentEvents.Count - 1);
        });
    }

    private void OnStatusChanged(string message)
        => App.Current.Dispatcher.Invoke(() => StatusText = message);
}
