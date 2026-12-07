using RobRunAlertRelay.Services.Capture;

namespace RobRunAlertRelay.Services.Detection;

public static class ColorDetector
{
    // MinPixels was 200 to suppress minimap noise. Capture region now points at the
    // chat box (top=0.69) so the minimap is excluded — lower threshold catches short
    // messages like "darkzz was arrested!" (~100–150 yellow pixels at game font size).
    private const int MinPixels = 50;

    public readonly record struct ColorScan(
        bool HasRed,    int RedMinY,    int RedMaxY,    int RedCount,
        bool HasYellow, int YellowMinY, int YellowMaxY, int YellowCount);

    public static ColorScan Scan(CapturedFrame frame)
    {
        // BGRA: data[i]=B, data[i+1]=G, data[i+2]=R
        var data   = frame.Data;
        int stride = frame.Width * 4;

        int redCount = 0,    yellowCount = 0;
        int redMinY  = int.MaxValue, redMaxY    = 0;
        int yelMinY  = int.MaxValue, yelMaxY    = 0;

        for (int i = 0; i <= data.Length - 4; i += 4)
        {
            byte b = data[i];
            byte g = data[i + 1];
            byte r = data[i + 2];

            if (r > 160 && g < 90 && b < 90)
            {
                int y = i / stride;
                redCount++;
                if (y < redMinY) redMinY = y;
                if (y > redMaxY) redMaxY = y;
            }
            else if (r > 160 && g > 120 && b < 110)  // b<110 catches lighter game yellows
            {
                int y = i / stride;
                yellowCount++;
                if (y < yelMinY) yelMinY = y;
                if (y > yelMaxY) yelMaxY = y;
            }
        }

        return new ColorScan(
            redCount    >= MinPixels, redMinY == int.MaxValue ? 0 : redMinY, redMaxY,    redCount,
            yellowCount >= MinPixels, yelMinY == int.MaxValue ? 0 : yelMinY, yelMaxY, yellowCount);
    }
}
