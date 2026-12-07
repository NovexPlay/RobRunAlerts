namespace RobRunAlertRelay.Services.Capture;

/// <summary>Raw BGRA frame from the game window's chat region.</summary>
public sealed record CapturedFrame(byte[] Data, int Width, int Height)
{
    /// <summary>Local time of capture; names saved capture files and tags OCR reads.</summary>
    public DateTime CapturedAt { get; init; } = DateTime.Now;

    /// <summary>Returns a new frame containing only the given row range (inclusive), with padding.</summary>
    public CapturedFrame CropRows(int minY, int maxY)
    {
        int top    = Math.Max(0, minY - 4);
        int bottom = Math.Min(Height - 1, maxY + 4);
        int h      = bottom - top + 1;
        int stride = Width * 4;
        var cropped = new byte[stride * h];
        Buffer.BlockCopy(Data, top * stride, cropped, 0, stride * h);
        return new CapturedFrame(cropped, Width, h) { CapturedAt = CapturedAt };
    }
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
