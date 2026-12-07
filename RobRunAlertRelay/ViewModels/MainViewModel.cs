using System.Collections.ObjectModel;
using System.Windows;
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

        _monitor.DetectionRecorded += OnDetectionRecorded;
        _monitor.StatusChanged     += OnStatusChanged;
        _monitor.OcrTextSampled    += OnOcrTextSampled;

        IsConfigured = settings.IsConfigured;
    }

    [ObservableProperty] private bool   _isMonitoring;
    [ObservableProperty] private bool   _isConfigured;
    [ObservableProperty] private string _statusText  = "Ready.";
    [ObservableProperty] private string _lastOcrText = string.Empty;

    public string MonitorButtonLabel => IsMonitoring ? "⏹ Stop Monitoring" : "▶ Start Monitoring";

    partial void OnIsMonitoringChanged(bool value)
        => OnPropertyChanged(nameof(MonitorButtonLabel));

    public ObservableCollection<DetectionRecord> RecentDetections { get; } = [];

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

    private void OnDetectionRecorded(DetectionRecord record)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            RecentDetections.Insert(0, record);
            while (RecentDetections.Count > 100)
                RecentDetections.RemoveAt(RecentDetections.Count - 1);
        });
    }

    private void OnOcrTextSampled(string text)
        => Application.Current.Dispatcher.Invoke(() => LastOcrText = text);

    private void OnStatusChanged(string message)
        => Application.Current.Dispatcher.Invoke(() => StatusText = message);
}
