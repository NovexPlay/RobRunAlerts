using RobRunAlertRelay.Services.Capture;

namespace RobRunAlertRelay.Services.Ocr;

/// <summary>One chat line as read in a single capture.</summary>
/// <param name="IsRed">Most of the line's text pixels are red (otherwise yellow).</param>
public sealed record OcrLine(string Text, float Confidence, bool IsRed);

/// <summary>All chat lines read from one capture, top to bottom.</summary>
public sealed record OcrResult(IReadOnlyList<OcrLine> Lines)
{
    public string Text => string.Join("\n", Lines.Select(l => l.Text));
}

public interface IOcrEngine
{
    /// <summary>Reads every system-message line in a captured chat-region frame.</summary>
    Task<OcrResult> RecogniseAsync(CapturedFrame frame, CancellationToken ct = default);
}
