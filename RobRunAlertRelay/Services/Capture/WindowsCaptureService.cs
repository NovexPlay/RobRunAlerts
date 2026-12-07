using System.Runtime.InteropServices;
using Windows.Graphics.Imaging;

namespace RobRunAlertRelay.Services.Capture;

public sealed class WindowsCaptureService : ICaptureService
{
    private const string GameWindowTitle = "ROB RUN";

    public bool IsGameWindowFound => FindGameWindow() != IntPtr.Zero;
    public string? DetectedProfile => IsGameWindowFound ? GameWindowTitle : null;

    public Task<CapturedFrame?> CaptureAsync(CancellationToken ct = default)
    {
        var hwnd = FindGameWindow();
        if (hwnd == IntPtr.Zero)
            return Task.FromResult<CapturedFrame?>(null);

        var frame = CaptureWindow(hwnd);
        return Task.FromResult(frame);
    }

    private static CapturedFrame? CaptureWindow(IntPtr hwnd)
    {
        GetWindowRect(hwnd, out RECT rect);
        int width  = rect.Right  - rect.Left;
        int height = rect.Bottom - rect.Top;
        if (width <= 0 || height <= 0) return null;

        IntPtr screenDC = GetDC(IntPtr.Zero);
        IntPtr memDC    = CreateCompatibleDC(screenDC);
        IntPtr hBitmap  = CreateCompatibleBitmap(screenDC, width, height);
        IntPtr old      = SelectObject(memDC, hBitmap);

        // PW_RENDERFULLCONTENT (0x2) works for DirectX windows
        PrintWindow(hwnd, memDC, 0x2);

        var info = new BITMAPINFO();
        info.bmiHeader.biSize        = Marshal.SizeOf<BITMAPINFOHEADER>();
        info.bmiHeader.biWidth       = width;
        info.bmiHeader.biHeight      = -height; // top-down
        info.bmiHeader.biPlanes      = 1;
        info.bmiHeader.biBitCount    = 32;
        info.bmiHeader.biCompression = 0; // BI_RGB

        var pixels = new byte[width * height * 4];
        GetDIBits(memDC, hBitmap, 0, (uint)height, pixels, ref info, 0);

        SelectObject(memDC, old);
        DeleteObject(hBitmap);
        DeleteDC(memDC);
        ReleaseDC(IntPtr.Zero, screenDC);

        return new CapturedFrame(pixels, width, height);
    }

    public void Dispose() { }

    // ── P/Invoke ────────────────────────────────────────────────────────────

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
