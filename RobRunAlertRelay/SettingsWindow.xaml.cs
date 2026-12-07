using System.Net.Http;
using System.Net.Http.Headers;
using System.Windows;
using System.Windows.Controls;
using RobRunAlertRelay.Models;
using RobRunAlertRelay.Services.Discord;

namespace RobRunAlertRelay;

public partial class SettingsWindow : Window
{
    private readonly AppSettings _settings;
    private List<ChannelInfo> _channels = [];

    public SettingsWindow(AppSettings settings)
    {
        _settings = settings;
        InitializeComponent();

        BotTokenBox.Password         = settings.BotToken;
        AlertEnabledBox.IsChecked    = settings.AlertEnabled;
        ConflictEnabledBox.IsChecked = settings.ConflictEnabled;
        PollIntervalBox.Text         = settings.PollIntervalMs.ToString();

        // If we already have saved channel IDs, show them as placeholders
        // until the user loads servers properly
        if (!string.IsNullOrWhiteSpace(settings.AlertChannelId))
            LoadStatusText.Text = "Servers not loaded — click Load Servers to browse channels. " +
                                  "Existing channel IDs are saved and will continue to work.";
    }

    private async void LoadServers_Click(object sender, RoutedEventArgs e)
    {
        var token = BotTokenBox.Password.Trim();
        if (string.IsNullOrWhiteSpace(token))
        {
            LoadStatusText.Text = "Enter your bot token first.";
            return;
        }

        LoadBtn.IsEnabled    = false;
        LoadStatusText.Text  = "Loading servers…";
        GuildBox.IsEnabled   = false;

        try
        {
            using var tempClient = new DiscordClient(token);
            var guilds = await tempClient.GetGuildsAsync();

            if (guilds.Count == 0)
            {
                LoadStatusText.Text = "Bot is not in any servers. Invite it first (see Setup tab).";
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

        AlertChannelBox.IsEnabled    = false;
        ConflictChannelBox.IsEnabled = false;
        LoadStatusText.Text          = $"Loading channels for {guild.Name}…";

        try
        {
            var token = BotTokenBox.Password.Trim();
            using var tempClient = new DiscordClient(token);
            _channels = await tempClient.GetTextChannelsAsync(guild.Id);

            AlertChannelBox.ItemsSource    = _channels;
            ConflictChannelBox.ItemsSource = _channels;

            // Pre-select previously saved channels by ID
            AlertChannelBox.SelectedItem    = _channels.FirstOrDefault(c => c.Id == _settings.AlertChannelId);
            ConflictChannelBox.SelectedItem = _channels.FirstOrDefault(c => c.Id == _settings.ConflictChannelId);

            AlertChannelBox.IsEnabled    = true;
            ConflictChannelBox.IsEnabled = true;
            LoadStatusText.Text          = $"{_channels.Count} text channel(s) found.";
        }
        catch (Exception ex)
        {
            LoadStatusText.Text = $"Could not load channels: {ex.Message}";
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        _settings.BotToken        = BotTokenBox.Password.Trim();
        _settings.AlertEnabled    = AlertEnabledBox.IsChecked    == true;
        _settings.ConflictEnabled = ConflictEnabledBox.IsChecked == true;

        if (AlertChannelBox.SelectedItem is ChannelInfo alert)
            _settings.AlertChannelId = alert.Id;

        if (ConflictChannelBox.SelectedItem is ChannelInfo conflict)
            _settings.ConflictChannelId = conflict.Id;

        if (int.TryParse(PollIntervalBox.Text, out int ms) && ms >= 100)
            _settings.PollIntervalMs = ms;

        _settings.Save();
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
        => DialogResult = false;
}
