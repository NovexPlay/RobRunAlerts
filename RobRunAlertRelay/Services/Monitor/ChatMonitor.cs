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

                // Fast colour scan — skip OCR entirely when no alert colours present
                var colours = ColorDetector.Scan(frame);
                if (!colours.HasRed && !colours.HasYellow)
                {
                    await Task.Delay(_settings.PollIntervalMs, ct);
                    continue;
                }

                // Colour detected — run OCR to get the message text
                var ocr = await _ocr.RecogniseAsync(frame, ct);
                OcrTextSampled?.Invoke(ocr.Text);

                if (string.IsNullOrWhiteSpace(ocr.Text))
                {
                    await Task.Delay(_settings.PollIntervalMs, ct);
                    continue;
                }

                // Classify: yellow messages are system messages — only known types get relayed.
                // Red messages (raids/alerts) are always relayed in full.
                EventType? eventType = null;
                if (colours.HasYellow)
                    eventType = ClassifyYellow(ocr.Text);
                else if (colours.HasRed)
                    eventType = EventType.Alert;

                if (eventType is null)
                {
                    // Unknown yellow system message — visible in OCR Debug, not relayed
                    await Task.Delay(_settings.PollIntervalMs, ct);
                    continue;
                }

                // Dedup on OCR text — same message stays in chat across many frames
                if (!_dedup.TryAdd(ocr.Text))
                {
                    await Task.Delay(_settings.PollIntervalMs, ct);
                    continue;
                }

                var ev = new AlarmEvent
                {
                    EventType     = eventType.Value,
                    RawText       = ocr.Text,
                    OcrConfidence = ocr.Confidence,
                    ObservedAtUtc = DateTime.UtcNow
                };

                await SendToDiscordAsync(ev, ct);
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

    // Yellow system message classifier — only known message types are relayed.
    // Add patterns here as new message types are discovered in the OCR Debug tab.
    private static EventType? ClassifyYellow(string text)
    {
        if (text.Contains("Conflict Start", StringComparison.OrdinalIgnoreCase))
            return EventType.Conflict;

        // Known yellow messages we intentionally ignore:
        // - arrests ("has been arrested")
        // - join/leave notifications
        // Any other yellow message → null (not relayed)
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
