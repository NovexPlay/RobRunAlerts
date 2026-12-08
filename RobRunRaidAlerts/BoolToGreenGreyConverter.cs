using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace RobRunRaidAlerts;

public sealed class BoolToGreenGreyConverter : IValueConverter
{
    private static readonly SolidColorBrush Green = new(Color.FromRgb(0x22, 0xC5, 0x5E));  // #22C55E
    private static readonly SolidColorBrush Grey  = new(Color.FromRgb(0x52, 0x52, 0x5B));  // #52525B

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is true ? Green : Grey;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
