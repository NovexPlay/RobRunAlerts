using Tesseract;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using RobRunAlertRelay.Services.Capture;

namespace RobRunAlertRelay.Services.Ocr;

public sealed class TesseractOcrEngine : IOcrEngine, IDisposable
{
    private readonly TesseractEngine _engine;

    public TesseractOcrEngine()
    {
        var tessDataPath = Path.Combine(AppContext.BaseDirectory, "tessdata");
        try
        {
            _engine = new TesseractEngine(tessDataPath, "eng", EngineMode.LstmOnly);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"Tesseract init failed. Download eng.traineddata from " +
                $"https://github.com/tesseract-ocr/tessdata_best and place it in: {tessDataPath}", ex);
        }
    }

    public async Task<OcrResult> RecogniseAsync(CapturedFrame frame, CancellationToken ct = default)
    {
        var pixBytes = await PreprocessAsync(frame);

        return await Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            using var pix  = Pix.LoadFromMemory(pixBytes);
            using var page = _engine.Process(pix, PageSegMode.SparseText);
            var text = (page.GetText() ?? string.Empty).Trim().TrimEnd('\f');
            float conf = string.IsNullOrWhiteSpace(text) ? 0f : page.GetMeanConfidence();
            return new OcrResult(text, conf);
        }, ct);
    }

    private static async Task<byte[]> PreprocessAsync(CapturedFrame frame)
    {
        var src = frame.Data;
        int w = frame.Width, h = frame.Height;

        // Threshold + invert: use max(R,G,B) so white/yellow/red text all survive.
        // Bright pixels (text) → 0 (black); dark pixels (background) → 255 (white).
        // Tesseract's LSTM works best on dark text on a white background.
        var thresh = new byte[src.Length];
        for (int i = 0; i < src.Length; i += 4)
        {
            byte val = Math.Max(src[i + 2], Math.Max(src[i + 1], src[i])) > 80
                ? (byte)0 : (byte)255;
            thresh[i] = thresh[i + 1] = thresh[i + 2] = val;
            thresh[i + 3] = 255;
        }

        // Scale 2× with nearest-neighbour to preserve binary sharpness (no blurring grey).
        int w2 = w * 2, h2 = h * 2;
        var scaled = new byte[w2 * h2 * 4];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            byte val = thresh[(y * w + x) * 4];
            for (int dy = 0; dy < 2; dy++)
            for (int dx = 0; dx < 2; dx++)
            {
                int d = ((y * 2 + dy) * w2 + (x * 2 + dx)) * 4;
                scaled[d] = scaled[d + 1] = scaled[d + 2] = val;
                scaled[d + 3] = 255;
            }
        }

        // Encode to BMP for Pix.LoadFromMemory().
        using var stream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.BmpEncoderId, stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore,
            (uint)w2, (uint)h2, 96, 96, scaled);
        await encoder.FlushAsync();

        using var reader = new DataReader(stream.GetInputStreamAt(0));
        await reader.LoadAsync((uint)stream.Size);
        var bytes = new byte[stream.Size];
        reader.ReadBytes(bytes);
        return bytes;
    }

    public void Dispose() => _engine.Dispose();
}
