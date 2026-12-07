using System.Text.RegularExpressions;
using RobRunAlertRelay.Models;
using RobRunAlertRelay.Services.Capture;
using RobRunAlertRelay.Services.Dedup;
using RobRunAlertRelay.Services.Detection;
using RobRunAlertRelay.Services.Discord;
using RobRunAlertRelay.Services.Ocr;

namespace RobRunAlertRelay.Services.Monitor;

public sealed class ChatMonitor : IDisposable
{
    private readonly ICaptureService _capture;
    private readonly IOcrEngine      _ocr;
    // One per colour: reads of the same line are compared across captures.
    private readonly LineConsensus   _redLines    = new();
    private readonly LineConsensus   _yellowLines = new();
    private readonly DiscordClient   _discord;
    private readonly AppSettings     _settings;

    private CancellationTokenSource? _cts;
    private Task? _task;

    public bool IsRunning => _task is { IsCompleted: false };

    public event Action<DetectionRecord>? DetectionRecorded;
    public event Action<string>?          StatusChanged;
    public event Action<string>?          OcrTextSampled;
    public event Action<bool>?            GameWindowFound;

    public ChatMonitor(
        ICaptureService capture,
        IOcrEngine ocr,
        DiscordClient discord,
        AppSettings settings)
    {
        _capture  = capture;
        _ocr      = ocr;
        _discord  = discord;
        _settings = settings;
    }

    public void Start()
    {
        if (IsRunning) return;
        _cts  = new CancellationTokenSource();
        _task = RunAsync(_cts.Token);
        StatusChanged?.Invoke("Monitoring started.");
    }

    public async Task StopAsync()
    {
        _cts?.Cancel();
        if (_task != null)
            try { await _task; } catch (OperationCanceledException) { }
        StatusChanged?.Invoke("Monitoring stopped.");
    }

    private async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var frame = await _capture.CaptureAsync(ct);
                if (frame is null)
                {
                    GameWindowFound?.Invoke(false);
                    await Task.Delay(2000, ct);
                    continue;
                }
                GameWindowFound?.Invoke(true);

                // Fast colour scan — also records which rows contain each colour
                var colours = ColorDetector.Scan(frame);

                // Every capture is fed to both trackers, even with no text, so lines
                // that left the screen are settled.
                var redReads = colours.HasRed
                    ? (await _ocr.RecogniseAsync(frame.CropRows(colours.RedMinY, colours.RedMaxY), TextColour.Red, ct)).Lines
                    : Array.Empty<OcrLine>();
                var yellowReads = colours.HasYellow
                    ? (await _ocr.RecogniseAsync(frame.CropRows(colours.YellowMinY, colours.YellowMaxY), TextColour.Yellow, ct)).Lines
                    : Array.Empty<OcrLine>();

                foreach (var line in _redLines.AddCapture(redReads, frame.CapturedAt))
                    await HandleConfirmedAsync(line, isYellow: false, ct);
                foreach (var line in _yellowLines.AddCapture(yellowReads, frame.CapturedAt))
                    await HandleConfirmedAsync(line, isYellow: true, ct);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                StatusChanged?.Invoke($"Error: {ex.Message}");
                await Task.Delay(2000, ct);
            }

            await Task.Delay(_settings.PollIntervalMs, ct);
        }
    }

    private async Task SendToDiscordAsync(AlarmEvent ev, CancellationToken ct)
    {
        var (channelId, label) = ev.EventType switch
        {
            EventType.Alert    => (_settings.AlertEnabled    ? _settings.AlertChannelId    : null,
                                   ChannelLabel(_settings.AlertChannelName,    "Alert")),
            EventType.Conflict => (_settings.ConflictEnabled ? _settings.ConflictChannelId : null,
                                   ChannelLabel(_settings.ConflictChannelName, "Conflict")),
            EventType.Personal => (_settings.PersonalEnabled ? _settings.PersonalChannelId : null, "Personal"),
            EventType.Clan     => (_settings.ClanEnabled     ? _settings.ClanChannelId     : null, "Clan"),
            EventType.Location => (_settings.LocationEnabled ? _settings.LocationChannelId : null, "Location"),
            _                  => (null, "—")
        };

        if (string.IsNullOrWhiteSpace(channelId))
        {
            DetectionRecorded?.Invoke(DetectionRecord.FromEvent(ev, "No channel configured", success: false));
            return;
        }

        bool success;
        try
        {
            await _discord.SendMessageAsync(channelId, MessageFormatter.Format(ev), ct);
            StatusChanged?.Invoke($"Alert sent: {ev.EventType}");
            success = true;
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke($"Discord send failed: {ex.Message}");
            success = false;
        }

        DetectionRecorded?.Invoke(DetectionRecord.FromEvent(ev, label, success));
    }

    private async Task HandleConfirmedAsync(ConfirmedLine line, bool isYellow, CancellationToken ct)
    {
        var text = line.Text;
        var reads = string.Concat(line.Reads.Select(r => $"\n    {r.CapturedAt:HH:mm:ss.fff}  {r.Text}"));

        // Every system line is "HH:MM <message>" or "<Name> Chat". Anything else is a
        // misread (OCR can repeat the same garbage when the scenery behind it is static),
        // so it is shown for diagnosis but never classified or relayed.
        if (!ChatLineFormat.IsMatch(text))
        {
            OcrTextSampled?.Invoke("unreadable: " + text + reads);
            return;
        }

        EventType? eventType = isYellow ? ClassifyYellow(text) : ClassifyRed(text);

        // Agreed text first, then each capture's raw read on its own line for comparison,
        // tagged with its capture time (matches the file name when Save captures is on).
        OcrTextSampled?.Invoke((eventType is null && !isYellow ? "filtered: " : "") + text + reads);

        if (eventType is null)
            return;

        var ev = new AlarmEvent
        {
            EventType     = eventType.Value,
            RawText       = text,
            OcrConfidence = line.Confidence,
            ObservedAtUtc = DateTime.UtcNow
        };

        await SendToDiscordAsync(ev, ct);
    }

    // Red alert classifier — text must look like a game chat message.
    // Environmental red text (signs, HUD elements, OCR noise) has no timestamp.
    // Add specific raid/alert patterns here as exact message text is confirmed in OCR Debug.
    private static readonly Regex GameTimePattern = new(@"\b\d{1,2}:\d{2}\b", RegexOptions.Compiled);

    // "22:15 WEEDZ was arrested!" or "Looty Bay Chat".
    private static readonly Regex ChatLineFormat = new(
        @"^(\d{1,2}:\d{2}\s+\S.*|\S.*Chat)$", RegexOptions.Compiled);

    private static EventType? ClassifyRed(string text)
    {
        // OCR calibration phase — no Discord relay yet.
        // Patterns will be added once exact message text is confirmed in OCR Debug.
        return null;
    }

    // Yellow system message classifier — no Discord relay yet.
    // Patterns will be added once exact message text is confirmed in OCR Debug.
    private static EventType? ClassifyYellow(string text) => null;

    private static string ChannelLabel(string name, string fallback)
        => string.IsNullOrWhiteSpace(name) ? fallback : $"#{name}";

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
    }
}
