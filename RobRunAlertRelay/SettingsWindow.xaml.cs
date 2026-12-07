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

        BotTokenBox.Password       = settings.BotToken;
        PersonalChannelBox.Text    = settings.PersonalChannelId;
        ClanChannelBox.Text        = settings.ClanChannelId;
        LocationChannelBox.Text    = settings.LocationChannelId;
        PersonalEnabledBox.IsChecked = settings.PersonalEnabled;
        ClanEnabledBox.IsChecked     = settings.ClanEnabled;
        LocationEnabledBox.IsChecked = settings.LocationEnabled;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        _settings.BotToken         = BotTokenBox.Password.Trim();
        _settings.PersonalChannelId = PersonalChannelBox.Text.Trim();
        _settings.ClanChannelId     = ClanChannelBox.Text.Trim();
        _settings.LocationChannelId = LocationChannelBox.Text.Trim();
        _settings.PersonalEnabled   = PersonalEnabledBox.IsChecked == true;
        _settings.ClanEnabled       = ClanEnabledBox.IsChecked     == true;
        _settings.LocationEnabled   = LocationEnabledBox.IsChecked  == true;
        _settings.Save();
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
        => DialogResult = false;
}
