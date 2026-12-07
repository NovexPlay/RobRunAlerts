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
    public int   PollIntervalMs       { get; set; } = 5000;
    // OCR Debug toggle: save each capture the OCR analyses (when its text changes).
    public bool  SaveOcrCaptures      { get; set; } = false;

    // Chat region as fractions of the game window — calibrated from 4K captures.
    // Chat sits in the bottom-left; top=0.69 starts just above the first chat line.
    // Measured from saved captures: left edge 8 px before the timestamps (x=73 of 3840),
    // bottom 9 px below the lowest glyph of the newest line (y=1798 of 2160), above the
    // chat's enter-key button. Don't go tighter: a line touching the edge is dropped.
    public float ChatLeft             { get; set; } = 0.0191f;
    public float ChatTop              { get; set; } = 0.69f;
    public float ChatWidth            { get; set; } = 0.2308f;
    public float ChatHeight           { get; set; } = 0.1426f;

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
            var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath))
                    ?? new AppSettings();
            // Migrate old capture region (was pointing at game world, not chat box)
            if (s.ChatTop == 0.38f)
            {
                s.ChatTop    = 0.69f;
                s.ChatWidth  = 0.25f;
                s.ChatHeight = 0.20f;
                s.Save();
            }
            // Migrate earlier default regions to the current calibrated one
            if (s.ChatTop == 0.69f &&
                ((s.ChatLeft == 0.00f   && s.ChatWidth == 0.25f   && s.ChatHeight == 0.20f) ||
                 (s.ChatLeft == 0.0156f && s.ChatWidth == 0.2344f && s.ChatHeight == 0.152f)))
            {
                s.ChatLeft   = 0.0191f;
                s.ChatWidth  = 0.2308f;
                s.ChatHeight = 0.1426f;
                s.Save();
            }
            return s;
        }
        catch
        {
            // Unreadable file: keep a copy before defaults are used, otherwise the next
            // auto-save would overwrite the user's bot token and channels.
            try { File.Copy(FilePath, FilePath + ".bad", overwrite: true); } catch { }
            return new AppSettings();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath,
            JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
