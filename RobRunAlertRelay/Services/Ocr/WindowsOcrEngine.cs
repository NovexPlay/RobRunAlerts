using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using RobRunAlertRelay.Services.Capture;

namespace RobRunAlertRelay.Services.Ocr;

public sealed class WindowsOcrEngine : IOcrEngine
{
    private readonly OcrEngine _engine;

    public WindowsOcrEngine()
    {
        var language = new Language("en-US");
        _engine = OcrEngine.TryCreateFromLanguage(language)
                  ?? OcrEngine.TryCreateFromUserProfileLanguages()
                  ?? throw new InvalidOperationException(
                      "No OCR language pack available. Install English from Windows language settings.");
    }

    public async Task<OcrResult> RecogniseAsync(CapturedFrame frame, CancellationToken ct = default)
    {
        var bitmap = FrameToSoftwareBitmap(frame);
        var result = await _engine.RecognizeAsync(bitmap).AsTask(ct);

        // Collect all recognised text lines
        var text = string.Join("\n", result.Lines.Select(l => l.Text));

        // Average word confidence — Windows OCR gives per-word bounding rects but no
        // explicit float confidence; use line count as a proxy (empty → 0, any text → 1)
        float confidence = string.IsNullOrWhiteSpace(text) ? 0f : 1f;

        return new OcrResult(text, confidence);
    }

    private static SoftwareBitmap FrameToSoftwareBitmap(CapturedFrame frame)
    {
        var bitmap = new SoftwareBitmap(
            BitmapPixelFormat.Bgra8, frame.Width, frame.Height, BitmapAlphaMode.Premultiplied);

        using var buffer = bitmap.LockBuffer(BitmapBufferAccessMode.Write);
        using var reference = buffer.CreateReference();

        unsafe
        {
            ((IMemoryBufferByteAccess)reference).GetBuffer(out byte* dst, out uint capacity);
            fixed (byte* src = frame.Data)
                Buffer.MemoryCopy(src, dst, capacity, Math.Min((uint)frame.Data.Length, capacity));
        }

        return bitmap;
    }
}

[ComImport]
[Guid("5b0d3235-4dba-4d44-865e-8f1d0ef4f5e0")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
unsafe interface IMemoryBufferByteAccess
{
    void GetBuffer(out byte* buffer, out uint capacity);
}
