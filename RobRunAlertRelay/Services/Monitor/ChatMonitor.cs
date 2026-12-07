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
    private readonly DedupCache      _dedup;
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
        DedupCache dedup,
        DiscordClient discord,
        AppSettings settings)
    {
        _capture  = capture;
        _ocr      = ocr;
        _dedup    = dedup;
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
                if (!colours.HasRed && !colours.HasYellow)
                {
                    await Task.Delay(_settings.PollIntervalMs, ct);
                    continue;
                }

                // Process each colour type independently so both can fire in one cycle
                if (colours.HasRed)
                    await ProcessColourAsync(
                        frame.CropRows(colours.RedMinY, colours.RedMaxY),
                        isYellow: false, colours.RedCount, ct);

                if (colours.HasYellow)
                    await ProcessColourAsync(
                        frame.CropRows(colours.YellowMinY, colours.YellowMaxY),
                        isYellow: true, colours.YellowCount, ct);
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

    private async Task ProcessColourAsync(CapturedFrame strip, bool isYellow, int pixelCount, CancellationToken ct)
    {
        var ocr = await _ocr.RecogniseAsync(strip, isYellow ? TextColour.Yellow : TextColour.Red, ct);

        // Each chat line is handled on its own. Deduping the whole block meant one
        // misread character in any line made every visible line log again.
        var lines = (ocr.Text ?? string.Empty)
            .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        foreach (var line in lines)
            await ProcessLineAsync(line, isYellow, ocr.Confidence, ct);
    }

    private async Task ProcessLineAsync(string text, bool isYellow, float confidence, CancellationToken ct)
    {
        // "Looty Bay Chat" is 14 chars; shorter reads are almost always scenery noise.
        if (text.Length < 8)
            return;

        // Already-visible lines are re-read every poll. Not logged: with per-line dedup
        // that would print every on-screen line twice a second.
        if (!_dedup.TryAdd(text))
            return;

        EventType? eventType = isYellow ? ClassifyYellow(text) : ClassifyRed(text);

        if (eventType is null)
        {
            OcrTextSampled?.Invoke(isYellow ? text : $"filtered: {text}");
            return;
        }

        OcrTextSampled?.Invoke(text);

        var ev = new AlarmEvent
        {
            EventType     = eventType.Value,
            RawText       = text,
            OcrConfidence = confidence,
            ObservedAtUtc = DateTime.UtcNow
        };

        await SendToDiscordAsync(ev, ct);
    }

    // Red alert classifier — text must look like a game chat message.
    // Environmental red text (signs, HUD elements, OCR noise) has no timestamp.
    // Add specific raid/alert patterns here as exact message text is confirmed in OCR Debug.
    private static readonly Regex GameTimePattern = new(@"\b\d{1,2}:\d{2}\b", RegexOptions.Compiled);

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
