// Windows Runtime OCR engine (Windows.Media.Ocr.OcrEngine).
// High-quality, offline, ships with Windows — no installation required.
// Benchmarked against Tesseract once Phase 1 fixtures are available.
//
// TODO: implement once real ROB RUN chat screenshots are available for benchmarking.
//
// Implementation outline:
//   1. OcrEngine.TryCreateFromLanguage(OcrLanguage) — select game language.
//   2. Convert CapturedFrame BGRA bytes → Windows.Graphics.Imaging.SoftwareBitmap.
//   3. await engine.RecognizeAsync(softwareBitmap).
//   4. Concatenate OcrLine.Text values; derive confidence from word confidences.

using RobRunAlertRelay.Services.Capture;

namespace RobRunAlertRelay.Services.Ocr;

public sealed class WindowsOcrEngine : IOcrEngine
{
    // TODO: make language configurable once game localisation is confirmed (TBD-09)
    private const string OcrLanguageTag = "en-US";

    public Task<OcrResult> RecogniseAsync(CapturedFrame frame, CancellationToken ct = default)
    {
        // TODO: implement Windows.Media.Ocr recognition
        throw new NotImplementedException(
            "Windows OCR not yet implemented. " +
            "Waiting for Phase 1 chat screenshots to benchmark OCR options.");
    }
}
