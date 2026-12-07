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

        _monitor.EventDetected  += OnEventDetected;
        _monitor.StatusChanged  += OnStatusChanged;
        _monitor.OcrTextSampled += OnOcrTextSampled;

        IsConfigured = settings.IsConfigured;
    }

    [ObservableProperty] private bool   _isMonitoring;
    [ObservableProperty] private bool   _isConfigured;
    [ObservableProperty] private string _statusText      = "Ready.";
    [ObservableProperty] private string _lastOcrText     = string.Empty;
    [ObservableProperty] private bool   _ocrFrozen;

    public string MonitorButtonLabel => IsMonitoring ? "⏹ Stop Monitoring" : "▶ Start Monitoring";

    partial void OnIsMonitoringChanged(bool value)
        => OnPropertyChanged(nameof(MonitorButtonLabel));

    public ObservableCollection<AlarmEvent> RecentEvents { get; } = [];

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

    [RelayCommand]
    private void CopyOcr()
    {
        if (!string.IsNullOrWhiteSpace(LastOcrText))
            Clipboard.SetText(LastOcrText);
    }

    private void OnOcrTextSampled(string text)
    {
        if (OcrFrozen) return;
        Application.Current.Dispatcher.Invoke(() => LastOcrText = text);
    }

    private void OnEventDetected(AlarmEvent ev)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            RecentEvents.Insert(0, ev);
            while (RecentEvents.Count > 50)
                RecentEvents.RemoveAt(RecentEvents.Count - 1);
        });
    }

    private void OnStatusChanged(string message)
        => Application.Current.Dispatcher.Invoke(() => StatusText = message);
}
