using RobRunAlertRelay.Services.Capture;

namespace RobRunAlertRelay.Services.Ocr;

public sealed record OcrResult(string Text, float Confidence);

public interface IOcrEngine
{
    /// <summary>Runs OCR on a captured chat-region frame.</summary>
    Task<OcrResult> RecogniseAsync(CapturedFrame frame, CancellationToken ct = default);
}
