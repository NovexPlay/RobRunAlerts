using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;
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
        var bitmap = await FrameToSoftwareBitmapAsync(frame);
        var result = await _engine.RecognizeAsync(bitmap).AsTask(ct);

        var text = string.Join("\n", result.Lines.Select(l => l.Text));
        float confidence = string.IsNullOrWhiteSpace(text) ? 0f : 1f;

        return new OcrResult(text, confidence);
    }

    private static async Task<SoftwareBitmap> FrameToSoftwareBitmapAsync(CapturedFrame frame)
    {
        // Use BitmapEncoder to avoid IMemoryBufferByteAccess COM QI issues in .NET 8
        using var stream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.BmpEncoderId, stream);

        encoder.SetPixelData(
            BitmapPixelFormat.Bgra8,
            BitmapAlphaMode.Premultiplied,
            (uint)frame.Width,
            (uint)frame.Height,
            96, 96,
            frame.Data);

        await encoder.FlushAsync();
        stream.Seek(0);

        var decoder = await BitmapDecoder.CreateAsync(stream);

        // Scale up before OCR — Windows OCR needs ~40px font height for reliable reads.
        // Game chat text is ~15-18px; 3× brings it to ~45-54px.
        var transform = new BitmapTransform
        {
            ScaledWidth       = (uint)(frame.Width  * 3),
            ScaledHeight      = (uint)(frame.Height * 3),
            InterpolationMode = BitmapInterpolationMode.Fant
        };
        return await decoder.GetSoftwareBitmapAsync(
            BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied,
            transform,
            ExifOrientationMode.IgnoreExifOrientation,
            ColorManagementMode.DoNotColorManage);
    }
}
