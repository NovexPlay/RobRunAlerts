using System.Text.RegularExpressions;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;
using RobRunAlertRelay.Services.Capture;

namespace RobRunAlertRelay.Services.Ocr;

public sealed partial class WindowsOcrEngine : IOcrEngine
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

    public async Task<OcrResult> RecogniseAsync(CapturedFrame frame, TextColour colour, CancellationToken ct = default)
    {
        var bitmap = await FrameToSoftwareBitmapAsync(frame);
        var result = await _engine.RecognizeAsync(bitmap).AsTask(ct);

        // Windows OCR splits each chat line into two OcrLine objects: the timestamp
        // (left column) and the message text (right column). Re-join them by grouping
        // lines with similar Y positions, then sorting each group left→right by X.
        // Bucket size ≈ line height at 4× scale (~72px); 65px gives margin for short names.
        const int bucketPx = 65;
        var text = string.Join("\n",
            result.Lines
                .Where(l => l.Words.Count > 0)
                .OrderBy(l => l.Words[0].BoundingRect.Y)
                .GroupBy(l => (int)(l.Words[0].BoundingRect.Y / bucketPx))
                .OrderBy(g => g.Key)
                .Select(g => string.Join(" ",
                    g.OrderBy(l => l.Words[0].BoundingRect.X).Select(l => l.Text))));

        // OCR frequently misreads the colon in "HH:MM" timestamps as ".", "•", etc.
        // Fix any line that starts with two digits, junk, two digits — e.g. "21.•03" → "21:03".
        text = TimestampSeparator().Replace(text, "$1:$2");

        var lines = text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(t => new OcrLine(t, 1f)).ToList();
        return new OcrResult(lines);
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
        // Game chat text is ~15-18px; 4× brings it to ~60-72px for better character separation.
        var transform = new BitmapTransform
        {
            ScaledWidth       = (uint)(frame.Width  * 4),
            ScaledHeight      = (uint)(frame.Height * 4),
            InterpolationMode = BitmapInterpolationMode.Fant
        };
        return await decoder.GetSoftwareBitmapAsync(
            BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied,
            transform,
            ExifOrientationMode.IgnoreExifOrientation,
            ColorManagementMode.DoNotColorManage);
    }

    // Matches a mangled timestamp at the start of a line: two digits, 1-3 non-digit/colon
    // characters, two digits — e.g. "21.•03" or "21. 03". Captured groups restore as "21:03".
    [GeneratedRegex(@"(?m)^(\d{2})[^\d:]{1,3}(\d{2})\b")]
    private static partial Regex TimestampSeparator();
}
