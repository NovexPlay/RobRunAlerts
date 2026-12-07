using RobRunAlertRelay.Services.Capture;

namespace RobRunAlertRelay.Services.Ocr;

public sealed record OcrResult(string Text, float Confidence);

/// <summary>Colour of the chat text being read; the engine keys its preprocessing on it.</summary>
public enum TextColour { Red, Yellow }

public interface IOcrEngine
{
    /// <summary>Runs OCR on a captured chat-region frame.</summary>
    Task<OcrResult> RecogniseAsync(CapturedFrame frame, TextColour colour, CancellationToken ct = default);
}
