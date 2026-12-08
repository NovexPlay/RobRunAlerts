using System.Runtime.InteropServices;
using RobRunRaidAlerts.Models;

namespace RobRunRaidAlerts.Services.Capture;

public sealed class WindowsCaptureService : ICaptureService
{
    private const string GameWindowTitle = "ROB RUN";

    private readonly AppSettings _settings;

    public WindowsCaptureService(AppSettings settings) => _settings = settings;

    public bool IsGameWindowFound => FindGameWindow() != IntPtr.Zero;
    public string? DetectedProfile => IsGameWindowFound ? GameWindowTitle : null;

    // GDI memory DCs and bitmaps are kept between captures and only rebuilt when the
    // window or crop size changes: the full-window bitmap is ~33 MB at 4K, and creating
    // it every few seconds was wasted work. _lock keeps Dispose from freeing them mid-capture.
    private readonly object _lock = new();
    private IntPtr _memDC, _winBitmap, _winOld;
    private IntPtr _cropDC, _cropBitmap, _cropOld;
    private int _winW, _winH, _cropW, _cropH;
    private bool _disposed;

    public Task<CapturedFrame?> CaptureAsync(CancellationToken ct = default)
    {
        var hwnd = FindGameWindow();
        if (hwnd == IntPtr.Zero) return Task.FromResult<CapturedFrame?>(null);

        lock (_lock)
        {
            if (_disposed) return Task.FromResult<CapturedFrame?>(null);
            return Task.FromResult(CaptureWindow(hwnd, _settings));
        }
    }

    private CapturedFrame? CaptureWindow(IntPtr hwnd, AppSettings s)
    {
        GetWindowRect(hwnd, out RECT rect);
        int winW = rect.Right  - rect.Left;
        int winH = rect.Bottom - rect.Top;
        if (winW <= 0 || winH <= 0) return null;

        // Chat region percentages are of the client area (the game picture). In windowed
        // mode the outer window also has a title bar and borders, which would shift the
        // crop; in fullscreen/borderless the two are identical.
        if (!GetClientRect(hwnd, out RECT client)) return null;
        var origin = new POINT();
        if (!ClientToScreen(hwnd, ref origin)) return null;
        int cliW = client.Right  - client.Left;
        int cliH = client.Bottom - client.Top;
        if (cliW <= 0 || cliH <= 0) return null; // minimised

        // Apply percentage-based chat crop — scales to any resolution
        int cropX = (origin.X - rect.Left) + (int)(cliW * s.ChatLeft);
        int cropY = (origin.Y - rect.Top)  + (int)(cliH * s.ChatTop);
        int cropW = (int)(cliW * s.ChatWidth);
        int cropH = (int)(cliH * s.ChatHeight);
        cropW = Math.Max(1, Math.Min(cropW, winW - cropX));
        cropH = Math.Max(1, Math.Min(cropH, winH - cropY));

        if (!EnsureBuffers(winW, winH, cropW, cropH)) return null;

        PrintWindow(hwnd, _memDC, 0x2); // PW_RENDERFULLCONTENT
        BitBlt(_cropDC, 0, 0, cropW, cropH, _memDC, cropX, cropY, 0x00CC0020); // SRCCOPY

        var info = new BITMAPINFO();
        info.bmiHeader.biSize        = Marshal.SizeOf<BITMAPINFOHEADER>();
        info.bmiHeader.biWidth       = cropW;
        info.bmiHeader.biHeight      = -cropH; // top-down
        info.bmiHeader.biPlanes      = 1;
        info.bmiHeader.biBitCount    = 32;
        info.bmiHeader.biCompression = 0;

        // A new array each capture: the frame is handed on to OCR and saved captures.
        var pixels = new byte[cropW * cropH * 4];
        GetDIBits(_cropDC, _cropBitmap, 0, (uint)cropH, pixels, ref info, 0);

        return new CapturedFrame(pixels, cropW, cropH);
    }

    /// <summary>(Re)creates the cached DCs/bitmaps when a size changes. False if GDI fails.</summary>
    private bool EnsureBuffers(int winW, int winH, int cropW, int cropH)
    {
        if (_memDC != IntPtr.Zero && winW == _winW && winH == _winH &&
            _cropDC != IntPtr.Zero && cropW == _cropW && cropH == _cropH)
            return true;

        FreeBuffers();
        IntPtr screenDC = GetDC(IntPtr.Zero);
        try
        {
            _memDC     = CreateCompatibleDC(screenDC);
            _winBitmap = CreateCompatibleBitmap(screenDC, winW, winH);
            _cropDC     = CreateCompatibleDC(screenDC);
            _cropBitmap = CreateCompatibleBitmap(screenDC, cropW, cropH);
            if (_memDC == IntPtr.Zero || _winBitmap == IntPtr.Zero ||
                _cropDC == IntPtr.Zero || _cropBitmap == IntPtr.Zero)
            {
                FreeBuffers();
                return false;
            }
            _winOld  = SelectObject(_memDC, _winBitmap);
            _cropOld = SelectObject(_cropDC, _cropBitmap);
            (_winW, _winH, _cropW, _cropH) = (winW, winH, cropW, cropH);
            return true;
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, screenDC);
        }
    }

    private void FreeBuffers()
    {
        if (_cropDC != IntPtr.Zero)     { if (_cropOld != IntPtr.Zero) SelectObject(_cropDC, _cropOld); DeleteDC(_cropDC); }
        if (_cropBitmap != IntPtr.Zero) DeleteObject(_cropBitmap);
        if (_memDC != IntPtr.Zero)      { if (_winOld != IntPtr.Zero) SelectObject(_memDC, _winOld); DeleteDC(_memDC); }
        if (_winBitmap != IntPtr.Zero)  DeleteObject(_winBitmap);
        _cropDC = _cropBitmap = _cropOld = _memDC = _winBitmap = _winOld = IntPtr.Zero;
        _winW = _winH = _cropW = _cropH = 0;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            FreeBuffers();
        }
    }

    // ── P/Invoke ─────────────────────────────────────────────────────────────

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string? lpClassName, string lpWindowName);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int nWidth, int nHeight);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(IntPtr hdc, int nXDest, int nYDest, int nWidth, int nHeight,
        IntPtr hdcSrc, int nXSrc, int nYSrc, uint dwRop);

    [DllImport("gdi32.dll")]
    private static extern int GetDIBits(IntPtr hdc, IntPtr hbmp, uint uStartScan, uint cScanLines,
        [Out] byte[] lpvBits, ref BITMAPINFO lpbmi, uint uUsage);

    private static IntPtr FindGameWindow() => FindWindow(null, GameWindowTitle);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int    biSize, biWidth, biHeight;
        public ushort biPlanes, biBitCount;
        public int    biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter;
        public int    biClrUsed, biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFO
    {
        public BITMAPINFOHEADER bmiHeader;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 1)]
        public int[] bmiColors;
    }
}
