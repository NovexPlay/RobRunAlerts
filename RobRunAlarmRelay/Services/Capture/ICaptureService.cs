namespace RobRunAlarmRelay.Services.Capture;

/// <summary>Raw BGRA frame from the game window's chat region.</summary>
public sealed record CapturedFrame(byte[] Data, int Width, int Height)
{
    /// <summary>Local time of capture; names saved capture files and tags OCR reads.</summary>
    public DateTime CapturedAt { get; init; } = DateTime.Now;
}

public interface ICaptureService : IDisposable
{
    bool IsGameWindowFound { get; }
    string? DetectedProfile { get; }

    /// <summary>
    /// Captures and crops the chat region for the detected window profile.
    /// Returns null if the game window is not present or the profile is unsupported.
    /// </summary>
    Task<CapturedFrame?> CaptureAsync(CancellationToken ct = default);
}
