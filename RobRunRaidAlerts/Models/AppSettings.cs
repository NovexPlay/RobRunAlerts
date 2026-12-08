using System.IO;
using System.Text.Json;

namespace RobRunRaidAlerts.Models;

public sealed class AppSettings
{
    /// <summary>%LOCALAPPDATA%\RobRunRaidAlerts — settings and OCR captures.</summary>
    public static readonly string DataDir = GetDataDir();

    private static readonly string FilePath = Path.Combine(DataDir, "settings.json");

    // Earlier names of the app ("Alert Relay", "Alarm Relay", "Rob Run Alerts"; until 2026-12): move the
    // newest existing old folder over once so settings (bot token, channels, capture
    // region) and captures are kept.
    private static string GetDataDir()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var dir  = Path.Combine(root, "RobRunRaidAlerts");
        foreach (var oldName in new[] { "RobRunAlerts", "RobRunAlarmRelay", "RobRunAlertRelay" })
        {
            var oldDir = Path.Combine(root, oldName);
            try
            {
                if (!Directory.Exists(dir) && Directory.Exists(oldDir))
                    Directory.Move(oldDir, dir);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return dir;
    }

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

    // ── Window ───────────────────────────────────────────────────────────────
    public bool  SidebarCollapsed     { get; set; } = false;

    // ── Capture ──────────────────────────────────────────────────────────────
    public int   PollIntervalMs       { get; set; } = 5000;
    // OCR Debug switch ("Debug" in the UI): while on, the OCR Debug log is recorded and each
    // capture the OCR analyses is saved (when its text changes) — in the background too,
    // whether or not the tab is open. Off on first launch; once switched, the setting is
    // remembered across restarts. Name kept so existing settings files still load.
    public bool  SaveOcrCaptures      { get; set; } = false;

    // Chat region as fractions of the game window — calibrated from 4K captures.
    // Chat sits in the bottom-left; top=0.69 starts just above the first chat line.
    // Measured from saved captures (4K): left edge 8 px before the timestamps (x=73),
    // top 9 px above the 6th (oldest visible) line (y=1523), bottom 9 px below the
    // newest line (y=1798), above the enter-key button. Don't go tighter: a line
    // touching the edge is dropped. With a party member bar showing, the chat sits
    // ~113 px higher and its top lines fall outside — fine, because new messages
    // always appear on the bottom line, which stays inside.
    public float ChatLeft             { get; set; } = 0.0191f;
    public float ChatTop              { get; set; } = 0.7051f;
    public float ChatWidth            { get; set; } = 0.2308f;
    public float ChatHeight           { get; set; } = 0.1274f;

    // ── Derived ──────────────────────────────────────────────────────────────
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(BotToken) &&
        (!AlertEnabled    || !string.IsNullOrWhiteSpace(AlertChannelId));
    // Conflict channel is hidden in the UI for now (2026-12-08), so it can't block setup.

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
                ((s.ChatLeft == 0.00f   && s.ChatWidth == 0.25f   && s.ChatHeight == 0.20f)  ||
                 (s.ChatLeft == 0.0156f && s.ChatWidth == 0.2344f && s.ChatHeight == 0.152f) ||
                 (s.ChatLeft == 0.0191f && s.ChatWidth == 0.2308f && s.ChatHeight == 0.1426f)))
            {
                s.ChatLeft   = 0.0191f;
                s.ChatTop    = 0.7051f;
                s.ChatWidth  = 0.2308f;
                s.ChatHeight = 0.1274f;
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
