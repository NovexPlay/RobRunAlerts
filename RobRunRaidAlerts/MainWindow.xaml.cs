using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;
using System.Windows.Threading;
using RobRunRaidAlerts.Models;
using RobRunRaidAlerts.Services.Discord;
using RobRunRaidAlerts.ViewModels;

namespace RobRunRaidAlerts;

public partial class MainWindow : Window
{
    private AppSettings?      _settings;
    private bool              _autoSaveEnabled;
    private DispatcherTimer?  _saveTimer;

    public MainWindow() => InitializeComponent();

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);

        if (DataContext is MainViewModel vm)
        {
            _settings = vm.Settings;
            PopulateSettingsFields();
            ApplySidebarWidth(vm.IsSidebarExpanded);
        }

        NavDetections.IsChecked = true;
    }

    // ── Navigation ───────────────────────────────────────────────────────────

    // Sidebar items are RadioButtons in one group (main nav at the top, Setup guide and
    // Settings at the bottom). Checked fires once for the item being switched to.
    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (DetectionsPanel is null) return;   // during InitializeComponent

        DetectionsPanel.Visibility = Visibility.Collapsed;
        SettingsPanel.Visibility   = Visibility.Collapsed;
        SetupPanel.Visibility      = Visibility.Collapsed;
        OcrPanel.Visibility        = Visibility.Collapsed;

        if (sender == NavDetections)
        {
            DetectionsPanel.Visibility = Visibility.Visible;
            PageTitle.Text = "DETECTIONS";
        }
        else if (sender == NavOcr)
        {
            OcrPanel.Visibility = Visibility.Visible;
            PageTitle.Text = "OCR DEBUG";
        }
        else if (sender == NavSetup)
        {
            SetupPanel.Visibility = Visibility.Visible;
            PageTitle.Text = "SETUP GUIDE";
        }
        else if (sender == NavSettings)
        {
            SettingsPanel.Visibility = Visibility.Visible;
            PageTitle.Text = "SETTINGS";
            // Re-read servers and channels from Discord on every visit, so channels
            // created or deleted in Discord show up without restarting the app.
            if (!string.IsNullOrWhiteSpace(BotTokenBox.Password) && LoadBtn.IsEnabled)
                LoadServers_Click(this, new RoutedEventArgs());
        }
    }

    // ── Sidebar collapse / expand ────────────────────────────────────────────

    private void SidebarToggle_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        vm.IsSidebarExpanded = !vm.IsSidebarExpanded;
        ApplySidebarWidth(vm.IsSidebarExpanded);
    }

    private void ApplySidebarWidth(bool expanded)
    {
        SidebarColumn.Width   = new GridLength(expanded ? 232 : 68);
        SidebarToggle.ToolTip = expanded ? "Collapse sidebar" : "Expand sidebar";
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

    // True while LoadServers_Click is filling GuildBox, so GuildBox_SelectionChanged
    // doesn't start a second channel load.
    private bool _loadingServers;

    /// <summary>
    /// Loads the bot's servers, then the selected server's channels. Always reloads the
    /// channels: GuildInfo is a record, so after a refresh the same server compares equal,
    /// WPF keeps it selected and SelectionChanged never fires.
    /// </summary>
    private async void LoadServers_Click(object sender, RoutedEventArgs e)
    {
        var token = BotTokenBox.Password.Trim();
        if (string.IsNullOrWhiteSpace(token))
        {
            LoadStatusText.Text = "Enter your Discord bot token first.";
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

            var previousId = (GuildBox.SelectedItem as GuildInfo)?.Id;
            _loadingServers = true;
            try
            {
                GuildBox.ItemsSource  = guilds;
                GuildBox.IsEnabled    = true;
                GuildBox.SelectedItem = guilds.FirstOrDefault(g => g.Id == previousId) ?? guilds[0];
            }
            finally
            {
                _loadingServers = false;
            }

            if (GuildBox.SelectedItem is GuildInfo guild)
                await LoadChannelsAsync(client, guild, guilds.Count);
        }
        catch (HttpRequestException ex)
        {
            LoadStatusText.Text = $"Failed: {ex.Message} — check your Discord bot token.";
        }
        finally
        {
            LoadBtn.IsEnabled = true;
        }
    }

    private async void GuildBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingServers || GuildBox.SelectedItem is not GuildInfo guild) return;

        using var client = new DiscordClient(BotTokenBox.Password.Trim());
        await LoadChannelsAsync(client, guild, serverCount: null);
    }

    private async Task LoadChannelsAsync(DiscordClient client, GuildInfo guild, int? serverCount)
    {
        _autoSaveEnabled             = false;
        AlertChannelBox.IsEnabled    = false;
        ConflictChannelBox.IsEnabled = false;
        LoadStatusText.Text          = $"Loading channels for {guild.Name}…";

        try
        {
            var channels = await client.GetTextChannelsAsync(guild.Id);

            AlertChannelBox.ItemsSource    = channels;
            ConflictChannelBox.ItemsSource = channels;

            var missing = new List<string>();
            if (_settings is not null)
            {
                AlertChannelBox.SelectedItem    = channels.FirstOrDefault(c => c.Id == _settings.AlertChannelId);
                ConflictChannelBox.SelectedItem = channels.FirstOrDefault(c => c.Id == _settings.ConflictChannelId);

                // A saved channel that's gone (deleted in Discord) would make every send fail.
                if (_settings.AlertEnabled && !string.IsNullOrWhiteSpace(_settings.AlertChannelId)
                    && AlertChannelBox.SelectedItem is null)
                    missing.Add("Raid Alerts");
                // (Conflict channel is hidden for now, so it isn't checked.)
            }

            AlertChannelBox.IsEnabled    = true;
            ConflictChannelBox.IsEnabled = true;

            var found = serverCount is int n
                ? $"{n} server(s), {channels.Count} text channel(s) found."
                : $"{channels.Count} text channel(s) found.";
            LoadStatusText.Text = missing.Count == 0
                ? found
                : $"{found} Your saved {string.Join(" and ", missing)} channel isn't in {guild.Name} " +
                  "any more (deleted?) — pick a new one.";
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
            System.Windows.Media.Color.FromRgb(0x22, 0xC5, 0x5E));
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

    // ── Self-test (release build) ────────────────────────────────────────────

    /// <summary>
    /// Lays out every page without showing the window, so control templates and icons are
    /// built. Called by App's --selftest in the release workflow.
    /// </summary>
    internal void SelfTestLayout()
    {
        var root = (FrameworkElement)Content;
        foreach (UIElement panel in new UIElement[] { DetectionsPanel, SettingsPanel, SetupPanel, OcrPanel })
        {
            DetectionsPanel.Visibility = SettingsPanel.Visibility =
                SetupPanel.Visibility = OcrPanel.Visibility = Visibility.Collapsed;
            panel.Visibility = Visibility.Visible;
            root.Measure(new Size(Width, Height));
            root.Arrange(new Rect(0, 0, Width, Height));
            root.UpdateLayout();
        }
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
