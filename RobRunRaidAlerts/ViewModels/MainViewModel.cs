using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RobRunRaidAlerts.Models;
using RobRunRaidAlerts.Services.Discord;
using RobRunRaidAlerts.Services.Monitor;
using RobRunRaidAlerts.Services.Ocr;
using RobRunRaidAlerts.Services.Update;

namespace RobRunRaidAlerts.ViewModels;

public sealed partial class MainViewModel : ViewModelBase
{
    private readonly AppSettings   _settings;
    private readonly ChatMonitor   _monitor;
    private readonly DiscordClient _discord;

    public MainViewModel(AppSettings settings, ChatMonitor monitor, DiscordClient discord)
    {
        _settings = settings;
        _monitor  = monitor;
        _discord  = discord;

        _monitor.DetectionRecorded += OnDetectionRecorded;
        _monitor.StatusChanged     += OnStatusChanged;
        _monitor.OcrTextSampled    += OnOcrTextSampled;
        _monitor.GameWindowFound   += found =>
            Application.Current.Dispatcher.Invoke(() => IsGameFound = found);

        IsConfigured = settings.IsConfigured;
        _ = CheckForUpdatesLoopAsync();
    }

    // ── Version / updates ────────────────────────────────────────────────────

    public string VersionText => $"v{UpdateChecker.Current}";

    /// <summary>
    /// Donation page shown as "☕ Buy us a coffee" in the status bar.
    /// Empty = link hidden.
    /// </summary>
    public const string DonateUrlValue = "https://ko-fi.com/novexplay";
    public string DonateUrl    => DonateUrlValue;
    public bool   HasDonateUrl => DonateUrlValue.Length > 0;

    [ObservableProperty] private bool   _isUpdateAvailable;
    [ObservableProperty] private string _updateText = string.Empty;
    [ObservableProperty] private string _updateUrl  = "https://github.com/NovexPlay/RobRunAlerts/releases";

    /// <summary>Checks GitHub Releases at startup, then once a day while the app runs.</summary>
    private async Task CheckForUpdatesLoopAsync()
    {
        while (true)
        {
            if (await UpdateChecker.CheckAsync() is { } update)
            {
                UpdateText        = $"Update available: {update.Tag}";
                UpdateUrl         = update.Url;
                IsUpdateAvailable = true;
                return;
            }
            await Task.Delay(TimeSpan.FromHours(24));
        }
    }

    public AppSettings Settings => _settings;

    [ObservableProperty] private bool   _isMonitoring;
    [ObservableProperty] private bool   _isConfigured;
    [ObservableProperty] private bool   _isTesting;
    [ObservableProperty] private bool   _isGameFound;
    [ObservableProperty] private string _statusText  = "Ready.";
    [ObservableProperty] private string _ocrDebugLog = string.Empty;

    public string CaptureStatusLabel => IsGameFound  ? "Game detected"  : "Game not found";
    // "Configured" = token and channel are set. It doesn't prove a message gets through:
    // that's what Test Discord (Settings) is for.
    public string DiscordStatusLabel  => IsConfigured ? "Configured"     : "Not configured";
    public string DiscordHintText     => IsConfigured
        ? "Raid alarms go to your Raid Alerts channel."
        : "Add your bot and channel in Settings.";
    public string MonitoringHintText  => IsGameFound
        ? "Waiting for an alert in the game chat…"
        : "Start ROB RUN to begin monitoring.";

    partial void OnIsGameFoundChanged(bool value)
    {
        OnPropertyChanged(nameof(CaptureStatusLabel));
        OnPropertyChanged(nameof(MonitoringHintText));
    }

    partial void OnIsConfiguredChanged(bool value)
    {
        OnPropertyChanged(nameof(DiscordStatusLabel));
        OnPropertyChanged(nameof(DiscordHintText));
    }

    /// <summary>Sidebar shows labels (expanded) or icons only. Saved in settings.</summary>
    public bool IsSidebarExpanded
    {
        get => !_settings.SidebarCollapsed;
        set
        {
            if (IsSidebarExpanded == value) return;
            _settings.SidebarCollapsed = !value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public ObservableCollection<DetectionRecord> RecentDetections { get; } = [];
    public bool HasNoDetections => RecentDetections.Count == 0;

    public void StartMonitoring()
    {
        if (IsMonitoring) return;
        _monitor.Start();
        IsMonitoring = true;
    }

    public void RefreshConfigured()
    {
        IsConfigured = _settings.IsConfigured;
        TestDiscordCommand.NotifyCanExecuteChanged();
        if (IsConfigured && !IsMonitoring)
            StartMonitoring();
    }

    [RelayCommand(CanExecute = nameof(CanTestDiscord))]
    private async Task TestDiscordAsync()
    {
        IsTesting  = true;
        StatusText = "Sending test message…";

        var sent   = new List<string>();
        var failed = new List<string>();

        await TrySend(_settings.AlertEnabled, _settings.AlertChannelId,
            "🔔 **Rob Run Raid Alerts — Test**\nRaid Alerts channel is working ✓", "Raid Alerts", sent, failed);
        // Conflict channel is hidden for now, so it isn't tested.

        StatusText = sent.Count > 0 && failed.Count == 0
            ? $"Test sent to: {string.Join(", ", sent)} ✓"
            : failed.Count > 0
                ? $"Failed: {string.Join(", ", failed)}. Check token and channel IDs."
                : "No channels enabled — configure in Settings.";

        IsTesting = false;
    }

    private bool CanTestDiscord() => !IsTesting && !string.IsNullOrWhiteSpace(_settings.BotToken);

    private async Task TrySend(bool enabled, string channelId, string message, string label,
        List<string> sent, List<string> failed)
    {
        if (!enabled || string.IsNullOrWhiteSpace(channelId)) return;
        try
        {
            await _discord.SendMessageAsync(channelId, message);
            sent.Add(label);
        }
        catch
        {
            failed.Add(label);
        }
    }

    private void OnDetectionRecorded(DetectionRecord record)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            RecentDetections.Insert(0, record);
            while (RecentDetections.Count > 100)
                RecentDetections.RemoveAt(RecentDetections.Count - 1);
            OnPropertyChanged(nameof(HasNoDetections));
        });
    }

    [RelayCommand]
    private void ClearOcrLog() => OcrDebugLog = string.Empty;

    /// <summary>
    /// OCR Debug switch — records the log and saves captures while on, in the background
    /// too. Off on first launch, then remembered (saved immediately); read by the OCR engine each pass.
    /// </summary>
    public bool DebugEnabled
    {
        get => _settings.SaveOcrCaptures;
        set
        {
            if (_settings.SaveOcrCaptures == value) return;
            _settings.SaveOcrCaptures = value;
            _settings.Save();
            OnPropertyChanged();
            OnPropertyChanged(nameof(DebugOffHintVisible));
            StatusText = value ? "Debug on — recording what the app reads." : "Debug off.";
        }
    }

    /// <summary>Shows "Debug is off…" in the empty log area.</summary>
    public bool DebugOffHintVisible => !DebugEnabled && OcrDebugLog.Length == 0;
    partial void OnOcrDebugLogChanged(string value) => OnPropertyChanged(nameof(DebugOffHintVisible));

    // "Delete captures" needs a second click within 4 s — the files may be needed for a report.
    // Synchronous command + timer on purpose: an async [RelayCommand] disables its button
    // while the method runs, so a Task.Delay wait made the second click impossible.
    [ObservableProperty] private string _deleteCapturesLabel = "Delete captures";
    private DispatcherTimer? _deleteConfirmTimer;

    [RelayCommand]
    private void DeleteCaptures()
    {
        if (_deleteConfirmTimer is null)
        {
            DeleteCapturesLabel = "Click again to delete";
            _deleteConfirmTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
            _deleteConfirmTimer.Tick += (_, _) => ResetDeleteConfirm();
            _deleteConfirmTimer.Start();
            return;
        }

        ResetDeleteConfirm();
        var (deleted, failed) = TesseractOcrEngine.DeleteCaptures();
        StatusText = failed > 0
            ? $"Deleted {deleted} file(s); {failed} couldn't be deleted (in use?)."
            : deleted == 0 ? "No saved captures to delete." : $"Deleted {deleted} capture file(s).";
    }

    private void ResetDeleteConfirm()
    {
        _deleteConfirmTimer?.Stop();
        _deleteConfirmTimer = null;
        DeleteCapturesLabel = "Delete captures";
    }

    [RelayCommand]
    private void OpenCapturesFolder()
    {
        Directory.CreateDirectory(TesseractOcrEngine.CapturesDir);
        Process.Start(new ProcessStartInfo(TesseractOcrEngine.CapturesDir) { UseShellExecute = true });
    }

    private void OnOcrTextSampled(string text)
        => Application.Current.Dispatcher.Invoke(() =>
        {
            if (!DebugEnabled) return;
            OcrDebugLog = OcrDebugLog.Length == 0 ? text : text + "\n\n" + OcrDebugLog;
            if (OcrDebugLog.Length > 20_000)
                OcrDebugLog = OcrDebugLog[..15_000];
        });

    private void OnStatusChanged(string message)
        => Application.Current.Dispatcher.Invoke(() => StatusText = message);
}
