using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace BilgisayarSaglikKontrol.Wpf.Converters;

public sealed class CollectionVisibilityConverter : IValueConverter
{
    public object Convert(
        object? value,
        Type targetType,
        object? parameter,
        CultureInfo culture)
    {
        bool hasItems = value switch
        {
            int count => count > 0,
            ICollection collection => collection.Count > 0,
            IEnumerable enumerable => HasAny(enumerable),
            _ => false
        };
        bool invert = string.Equals(
            parameter?.ToString(),
            "Empty",
            StringComparison.OrdinalIgnoreCase);
        return hasItems != invert ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(
        object value,
        Type targetType,
        object parameter,
        CultureInfo culture) =>
        throw new NotSupportedException();

    private static bool HasAny(IEnumerable enumerable)
    {
        IEnumerator enumerator = enumerable.GetEnumerator();
        try
        {
            return enumerator.MoveNext();
        }
        finally
        {
            (enumerator as IDisposable)?.Dispose();
        }
    }
}
