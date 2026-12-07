using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;
using System.Windows.Threading;
using RobRunAlertRelay.Models;
using RobRunAlertRelay.Services.Discord;
using RobRunAlertRelay.ViewModels;

namespace RobRunAlertRelay;

public partial class MainWindow : Window
{
    private AppSettings?      _settings;
    private bool              _autoSaveEnabled;
    private DispatcherTimer?  _saveTimer;

    public MainWindow() => InitializeComponent();

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        if (DataContext is MainViewModel vm)
        {
            _settings = vm.Settings;
            PopulateSettingsFields();
        }

        NavList.SelectedIndex = 0;
    }

    // ── Navigation ───────────────────────────────────────────────────────────

    private void NavList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        DetectionsPanel.Visibility = Visibility.Collapsed;
        SettingsPanel.Visibility   = Visibility.Collapsed;
        SetupPanel.Visibility      = Visibility.Collapsed;
        OcrPanel.Visibility        = Visibility.Collapsed;

        switch (NavList.SelectedIndex)
        {
            case 0: DetectionsPanel.Visibility = Visibility.Visible; break;
            case 1:
                SettingsPanel.Visibility = Visibility.Visible;
                if (!string.IsNullOrWhiteSpace(BotTokenBox.Password) && GuildBox.ItemsSource is null)
                    LoadServers_Click(this, new RoutedEventArgs());
                break;
            case 2: SetupPanel.Visibility = Visibility.Visible; break;
            case 3: OcrPanel.Visibility   = Visibility.Visible; break;
        }
    }

    // ── Settings pane ────────────────────────────────────────────────────────

    private void PopulateSettingsFields()
    {
        if (_settings is null) return;
        _autoSaveEnabled             = false;
        BotTokenBox.Password         = _settings.BotToken;
        AlertEnabledBox.IsChecked    = _settings.AlertEnabled;
        ConflictEnabledBox.IsChecked = _settings.ConflictEnabled;
        PollIntervalBox.Text         = (_settings.PollIntervalMs / 1000.0).ToString("0.0", CultureInfo.InvariantCulture);

        if (!string.IsNullOrWhiteSpace(_settings.AlertChannelId))
            LoadStatusText.Text = "Previously saved — click Load Servers to change channels.";

        _autoSaveEnabled = true;
    }

    private async void LoadServers_Click(object sender, RoutedEventArgs e)
    {
        var token = BotTokenBox.Password.Trim();
        if (string.IsNullOrWhiteSpace(token))
        {
            LoadStatusText.Text = "Enter your bot token first.";
            return;
        }

        LoadBtn.IsEnabled   = false;
        LoadStatusText.Text = "Loading servers…";

        try
        {
            using var client = new DiscordClient(token);
            var guilds = await client.GetGuildsAsync();

            if (guilds.Count == 0)
            {
                LoadStatusText.Text = "Bot is not in any servers. Invite it first (see Setup).";
                return;
            }

            GuildBox.ItemsSource   = guilds;
            GuildBox.IsEnabled     = true;
            GuildBox.SelectedIndex = 0;
            LoadStatusText.Text    = $"{guilds.Count} server(s) found.";
        }
        catch (HttpRequestException ex)
        {
            LoadStatusText.Text = $"Failed: {ex.Message} — check your bot token.";
        }
        finally
        {
            LoadBtn.IsEnabled = true;
        }
    }

    private async void GuildBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (GuildBox.SelectedItem is not GuildInfo guild) return;

        _autoSaveEnabled             = false;
        AlertChannelBox.IsEnabled    = false;
        ConflictChannelBox.IsEnabled = false;
        LoadStatusText.Text          = $"Loading channels for {guild.Name}…";

        try
        {
            var token = BotTokenBox.Password.Trim();
            using var client = new DiscordClient(token);
            var channels = await client.GetTextChannelsAsync(guild.Id);

            AlertChannelBox.ItemsSource    = channels;
            ConflictChannelBox.ItemsSource = channels;

            if (_settings is not null)
            {
                AlertChannelBox.SelectedItem    = channels.FirstOrDefault(c => c.Id == _settings.AlertChannelId);
                ConflictChannelBox.SelectedItem = channels.FirstOrDefault(c => c.Id == _settings.ConflictChannelId);
            }

            AlertChannelBox.IsEnabled    = true;
            ConflictChannelBox.IsEnabled = true;
            LoadStatusText.Text          = $"{channels.Count} text channel(s) found.";
        }
        catch (Exception ex)
        {
            LoadStatusText.Text = $"Could not load channels: {ex.Message}";
        }
        finally
        {
            _autoSaveEnabled = true;
        }
    }

    // ── Auto-save ────────────────────────────────────────────────────────────

    private void AutoSave_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_autoSaveEnabled) AutoSave();
    }

    private void AutoSave_Toggle(object sender, RoutedEventArgs e)
    {
        if (_autoSaveEnabled) AutoSave();
    }

    private void ChannelBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_autoSaveEnabled) AutoSave();
    }

    private void AutoSave()
    {
        if (_settings is null) return;

        _settings.BotToken        = BotTokenBox.Password.Trim();
        _settings.AlertEnabled    = AlertEnabledBox.IsChecked    == true;
        _settings.ConflictEnabled = ConflictEnabledBox.IsChecked == true;

        if (AlertChannelBox.SelectedItem is ChannelInfo alert)
        {
            _settings.AlertChannelId   = alert.Id;
            _settings.AlertChannelName = alert.Name;
        }

        if (ConflictChannelBox.SelectedItem is ChannelInfo conflict)
        {
            _settings.ConflictChannelId   = conflict.Id;
            _settings.ConflictChannelName = conflict.Name;
        }

        if (double.TryParse(PollIntervalBox.Text, NumberStyles.Any,
                CultureInfo.InvariantCulture, out double secs) && secs >= 0.1)
            _settings.PollIntervalMs = (int)(secs * 1000);

        _settings.Save();
        ShowSavedBriefly();

        if (DataContext is MainViewModel vm)
            vm.RefreshConfigured();
    }

    private void ShowSavedBriefly()
    {
        SaveStatusText.Foreground = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(0, 229, 132));
        SaveStatusText.Text = "Auto-saved ✓";

        _saveTimer?.Stop();
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _saveTimer.Tick += (_, _) =>
        {
            SaveStatusText.Text = string.Empty;
            _saveTimer?.Stop();
        };
        _saveTimer.Start();
    }

    // ── Kept for compatibility (no longer wired to a button) ─────────────────
    private void SaveSettings_Click(object sender, RoutedEventArgs e) => AutoSave();

    // ── Hyperlink handler ────────────────────────────────────────────────────

    private void OpenLink(object sender, RequestNavigateEventArgs e)
    {
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }

    // ── Window behaviour ─────────────────────────────────────────────────────

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (WindowState == WindowState.Minimized) Hide();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        e.Cancel = true;
        Hide();
    }
}
