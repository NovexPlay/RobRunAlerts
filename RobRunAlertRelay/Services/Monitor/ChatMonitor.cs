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
        var ocr  = await _ocr.RecogniseAsync(strip, ct);
        var text = ocr.Text?.Trim() ?? string.Empty;
        var col  = isYellow ? "Y" : "R";

        if (string.IsNullOrWhiteSpace(text))
        {
            OcrTextSampled?.Invoke($"({col} {pixelCount}px — no text)");
            return;
        }
        if (text.Length < 10)
        {
            OcrTextSampled?.Invoke($"({col} {pixelCount}px — short) {text}");
            return;
        }

        // Yellow: dedup before classification so every distinct message logs once,
        // including unclassified ones (arrests, join/leave etc.)
        if (isYellow && !_dedup.TryAdd(text))
        {
            OcrTextSampled?.Invoke($"duplicate: {text}");
            return;
        }

        EventType? eventType = isYellow ? ClassifyYellow(text) : ClassifyRed(text);

        if (eventType is null)
        {
            OcrTextSampled?.Invoke(isYellow ? text : $"filtered: {text}");
            return;
        }

        // Red: dedup here (yellow already deduped above)
        if (!isYellow && !_dedup.TryAdd(text))
        {
            OcrTextSampled?.Invoke($"duplicate: {text}");
            return;
        }

        OcrTextSampled?.Invoke(text);

        var ev = new AlarmEvent
        {
            EventType     = eventType.Value,
            RawText       = text,
            OcrConfidence = ocr.Confidence,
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
        // Require a game timestamp (HH:MM) — all chat messages include one.
        // Filters: signs, HUD labels, garbled OCR, single words, all-caps environment text.
        if (!GameTimePattern.IsMatch(text))
            return null;

        return EventType.Alert;
    }

    // Yellow system message classifier — only known types are relayed.
    // Add patterns here as more message types are identified in OCR Debug.
    private static EventType? ClassifyYellow(string text)
    {
        if (text.Contains("Conflict Start", StringComparison.OrdinalIgnoreCase))
            return EventType.Conflict;

        // Other yellow system messages (arrests, join/leave) — visible in OCR Debug, not relayed
        return null;
    }

    private static string ChannelLabel(string name, string fallback)
        => string.IsNullOrWhiteSpace(name) ? fallback : $"#{name}";

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
    }
}
