using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace BilgisayarSaglikKontrol.Wpf.Converters;

public sealed class NullToVisibilityConverter : IValueConverter
{
    public object Convert(
        object? value,
        Type targetType,
        object? parameter,
        CultureInfo culture) =>
        string.Equals(parameter?.ToString(), "Invert", StringComparison.OrdinalIgnoreCase)
            ? value is null || value is string invertedText && string.IsNullOrWhiteSpace(invertedText)
                ? Visibility.Visible
                : Visibility.Collapsed
            : value is null || value is string text && string.IsNullOrWhiteSpace(text)
                ? Visibility.Collapsed
                : Visibility.Visible;

    public object ConvertBack(
        object value,
        Type targetType,
        object parameter,
        CultureInfo culture) =>
        throw new NotSupportedException();
}
