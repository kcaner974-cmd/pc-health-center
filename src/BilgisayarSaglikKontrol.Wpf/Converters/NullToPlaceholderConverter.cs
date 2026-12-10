using System.Globalization;
using System.Windows.Data;

namespace BilgisayarSaglikKontrol.Wpf.Converters;

public sealed class NullToPlaceholderConverter : IValueConverter
{
    public object Convert(
        object? value,
        Type targetType,
        object? parameter,
        CultureInfo culture)
    {
        if (value is null || value is string text && string.IsNullOrWhiteSpace(text))
        {
            return "--";
        }

        return value is IFormattable formattable
            ? formattable.ToString("0.#", culture)
            : value.ToString() ?? "--";
    }

    public object ConvertBack(
        object value,
        Type targetType,
        object parameter,
        CultureInfo culture) =>
        throw new NotSupportedException();
}
