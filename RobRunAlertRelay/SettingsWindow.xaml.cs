using System.Windows;
using RobRunAlertRelay.Models;

namespace RobRunAlertRelay;

public partial class SettingsWindow : Window
{
    private readonly AppSettings _settings;

    public SettingsWindow(AppSettings settings)
    {
        _settings = settings;
        InitializeComponent();

        BotTokenBox.Password         = settings.BotToken;
        AlertChannelBox.Text         = settings.AlertChannelId;
        ConflictChannelBox.Text      = settings.ConflictChannelId;
        AlertEnabledBox.IsChecked    = settings.AlertEnabled;
        ConflictEnabledBox.IsChecked = settings.ConflictEnabled;
        PollIntervalBox.Text         = settings.PollIntervalMs.ToString();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        _settings.BotToken          = BotTokenBox.Password.Trim();
        _settings.AlertChannelId    = AlertChannelBox.Text.Trim();
        _settings.ConflictChannelId = ConflictChannelBox.Text.Trim();
        _settings.AlertEnabled      = AlertEnabledBox.IsChecked    == true;
        _settings.ConflictEnabled   = ConflictEnabledBox.IsChecked == true;

        if (int.TryParse(PollIntervalBox.Text, out int ms) && ms >= 100)
            _settings.PollIntervalMs = ms;

        _settings.Save();
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
        => DialogResult = false;
}
