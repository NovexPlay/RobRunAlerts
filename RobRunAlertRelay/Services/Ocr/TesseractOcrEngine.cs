using System.Buffers.Binary;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Tesseract;
using RobRunAlertRelay.Models;
using RobRunAlertRelay.Services.Capture;

namespace RobRunAlertRelay.Services.Ocr;

public sealed partial class TesseractOcrEngine : IOcrEngine, IDisposable
{
    // Upscale factor applied to the ink map before thresholding. Interpolating the
    // continuous ink map (not a binary image) gives smooth glyph edges.
    private const int Scale  = 3;
    // White margin around the image — Tesseract segments poorly when ink touches the edge.
    private const int Border = 12;
    // Saved captures kept (each is a raw .png, an .ocr.png and a .txt).
    private const int MaxSavedCaptures = 1000;

    /// <summary>Where "Save captures" (OCR Debug panel) writes the images it analyses.</summary>
    public static readonly string CapturesDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "RobRunAlertRelay", "ocr-captures");

    private readonly TesseractEngine _engine;
    private readonly AppSettings     _settings;
    // Last saved text per colour: a capture is saved only when what was read changes.
    private readonly Dictionary<TextColour, string> _lastSavedText = new();

    public TesseractOcrEngine(AppSettings settings)
    {
        _settings = settings;
        var tessDataPath = Path.Combine(AppContext.BaseDirectory, "tessdata");
        try
        {
            _engine = new TesseractEngine(tessDataPath, "eng");
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"Tesseract init failed. Download eng.traineddata from " +
                $"https://github.com/tesseract-ocr/tessdata_best and place it in: {tessDataPath}", ex);
        }
        _engine.SetVariable("user_defined_dpi", "300");
    }

    public Task<OcrResult> RecogniseAsync(CapturedFrame frame, TextColour colour, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            var (ink, textLines) = BuildInk(frame, colour);

            // Each detected chat line is OCR'd on its own (SingleLine). Whole-block
            // recognition relies on Tesseract's layout analysis, which can drop lines.
            var lines = new List<OcrLine>();
            foreach (var line in textLines)
            {
                ct.ThrowIfCancellationRequested();
                var bmp = Render(ink, frame.Width, line.Top, line.Bottom - line.Top + 1);

                using var pix  = Pix.LoadFromMemory(bmp);
                using var page = _engine.Process(pix, PageSegMode.SingleLine);
                var text = CleanLine(page.GetText());
                if (text.Length > 0)
                    lines.Add(new OcrLine(text, page.GetMeanConfidence()));
            }

            var result = new OcrResult(lines);
            if (_settings.SaveOcrCaptures)
                SaveCapture(frame, ink, colour, result.Text);
            return result;
        }, ct);
    }

    // ── Preprocessing ────────────────────────────────────────────────────────

    /// <summary>
    /// Builds a black-on-white image containing only the chat lines of the requested
    /// colour, plus the grey timestamp just left of each line. Chat text is drawn
    /// straight over the game world (no backing box), so a brightness threshold picks up
    /// scenery. Timestamps (~RGB 200,193,188) are the same colour as bright scenery, so
    /// grey ink is accepted only in the timestamp column of a detected coloured line.
    /// </summary>
    private static (byte[] Ink, List<TextLine> Lines) BuildInk(CapturedFrame frame, TextColour colour)
    {
        int w = frame.Width, h = frame.Height;
        var src = frame.Data; // BGRA

        var key   = new byte[w * h];
        var white = new byte[w * h];
        for (int p = 0, i = 0; p < key.Length; p++, i += 4)
        {
            key[p]   = KeyInk(src[i + 2], src[i + 1], src[i], colour);
            white[p] = WhiteInk(src[i + 2], src[i + 1], src[i]);
        }

        var ink   = new byte[w * h];
        var lines = FindLines(key, w, h);
        foreach (var line in lines)
        {
            int tsLeft = Math.Max(0, line.Left - TimestampSpan * line.Height);
            for (int y = line.Top; y <= line.Bottom; y++)
            {
                int row = y * w;
                Buffer.BlockCopy(key, row, ink, row, w);
                for (int x = tsLeft; x < line.Left; x++)
                    ink[row + x] = Math.Max(ink[row + x], white[row + x]);
            }
        }
        return (ink, lines);
    }

    /// <summary>
    /// Renders rows [top, top+h) of the ink map as a black-on-white BMP, upscaled 3×
    /// bilinearly (smooth glyph edges) then thresholded, with a white margin.
    /// </summary>
    private static byte[] Render(byte[] inkMap, int w, int top, int h)
    {
        var (gray, ow, oh) = RenderGray(inkMap, w, top, h);
        return EncodeBmp(gray, ow, oh, bytesPerPixel: 1);
    }

    private static (byte[] Gray, int Width, int Height) RenderGray(byte[] inkMap, int w, int top, int h)
    {
        var ink = new byte[w * h];
        Buffer.BlockCopy(inkMap, top * w, ink, 0, w * h);

        int sw = w * Scale, sh = h * Scale;
        int ow = sw + 2 * Border, oh = sh + 2 * Border;
        var gray = new byte[ow * oh];
        Array.Fill(gray, (byte)255);

        for (int y = 0; y < sh; y++)
        {
            float fy = (y + 0.5f) / Scale - 0.5f;
            int   y0 = Math.Clamp((int)MathF.Floor(fy), 0, h - 1);
            int   y1 = Math.Min(y0 + 1, h - 1);
            float ty = Math.Clamp(fy - y0, 0f, 1f);
            int   dstRow = (y + Border) * ow + Border;

            for (int x = 0; x < sw; x++)
            {
                float fx = (x + 0.5f) / Scale - 0.5f;
                int   x0 = Math.Clamp((int)MathF.Floor(fx), 0, w - 1);
                int   x1 = Math.Min(x0 + 1, w - 1);
                float tx = Math.Clamp(fx - x0, 0f, 1f);

                float upper = ink[y0 * w + x0] + (ink[y0 * w + x1] - ink[y0 * w + x0]) * tx;
                float lower = ink[y1 * w + x0] + (ink[y1 * w + x1] - ink[y1 * w + x0]) * tx;
                float v     = upper + (lower - upper) * ty;

                gray[dstRow + x] = v >= 128f ? (byte)0 : (byte)255;
            }
        }

        return (gray, ow, oh);
    }

    // Grey timestamp ink is accepted up to this many line-heights left of the coloured text.
    private const int TimestampSpan = 6;

    private readonly record struct TextLine(int Top, int Bottom, int Left, int Height);

    /// <summary>
    /// Finds horizontal bands of coloured text. A band must be at least 8 px tall, must
    /// not touch the strip edge (a half-visible line OCRs as junk), and its widest run of
    /// coloured columns must be ≥ 3× its height — this rejects icons and scenery such as
    /// a beige window frame or the HUD crown, which are narrow for their height.
    /// </summary>
    private static List<TextLine> FindLines(byte[] key, int w, int h)
    {
        const int strong = 128, rowGap = 2, pad = 3;

        var rowHas = new bool[h];
        for (int y = 0; y < h; y++)
        {
            int n = 0;
            for (int x = 0, p = y * w; x < w && n < 2; x++, p++)
                if (key[p] >= strong) n++;
            rowHas[y] = n >= 2;
        }

        var lines = new List<TextLine>();
        for (int y = 0; y < h; )
        {
            if (!rowHas[y]) { y++; continue; }
            int s = y, e = y;
            while (y < h && (rowHas[y] || y - e <= rowGap))
            {
                if (rowHas[y]) e = y;
                y++;
            }

            int bh = e - s + 1;
            if (bh < 8 || s == 0 || e == h - 1) continue;

            // Widest cluster of ink columns, bridging gaps up to one line-height (word spaces).
            int bestL = -1, bestR = -2, curL = -1, prev = -1;
            for (int x = 0; x < w; x++)
            {
                bool colHas = false;
                for (int yy = s; yy <= e && !colHas; yy++)
                    colHas = key[yy * w + x] >= strong;
                if (!colHas) continue;

                if (curL < 0 || x - prev > bh) curL = x;
                prev = x;
                if (prev - curL > bestR - bestL) { bestL = curL; bestR = prev; }
            }
            if (bestL < 0 || bestR - bestL < 3 * bh) continue;

            lines.Add(new TextLine(Math.Max(0, s - pad), Math.Min(h - 1, e + pad), bestL, bh));
        }
        return lines;
    }

    /// <summary>How strongly the pixel is the target hue rather than grey/brown (0–255).</summary>
    private static byte KeyInk(int r, int g, int b, TextColour colour)
    {
        // Red text (R>160, G,B<90) scores ≥70; game yellow (~235,185,50) scores ~85–130.
        int key = colour == TextColour.Red ? r - Math.Max(g, b) : Math.Min(r, g) - b;
        return (byte)Math.Clamp((key - 30) * 255 / 70, 0, 255);
    }

    /// <summary>Near-white, low-saturation pixels — the grey timestamps (0–255).</summary>
    private static byte WhiteInk(int r, int g, int b)
    {
        int min = Math.Min(r, Math.Min(g, b));
        int max = Math.Max(r, Math.Max(g, b));
        return max - min < 60 ? (byte)Math.Clamp((min - 140) * 255 / 60, 0, 255) : (byte)0;
    }

    // ── Post-processing ─────────────────────────────────────────────────────

    private static string CleanLine(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;

        // SingleLine output is one line, but collapse any stray breaks to be safe.
        var text = string.Join(" ", raw.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
        // Scenery crossing the timestamp column reads as leading "—", "“<<" etc.
        text = LeadingJunk().Replace(text.TrimEnd('\f'), string.Empty).Trim();
        // Specks read as lone punctuation ("-", ":]", "aa -") — not a chat line.
        if (text.Count(char.IsLetterOrDigit) < 5) return string.Empty;
        // Scenery specks after the message read as trailing lone characters ("arrested! i").
        text = TrailingSpecks().Replace(text, string.Empty);
        // "21.35" / "21;35" / "21 35" at the start of a line → "21:35"
        return TimestampSeparator().Replace(text, "$1:$2");
    }

    [GeneratedRegex(@"(?m)^(\d{2})[^\d:\w]{1,3}(\d{2})\b")]
    private static partial Regex TimestampSeparator();

    // One or more whitespace-separated single characters at the end of the line.
    [GeneratedRegex(@"(\s+\S)+$")]
    private static partial Regex TrailingSpecks();

    // Anything before the first letter, digit or "[" (clan tags start with "[").
    [GeneratedRegex(@"^[^\p{L}\p{N}\[]+")]
    private static partial Regex LeadingJunk();

    // ── Saved captures ───────────────────────────────────────────────────────

    /// <summary>
    /// Writes <c>{time}-{colour}.png</c> (what was captured), <c>.ocr.png</c> (what
    /// Tesseract was given) and <c>.txt</c> (what it read). The time matches the read
    /// timestamps shown in OCR Debug. Skipped when the text equals the last saved
    /// capture of this colour, so a line sitting on screen isn't saved every poll.
    /// </summary>
    private void SaveCapture(CapturedFrame frame, byte[] ink, TextColour colour, string text)
    {
        if (_lastSavedText.TryGetValue(colour, out var last) && last == text)
            return;
        _lastSavedText[colour] = text;

        try
        {
            Directory.CreateDirectory(CapturesDir);
            var stem = Path.Combine(CapturesDir,
                $"{frame.CapturedAt:yyyyMMdd-HHmmss-fff}-{colour.ToString().ToLowerInvariant()}");

            // GDI leaves alpha undefined — Bgr32 ignores it.
            WritePng(stem + ".png", BitmapSource.Create(frame.Width, frame.Height, 96, 96,
                PixelFormats.Bgr32, null, frame.Data, frame.Width * 4));

            var (gray, ow, oh) = RenderGray(ink, frame.Width, 0, frame.Height);
            WritePng(stem + ".ocr.png", BitmapSource.Create(ow, oh, 96, 96,
                PixelFormats.Gray8, null, gray, ow));

            File.WriteAllText(stem + ".txt", text);

            var files = new DirectoryInfo(CapturesDir).GetFiles();
            if (files.Length > MaxSavedCaptures * 3)
                foreach (var old in files.OrderByDescending(f => f.Name).Skip(MaxSavedCaptures * 3))
                    old.Delete();
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static void WritePng(string path, BitmapSource image)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var fs = File.Create(path);
        encoder.Save(fs);
    }

    /// <summary>
    /// Encodes a 24-bit bottom-up BMP tagged at 300 DPI. Source is either 8-bit grey
    /// (bytesPerPixel = 1) or BGRA (bytesPerPixel = 4).
    /// </summary>
    private static byte[] EncodeBmp(byte[] px, int w, int h, int bytesPerPixel)
    {
        const int headerSize = 54;
        const int ppm300Dpi  = 11811;
        int stride   = (w * 3 + 3) & ~3;
        int dataSize = stride * h;
        var bmp      = new byte[headerSize + dataSize];
        var span     = bmp.AsSpan();

        bmp[0] = (byte)'B'; bmp[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(span[2..],  bmp.Length);
        BinaryPrimitives.WriteInt32LittleEndian(span[10..], headerSize);
        BinaryPrimitives.WriteInt32LittleEndian(span[14..], 40);
        BinaryPrimitives.WriteInt32LittleEndian(span[18..], w);
        BinaryPrimitives.WriteInt32LittleEndian(span[22..], h);
        BinaryPrimitives.WriteInt16LittleEndian(span[26..], 1);
        BinaryPrimitives.WriteInt16LittleEndian(span[28..], 24);
        BinaryPrimitives.WriteInt32LittleEndian(span[34..], dataSize);
        BinaryPrimitives.WriteInt32LittleEndian(span[38..], ppm300Dpi);
        BinaryPrimitives.WriteInt32LittleEndian(span[42..], ppm300Dpi);

        for (int y = 0; y < h; y++)
        {
            int dst = headerSize + (h - 1 - y) * stride;
            int src = y * w * bytesPerPixel;
            for (int x = 0; x < w; x++, dst += 3, src += bytesPerPixel)
            {
                if (bytesPerPixel == 1)
                {
                    bmp[dst] = bmp[dst + 1] = bmp[dst + 2] = px[src];
                }
                else
                {
                    bmp[dst]     = px[src];
                    bmp[dst + 1] = px[src + 1];
                    bmp[dst + 2] = px[src + 2];
                }
            }
        }
        return bmp;
    }

    public void Dispose() => _engine.Dispose();
}
