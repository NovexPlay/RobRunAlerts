using System.Buffers.Binary;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Tesseract;
using RobRunRaidAlerts.Models;
using RobRunRaidAlerts.Services.Capture;

namespace RobRunRaidAlerts.Services.Ocr;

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
    public static readonly string CapturesDir = Path.Combine(AppSettings.DataDir, "ocr-captures");

    private readonly TesseractEngine _engine;
    private readonly AppSettings     _settings;
    // Last saved text: a capture is saved only when what was read changes.
    private string? _lastSavedText;
    // Lines read in the previous capture: (ink rows, cleaned text, confidence). Tesseract is
    // the main CPU cost; a line whose ink is pixel-identical to last time (chat sitting
    // still while the player is AFK) reuses that read instead of being OCR'd again.
    // Same input gives the same output, so this changes nothing but CPU time.
    private List<(byte[] Ink, string Text, float Conf)> _lineCache = new();

    public TesseractOcrEngine(AppSettings settings)
    {
        _settings = settings;
        var tessDataPath = Path.Combine(AppContext.BaseDirectory, "tessdata");
        try
        {
            _engine = CreateEngine(tessDataPath);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"Tesseract init failed. Download eng.traineddata from " +
                $"https://github.com/tesseract-ocr/tessdata_best and place it in: {tessDataPath}", ex);
        }
        _engine.SetVariable("user_defined_dpi", "300");
    }

    public Task<OcrResult> RecogniseAsync(CapturedFrame frame, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            var (ink, textLines) = BuildInk(frame);

            // Each detected chat line is OCR'd on its own (SingleLine). Whole-block
            // recognition relies on Tesseract's layout analysis, which can drop lines.
            var lines = new List<OcrLine>();
            var cache = new List<(byte[] Ink, string Text, float Conf)>(textLines.Count);
            bool prevHasTimestamp = false;
            foreach (var line in textLines)
            {
                ct.ThrowIfCancellationRequested();
                int lineH = line.Bottom - line.Top + 1;
                var rows  = ink.AsSpan(line.Top * frame.Width, lineH * frame.Width);
                var (text, conf) = ReadLine(rows, ink, frame.Width, line.Top, lineH);
                cache.Add((rows.ToArray(), text, conf));
                if (text.Length == 0) continue;

                // The game wraps long messages: the continuation line has no timestamp.
                // Join it onto the timestamped message above. Timestamp presence is
                // judged from pixels (HasTimestamp), never from the OCR text: a misread
                // "23:31" once joined two separate messages. "<Name> Chat" notices also
                // have no timestamp, so they are never joined.
                if (lines.Count > 0
                    && !line.HasTimestamp
                    && prevHasTimestamp
                    && !text.EndsWith("Chat", StringComparison.Ordinal))
                {
                    var prev = lines[^1];
                    lines[^1] = new OcrLine(prev.Text + " " + text, Math.Min(prev.Confidence, conf), prev.IsRed);
                    continue;
                }
                lines.Add(new OcrLine(text, conf, line.IsRed));
                prevHasTimestamp = line.HasTimestamp;
            }

            _lineCache = cache;
            var result = new OcrResult(lines);
            if (_settings.SaveOcrCaptures)
                SaveCapture(frame, ink, result.Text);
            return result;
        }, ct);
    }

    /// <summary>OCRs one line, or reuses last capture's read if its ink is identical.</summary>
    private (string Text, float Conf) ReadLine(ReadOnlySpan<byte> rows, byte[] ink, int w, int top, int h)
    {
        foreach (var c in _lineCache)
            if (rows.SequenceEqual(c.Ink))
                return (c.Text, c.Conf);

        var bmp = Render(ink, w, top, h);
        using var pix  = Pix.LoadFromMemory(bmp);
        using var page = _engine.Process(pix, PageSegMode.SingleLine);
        var text = CleanLine(page.GetText());
        return (text, text.Length == 0 ? 0f : page.GetMeanConfidence());
    }

    // ── Preprocessing ────────────────────────────────────────────────────────

    /// <summary>
    /// Builds an ink map containing only system-message lines (red or yellow text), plus
    /// the grey timestamp just left of each line. Each line also records whether its
    /// text is mostly red (the user relays all red lines as alerts). Chat text is drawn
    /// straight over the game world (no backing box), so a brightness threshold picks up
    /// scenery. Timestamps (~RGB 200,193,188) are the same colour as bright scenery, so
    /// grey ink is accepted only in the timestamp column of a detected coloured line.
    /// </summary>
    private static (byte[] Ink, List<TextLine> Lines) BuildInk(CapturedFrame frame)
    {
        int w = frame.Width, h = frame.Height;
        var src = frame.Data; // BGRA

        var key   = new byte[w * h];
        var red   = new bool[w * h];
        var white = new byte[w * h];
        for (int p = 0, i = 0; p < key.Length; p++, i += 4)
        {
            key[p]   = KeyInk(src[i + 2], src[i + 1], src[i], out red[p]);
            white[p] = WhiteInk(src[i + 2], src[i + 1], src[i]);
        }

        var ink   = new byte[w * h];
        var lines = FindLines(key, red, white, w, h);
        foreach (var line in lines)
        {
            int tsLeft = Math.Max(0, line.Left - TimestampSpan * line.Height);
            // Coloured ink only across the text itself (+ half a line-height for the last
            // glyph's edge): tile edges and scenery further right read as trailing junk.
            int textEnd = Math.Min(w, line.Right + line.Height / 2 + 1);
            for (int y = line.Top; y <= line.Bottom; y++)
            {
                int row = y * w;
                Buffer.BlockCopy(key, row + line.Left, ink, row + line.Left, textEnd - line.Left);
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

    private readonly record struct TextLine(
        int Top, int Bottom, int Left, int Right, int Height, bool IsRed, bool HasTimestamp);

    /// <summary>
    /// Finds horizontal bands of coloured text. Only "stroke" pixels count: strong colour
    /// in a horizontal run of ≥ 3 px. Thin diagonal scenery edges (floor tiles, with
    /// chromatic aberration) give 1–2 px runs; without this filter one crossing the gap
    /// between two chat lines merged them into a single band that OCR'd as garbage.
    /// A row is text if it has ≥ 6 stroke pixels. A band must be at least 8 px tall, must
    /// not touch the strip edge (a half-visible line OCRs as junk), and its widest run of
    /// coloured columns must be ≥ 3× its height — this rejects icons and scenery such as
    /// a beige window frame or the HUD crown, which are narrow for their height.
    /// </summary>
    private static List<TextLine> FindLines(byte[] key, bool[] red, byte[] white, int w, int h)
    {
        const int strong = 128, minRun = 3, minRowPixels = 6, rowGap = 2, pad = 3;

        var stroke = new bool[w * h];
        var rowHas = new bool[h];
        for (int y = 0; y < h; y++)
        {
            int n = 0, row = y * w;
            for (int x = 0; x < w; )
            {
                if (key[row + x] < strong) { x++; continue; }
                int start = x;
                while (x < w && key[row + x] >= strong) x++;
                if (x - start < minRun) continue;
                n += x - start;
                for (int i = start; i < x; i++) stroke[row + i] = true;
            }
            rowHas[y] = n >= minRowPixels;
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

            // Widest cluster of text columns, bridging gaps up to one line-height (word
            // spaces). A column counts only with ≥ 3 stroke pixels stacked in it: letters
            // have height, but a thin shallow scenery line (e.g. a wall crack) passes the
            // run filter and, counted, dragged the line's start left over the timestamp.
            int bestL = -1, bestR = -2, curL = -1, prev = -1;
            for (int x = 0; x < w; x++)
            {
                int colCount = 0;
                for (int yy = s; yy <= e && colCount < 3; yy++)
                    if (stroke[yy * w + x]) colCount++;
                if (colCount < 3) continue;

                if (curL < 0 || x - prev > bh) curL = x;
                prev = x;
                if (prev - curL > bestR - bestL) { bestL = curL; bestR = prev; }
            }
            if (bestL < 0 || bestR - bestL < 3 * bh) continue;

            // Colour of the line: majority of its stroke pixels.
            int redCount = 0, total = 0;
            for (int yy = s; yy <= e; yy++)
                for (int x = bestL, p = yy * w + bestL; x <= bestR; x++, p++)
                    if (stroke[p]) { total++; if (red[p]) redCount++; }

            // Grey timestamp present? Measured on pixels, not OCR text, so a misread
            // timestamp can't make a new message look like a wrapped continuation.
            // Timestamps give ~470–650 px at 4K; "<Name> Chat" lines ≤ ~70 (scenery).
            int tsLeft = Math.Max(0, bestL - TimestampSpan * bh), tsPixels = 0;
            for (int yy = s; yy <= e; yy++)
                for (int x = tsLeft, p = yy * w + tsLeft; x < bestL; x++, p++)
                    if (white[p] >= strong) tsPixels++;

            lines.Add(new TextLine(Math.Max(0, s - pad), Math.Min(h - 1, e + pad), bestL, bestR, bh,
                IsRed: redCount * 2 > total,
                HasTimestamp: tsPixels >= 8 * bh));
        }
        return lines;
    }

    /// <summary>How strongly the pixel is system-message red or yellow rather than grey/brown (0–255).</summary>
    private static byte KeyInk(int r, int g, int b, out bool isRed)
    {
        // Red text (R>160, G,B<90) scores ≥70 on the red term; game yellow (~235,185,50)
        // scores ~85–130 on the yellow term. Grey/white/brown scenery scores low on both.
        int redKey    = r - Math.Max(g, b);
        int yellowKey = Math.Min(r, g) - b;
        isRed = redKey > yellowKey;
        int key = Math.Max(redKey, yellowKey);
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
        // Scenery specks after the message read as trailing lone characters ("arrested! i")
        // or as junk stuck to the last word ("Chat_", "arrested!-").
        text = TrailingSpecks().Replace(text, string.Empty);
        text = TrailingJunk().Replace(text, string.Empty);
        // "21.35" / "21;35" / "21 35" at the start of a line → "21:35"
        text = TimestampSeparator().Replace(text, "$1:$2");
        // Junk between the timestamp and the message ("23:17. BDRANDY", "23:30 - Conflict").
        return TimestampJunk().Replace(text, "$1 ");
    }

    [GeneratedRegex(@"(?m)^(\d{2})[^\d:\w]{1,3}(\d{2})\b")]
    private static partial Regex TimestampSeparator();

    // Trailing characters after the last letter, digit, "!", "?", "]" or ")".
    [GeneratedRegex(@"[^\p{L}\p{N}!?\])]+$")]
    private static partial Regex TrailingJunk();

    // "HH:MM" followed by anything up to the first letter, digit or "[".
    [GeneratedRegex(@"^(\d{1,2}:\d{2})[^\p{L}\p{N}\[]+")]
    private static partial Regex TimestampJunk();

    // One or more whitespace-separated single characters at the end of the line.
    [GeneratedRegex(@"(\s+\S)+$")]
    private static partial Regex TrailingSpecks();

    // Anything before the first letter, digit or "[" (clan tags start with "[").
    [GeneratedRegex(@"^[^\p{L}\p{N}\[]+")]
    private static partial Regex LeadingJunk();

    // ── Saved captures ───────────────────────────────────────────────────────

    /// <summary>
    /// Writes <c>{time}.png</c> (what was captured), <c>.ocr.png</c> (what Tesseract
    /// was given) and <c>.txt</c> (what it read). The time matches the read timestamps
    /// shown in OCR Debug. Skipped when the text equals the last saved capture, so a
    /// line sitting on screen isn't saved every poll.
    /// </summary>
    /// <summary>
    /// Creates the Tesseract engine. The release exe is a single file, so the library can't
    /// find its native DLLs from its own location: point it at x64\ beside the exe.
    /// </summary>
    public static TesseractEngine CreateEngine(string tessDataPath)
    {
        TesseractEnviornment.CustomSearchPath = AppContext.BaseDirectory;
        return new TesseractEngine(tessDataPath, "eng");
    }

    /// <summary>Deletes all saved capture files ("Delete captures" in OCR Debug).</summary>
    public static (int Deleted, int Failed) DeleteCaptures()
    {
        if (!Directory.Exists(CapturesDir)) return (0, 0);
        int deleted = 0, failed = 0;
        foreach (var file in new DirectoryInfo(CapturesDir).GetFiles())
        {
            if (!file.Extension.Equals(".png", StringComparison.OrdinalIgnoreCase) &&
                !file.Extension.Equals(".txt", StringComparison.OrdinalIgnoreCase)) continue;
            try { file.Delete(); deleted++; }
            catch (IOException) { failed++; }                 // open elsewhere / being written
            catch (UnauthorizedAccessException) { failed++; }
        }
        return (deleted, failed);
    }

    private void SaveCapture(CapturedFrame frame, byte[] ink, string text)
    {
        if (_lastSavedText == text)
            return;
        _lastSavedText = text;

        try
        {
            Directory.CreateDirectory(CapturesDir);
            var stem = Path.Combine(CapturesDir, $"{frame.CapturedAt:yyyyMMdd-HHmmss-fff}");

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
