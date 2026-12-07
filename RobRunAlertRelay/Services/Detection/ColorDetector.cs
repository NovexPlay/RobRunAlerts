using RobRunAlertRelay.Services.Capture;

namespace RobRunAlertRelay.Services.Detection;

/// <summary>
/// Scans a BGRA frame for red and yellow pixels.
/// Red   = any alarm (personal / clan / location — indistinguishable by colour alone).
/// Yellow = Conflict Start for districts.
/// </summary>
public static class ColorDetector
{
    // Minimum qualifying pixels to avoid false positives from icons or single-pixel noise
    private const int MinPixels = 8;

    public readonly record struct ColorScan(bool HasRed, bool HasYellow);

    public static ColorScan Scan(CapturedFrame frame)
    {
        // BGRA layout from GetDIBits: [B, G, R, A/padding] per pixel
        var data     = frame.Data;
        int redCount = 0, yellowCount = 0;

        for (int i = 0; i <= data.Length - 4; i += 4)
        {
            byte b = data[i];
            byte g = data[i + 1];
            byte r = data[i + 2];

            if (r > 160 && g < 90 && b < 90)
            {
                redCount++;
                if (redCount >= MinPixels && yellowCount >= MinPixels) break;
            }
            else if (r > 160 && g > 120 && b < 90)
            {
                yellowCount++;
                if (redCount >= MinPixels && yellowCount >= MinPixels) break;
            }
        }

        return new ColorScan(redCount >= MinPixels, yellowCount >= MinPixels);
    }
}
