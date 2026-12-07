using RobRunAlertRelay.Models;
using RobRunAlertRelay.Services.Capture;
using RobRunAlertRelay.Services.Dedup;
using RobRunAlertRelay.Services.Discord;
using RobRunAlertRelay.Services.Ocr;
using RobRunAlertRelay.Services.Parser;

namespace RobRunAlertRelay.Services.Monitor;

public sealed class ChatMonitor : IDisposable
{
    private readonly ICaptureService _capture;
    private readonly IOcrEngine      _ocr;
    private readonly IEventParser    _parser;
    private readonly DedupCache      _dedup;
    private readonly DiscordClient   _discord;
    private readonly AppSettings     _settings;

    private CancellationTokenSource? _cts;
    private Task? _task;

    public bool IsRunning => _task is { IsCompleted: false };

    public event Action<AlarmEvent>? EventDetected;
    public event Action<string>?     StatusChanged;
    public event Action<string>?     OcrTextSampled;

    public ChatMonitor(
        ICaptureService capture,
        IOcrEngine ocr,
        IEventParser parser,
        DedupCache dedup,
        DiscordClient discord,
        AppSettings settings)
    {
        _capture  = capture;
        _ocr      = ocr;
        _parser   = parser;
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
                    StatusChanged?.Invoke("Game window not found — waiting...");
                    await Task.Delay(2000, ct);
                    continue;
                }

                var ocr = await _ocr.RecogniseAsync(frame, ct);

                // Broadcast raw OCR text for the debug preview panel
                if (!string.IsNullOrWhiteSpace(ocr.Text))
                    OcrTextSampled?.Invoke(ocr.Text);

                if (ocr.Confidence < _settings.OcrMinConfidence)
                {
                    await Task.Delay(_settings.PollIntervalMs, ct);
                    continue;
                }

                var parsed = _parser.Parse(ocr.Text);
                if (parsed is null || parsed.EventType == EventType.Unclassified)
                {
                    await Task.Delay(_settings.PollIntervalMs, ct);
                    continue;
                }

                if (!_dedup.TryAdd(parsed))
                {
                    await Task.Delay(_settings.PollIntervalMs, ct);
                    continue;
                }

                var ev = parsed.ToAlarmEvent();
                EventDetected?.Invoke(ev);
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
        var channelId = ev.EventType switch
        {
            EventType.Personal => _settings.PersonalEnabled ? _settings.PersonalChannelId : null,
            EventType.Clan     => _settings.ClanEnabled     ? _settings.ClanChannelId     : null,
            EventType.Location => _settings.LocationEnabled ? _settings.LocationChannelId : null,
            EventType.Conflict => _settings.ConflictEnabled ? _settings.ConflictChannelId : null,
            _                  => null
        };

        if (string.IsNullOrWhiteSpace(channelId)) return;

        try
        {
            await _discord.SendMessageAsync(channelId, MessageFormatter.Format(ev), ct);
            StatusChanged?.Invoke($"Alert sent: {ev.EventType}");
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke($"Discord send failed: {ex.Message}");
        }
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
    }
}
