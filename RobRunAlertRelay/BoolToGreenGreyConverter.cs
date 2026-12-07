using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace RobRunAlertRelay;

public sealed class BoolToGreenGreyConverter : IValueConverter
{
    private static readonly SolidColorBrush Green = new(Color.FromRgb(0,   229, 132));  // #00E584
    private static readonly SolidColorBrush Grey  = new(Color.FromRgb(72,  79,  88));  // #484F58

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is true ? Green : Grey;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
