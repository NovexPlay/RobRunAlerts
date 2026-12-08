using System.Text.RegularExpressions;
using RobRunRaidAlerts.Models;
using RobRunRaidAlerts.Services.Capture;
using RobRunRaidAlerts.Services.Dedup;
using RobRunRaidAlerts.Services.Discord;
using RobRunRaidAlerts.Services.Ocr;
using RobRunRaidAlerts.Services.Parser;

namespace RobRunRaidAlerts.Services.Monitor;

public sealed class ChatMonitor : IDisposable
{
    private readonly ICaptureService _capture;
    private readonly IOcrEngine      _ocr;
    // Reads of the same chat line are compared across captures.
    private readonly LineConsensus   _lines = new();
    private readonly DiscordClient   _discord;
    private readonly AppSettings     _settings;

    private CancellationTokenSource? _cts;
    private bool? _gameFound;   // last value raised, so the UI is only told about changes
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
                    SetGameFound(false);
                    await Task.Delay(2000, ct);
                    continue;
                }
                SetGameFound(true);

                // One OCR pass reads every system-message line, whatever its colour.
                // Every capture is fed to the tracker, even with no lines, so lines
                // that left the screen are settled.
                var ocr = await _ocr.RecogniseAsync(frame, ct);
                foreach (var line in _lines.AddCapture(ocr.Lines, frame.CapturedAt))
                    await HandleConfirmedAsync(line, ct);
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

    private void SetGameFound(bool found)
    {
        if (_gameFound == found) return;
        _gameFound = found;
        GameWindowFound?.Invoke(found);
    }

    private async Task SendToDiscordAsync(AlarmEvent ev, CancellationToken ct)
    {
        var (channelId, label) = ev.EventType switch
        {
            EventType.Alert    => (_settings.AlertEnabled    ? _settings.AlertChannelId    : null,
                                   ChannelLabel(_settings.AlertChannelName,    "Raid Alerts")),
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

    private async Task HandleConfirmedAsync(ConfirmedLine line, CancellationToken ct)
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

        // Red lines and lines containing "raid" are alerts; nothing else is sent
        // (see MessageClassifier).
        EventType? eventType = MessageClassifier.Classify(text, line.IsRed);

        // Agreed text first, then each capture's raw read on its own line for comparison,
        // tagged with its capture time (matches the capture file name; Debug switch).
        OcrTextSampled?.Invoke((eventType is null ? "" : $"[{TypeLabel(eventType.Value)}] ") + text + reads);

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

    // "22:15 WEEDZ was arrested!" or "Looty Bay Chat".
    private static readonly Regex ChatLineFormat = new(
        @"^(\d{1,2}:\d{2}\s+\S.*|\S.*Chat)$", RegexOptions.Compiled);

    private static string TypeLabel(EventType type) => type == EventType.Alert ? "Raid Alerts" : type.ToString();

    private static string ChannelLabel(string name, string fallback)
        => string.IsNullOrWhiteSpace(name) ? fallback : $"#{name}";

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _capture.Dispose();   // frees the cached GDI bitmaps (safe mid-capture: it locks)
    }
}
