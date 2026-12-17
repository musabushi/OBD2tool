using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace AudiAI.App.Converters;

/// <summary>
/// Inverts a boolean value and converts to <see cref="Visibility"/>.
/// True → Collapsed, False → Visible.
/// </summary>
public sealed class InverseBoolToVisConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var b = value is bool v && v;
        return b ? Visibility.Collapsed : Visibility.Visible;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}