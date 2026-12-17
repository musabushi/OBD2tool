using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace AudiAI.App.Converters;

/// <summary>
/// Converts an enum value to Visibility. Returns Visible when the enum matches the ConverterParameter, otherwise Collapsed.
/// Usage: <Border Visibility="{Binding MyEnum, Converter={StaticResource EnumToVisibilityConverter}, ConverterParameter=MyValue}" />
/// </summary>
public sealed class EnumToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is Enum enumValue && parameter is string paramStr)
        {
            if (Enum.TryParse(enumValue.GetType(), paramStr, true, out var paramEnum))
            {
                return enumValue.Equals(paramEnum) ? Visibility.Visible : Visibility.Collapsed;
            }
        }
        return Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}