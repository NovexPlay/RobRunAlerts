using System.Globalization;
using System.Windows.Data;

namespace RobRunAlertRelay;

public sealed class BoolToStringConverter(string whenTrue, string whenFalse) : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is true ? whenTrue : whenFalse;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
