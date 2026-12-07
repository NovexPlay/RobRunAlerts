// Windows Graphics Capture implementation.
// Requires Windows 10 20H1+ (build 19041).
// TODO: implement once real screenshot fixtures confirm chat-region coordinates.
//
// Steps needed:
//   1. FindWindow / EnumWindows to locate the ROB RUN process window.
//   2. GraphicsCaptureItem.CreateFromWindowId — requires WinRT interop.
//   3. Direct3D11CaptureFramePool.Create — set up D3D11 device.
//   4. On each frame: crop to the chat-region rectangle from the matching profile.
//   5. Convert D3D texture to byte[] BGRA for the OCR engine.
//
// See docs/capture-profiles.md for the profile table (coordinates pending Phase 1).

using System.Runtime.InteropServices;

namespace RobRunAlertRelay.Services.Capture;

public sealed class WindowsCaptureService : ICaptureService
{
    // TODO: replace with real ROB RUN window class/title once confirmed
    private const string GameWindowTitle = "ROB RUN";

    public bool IsGameWindowFound => FindGameWindow() != IntPtr.Zero;
    public string? DetectedProfile { get; private set; }

    public Task<CapturedFrame?> CaptureAsync(CancellationToken ct = default)
    {
        var hwnd = FindGameWindow();
        if (hwnd == IntPtr.Zero)
            return Task.FromResult<CapturedFrame?>(null);

        // TODO: implement Windows Graphics Capture
        throw new NotImplementedException(
            "Window capture not yet implemented. " +
            "Waiting for Phase 1 screenshot fixtures to confirm chat-region coordinates.");
    }

    private static IntPtr FindGameWindow()
        => FindWindow(null, GameWindowTitle);

    public void Dispose() { }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string? lpClassName, string lpWindowName);
}
