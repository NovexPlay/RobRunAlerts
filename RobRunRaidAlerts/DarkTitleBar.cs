using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace RobRunRaidAlerts;

/// <summary>
/// Makes the native Windows title bar match the app's dark theme. Keeps the real title
/// bar (snap layouts, drag, min/max/close) instead of drawing a custom one.
/// Windows 10 (20H1+) gets the system dark title bar; Windows 11 also gets the exact
/// app colours. Older Windows ignores the calls and keeps the default title bar.
/// </summary>
internal static class DarkTitleBar
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE_OLD = 19; // Windows 10 before 20H1
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE     = 20;
    private const int DWMWA_BORDER_COLOR                = 34; // Windows 11 only
    private const int DWMWA_CAPTION_COLOR               = 35;
    private const int DWMWA_TEXT_COLOR                  = 36;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    /// <summary>Call from the window's OnSourceInitialized (the HWND must exist).</summary>
    public static void Apply(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;

        if (!Set(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, 1))
            Set(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_OLD, 1);

        // COLORREF is 0x00BBGGRR.
        Set(hwnd, DWMWA_CAPTION_COLOR, Rgb(0x10, 0x10, 0x13)); // #101013 sidebar background
        Set(hwnd, DWMWA_TEXT_COLOR,    Rgb(0xF4, 0xF4, 0xF5)); // #F4F4F5 text
        Set(hwnd, DWMWA_BORDER_COLOR,  Rgb(0x1F, 0x1F, 0x24)); // #1F1F24 borders
    }

    private static int Rgb(byte r, byte g, byte b) => r | (g << 8) | (b << 16);

    private static bool Set(IntPtr hwnd, int attr, int value)
    {
        try { return DwmSetWindowAttribute(hwnd, attr, ref value, sizeof(int)) == 0; }
        catch (DllNotFoundException) { return false; }
        catch (EntryPointNotFoundException) { return false; }
    }
}
