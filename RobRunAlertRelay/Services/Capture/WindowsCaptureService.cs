using System.Runtime.InteropServices;
using RobRunAlertRelay.Models;

namespace RobRunAlertRelay.Services.Capture;

public sealed class WindowsCaptureService : ICaptureService
{
    private const string GameWindowTitle = "ROB RUN";

    private readonly AppSettings _settings;

    public WindowsCaptureService(AppSettings settings) => _settings = settings;

    public bool IsGameWindowFound => FindGameWindow() != IntPtr.Zero;
    public string? DetectedProfile => IsGameWindowFound ? GameWindowTitle : null;

    public Task<CapturedFrame?> CaptureAsync(CancellationToken ct = default)
    {
        var hwnd = FindGameWindow();
        if (hwnd == IntPtr.Zero) return Task.FromResult<CapturedFrame?>(null);

        var frame = CaptureWindow(hwnd, _settings);
        return Task.FromResult(frame);
    }

    private static CapturedFrame? CaptureWindow(IntPtr hwnd, AppSettings s)
    {
        GetWindowRect(hwnd, out RECT rect);
        int winW = rect.Right  - rect.Left;
        int winH = rect.Bottom - rect.Top;
        if (winW <= 0 || winH <= 0) return null;

        // Apply percentage-based chat crop — scales to any resolution
        int cropX = (int)(winW * s.ChatLeft);
        int cropY = (int)(winH * s.ChatTop);
        int cropW = (int)(winW * s.ChatWidth);
        int cropH = (int)(winH * s.ChatHeight);
        cropW = Math.Max(1, Math.Min(cropW, winW - cropX));
        cropH = Math.Max(1, Math.Min(cropH, winH - cropY));

        IntPtr screenDC = GetDC(IntPtr.Zero);
        IntPtr memDC    = CreateCompatibleDC(screenDC);
        IntPtr hBitmap  = CreateCompatibleBitmap(screenDC, winW, winH);
        IntPtr old      = SelectObject(memDC, hBitmap);

        PrintWindow(hwnd, memDC, 0x2); // PW_RENDERFULLCONTENT

        // Create a second DC/bitmap just for the cropped region
        IntPtr cropDC     = CreateCompatibleDC(screenDC);
        IntPtr cropBitmap = CreateCompatibleBitmap(screenDC, cropW, cropH);
        IntPtr oldCrop    = SelectObject(cropDC, cropBitmap);
        BitBlt(cropDC, 0, 0, cropW, cropH, memDC, cropX, cropY, 0x00CC0020); // SRCCOPY

        var info = new BITMAPINFO();
        info.bmiHeader.biSize        = Marshal.SizeOf<BITMAPINFOHEADER>();
        info.bmiHeader.biWidth       = cropW;
        info.bmiHeader.biHeight      = -cropH; // top-down
        info.bmiHeader.biPlanes      = 1;
        info.bmiHeader.biBitCount    = 32;
        info.bmiHeader.biCompression = 0;

        var pixels = new byte[cropW * cropH * 4];
        GetDIBits(cropDC, cropBitmap, 0, (uint)cropH, pixels, ref info, 0);

        SelectObject(cropDC,  oldCrop);
        SelectObject(memDC,   old);
        DeleteObject(cropBitmap);
        DeleteDC(cropDC);
        DeleteObject(hBitmap);
        DeleteDC(memDC);
        ReleaseDC(IntPtr.Zero, screenDC);

        return new CapturedFrame(pixels, cropW, cropH);
    }

    public void Dispose() { }

    // ── P/Invoke ─────────────────────────────────────────────────────────────

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string? lpClassName, string lpWindowName);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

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
