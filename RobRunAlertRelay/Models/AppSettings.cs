using System.IO;
using System.Text.Json;

namespace RobRunAlertRelay.Models;

public sealed class AppSettings
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "RobRunAlertRelay", "settings.json");

    // ── Discord ──────────────────────────────────────────────────────────────
    public string BotToken            { get; set; } = string.Empty;

    // Alert = red text (generic alarm — covers Personal/Clan/Location until classified)
    public string AlertChannelId      { get; set; } = string.Empty;
    public string AlertChannelName    { get; set; } = string.Empty;
    public bool   AlertEnabled        { get; set; } = true;

    public string ConflictChannelId   { get; set; } = string.Empty;
    public string ConflictChannelName { get; set; } = string.Empty;
    public bool   ConflictEnabled     { get; set; } = true;

    // Future — once message text format is confirmed
    public string PersonalChannelId   { get; set; } = string.Empty;
    public bool   PersonalEnabled     { get; set; } = false;
    public string ClanChannelId       { get; set; } = string.Empty;
    public bool   ClanEnabled         { get; set; } = false;
    public string LocationChannelId   { get; set; } = string.Empty;
    public bool   LocationEnabled     { get; set; } = false;

    // ── Capture ──────────────────────────────────────────────────────────────
    public int   PollIntervalMs       { get; set; } = 2000;
    public float OcrMinConfidence     { get; set; } = 0f;

    // Chat region as fractions of the game window — derived from 4K screenshot.
    // Scales to any resolution automatically.
    public float ChatLeft             { get; set; } = 0.00f;
    public float ChatTop              { get; set; } = 0.38f;
    public float ChatWidth            { get; set; } = 0.22f;
    public float ChatHeight           { get; set; } = 0.25f;

    // ── App behaviour ────────────────────────────────────────────────────────
    public bool MinimizeToTray        { get; set; } = true;
    public bool StartWithWindows      { get; set; } = false;

    // ── Derived ──────────────────────────────────────────────────────────────
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(BotToken) &&
        (!AlertEnabled    || !string.IsNullOrWhiteSpace(AlertChannelId))    &&
        (!ConflictEnabled || !string.IsNullOrWhiteSpace(ConflictChannelId));

    public static AppSettings Load()
    {
        if (!File.Exists(FilePath)) return new AppSettings();
        try
        {
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath))
                   ?? new AppSettings();
        }
        catch { return new AppSettings(); }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath,
            JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
