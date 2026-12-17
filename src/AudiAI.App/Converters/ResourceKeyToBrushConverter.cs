using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace AudiAI.App.Converters;

/// <summary>
/// Resolves a resource key (string) to a <see cref="Brush"/> from the current application resources.
/// Used to bind enum-based brush keys like "SuccessBrush", "SecondaryBrush" directly in XAML.
/// </summary>
public sealed class ResourceKeyToBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string key && !string.IsNullOrEmpty(key))
        {
            return Application.Current?.TryFindResource(key) as Brush ?? Brushes.Gray;
        }
        return Brushes.Gray;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}