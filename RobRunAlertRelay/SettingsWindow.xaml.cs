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

        BotTokenBox.Password          = settings.BotToken;
        PersonalChannelBox.Text       = settings.PersonalChannelId;
        ClanChannelBox.Text           = settings.ClanChannelId;
        LocationChannelBox.Text       = settings.LocationChannelId;
        ConflictChannelBox.Text       = settings.ConflictChannelId;
        PersonalEnabledBox.IsChecked  = settings.PersonalEnabled;
        ClanEnabledBox.IsChecked      = settings.ClanEnabled;
        LocationEnabledBox.IsChecked  = settings.LocationEnabled;
        ConflictEnabledBox.IsChecked  = settings.ConflictEnabled;
        PollIntervalBox.Text          = settings.PollIntervalMs.ToString();
        OcrConfidenceBox.Text         = settings.OcrMinConfidence.ToString("0.00");
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        _settings.BotToken           = BotTokenBox.Password.Trim();
        _settings.PersonalChannelId  = PersonalChannelBox.Text.Trim();
        _settings.ClanChannelId      = ClanChannelBox.Text.Trim();
        _settings.LocationChannelId  = LocationChannelBox.Text.Trim();
        _settings.ConflictChannelId  = ConflictChannelBox.Text.Trim();
        _settings.PersonalEnabled    = PersonalEnabledBox.IsChecked  == true;
        _settings.ClanEnabled        = ClanEnabledBox.IsChecked      == true;
        _settings.LocationEnabled    = LocationEnabledBox.IsChecked   == true;
        _settings.ConflictEnabled    = ConflictEnabledBox.IsChecked   == true;

        if (int.TryParse(PollIntervalBox.Text, out int ms) && ms >= 100)
            _settings.PollIntervalMs = ms;

        if (float.TryParse(OcrConfidenceBox.Text, out float conf) && conf is >= 0f and <= 1f)
            _settings.OcrMinConfidence = conf;

        _settings.Save();
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
        => DialogResult = false;
}
