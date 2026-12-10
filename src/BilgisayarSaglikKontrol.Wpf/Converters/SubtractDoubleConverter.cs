using System.Globalization;
using System.Windows.Data;

namespace BilgisayarSaglikKontrol.Wpf.Converters;

public sealed class SubtractDoubleConverter : IValueConverter
{
    public object Convert(
        object? value,
        Type targetType,
        object? parameter,
        CultureInfo culture)
    {
        if (value is not double width || width <= 0)
        {
            return double.NaN;
        }

        double offset = double.TryParse(
            parameter?.ToString(),
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out double parsedOffset)
            ? parsedOffset
            : 0D;
        return Math.Max(0D, width - offset);
    }

    public object ConvertBack(
        object value,
        Type targetType,
        object parameter,
        CultureInfo culture) =>
        throw new NotSupportedException();
}
