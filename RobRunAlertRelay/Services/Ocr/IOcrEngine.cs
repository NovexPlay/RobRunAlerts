using RobRunAlertRelay.Services.Capture;

namespace RobRunAlertRelay.Services.Ocr;

/// <summary>One chat line as read in a single capture.</summary>
public sealed record OcrLine(string Text, float Confidence);

/// <summary>All chat lines read from one capture, top to bottom.</summary>
public sealed record OcrResult(IReadOnlyList<OcrLine> Lines)
{
    public string Text => string.Join("\n", Lines.Select(l => l.Text));
}

/// <summary>Colour of the chat text being read; the engine keys its preprocessing on it.</summary>
public enum TextColour { Red, Yellow }

public interface IOcrEngine
{
    /// <summary>Runs OCR on a captured chat-region frame.</summary>
    Task<OcrResult> RecogniseAsync(CapturedFrame frame, TextColour colour, CancellationToken ct = default);
}
