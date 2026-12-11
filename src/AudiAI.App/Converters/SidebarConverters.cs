using System;
using System.Globalization;
using System.Windows.Data;

namespace AudiAI.App.Converters;

/// <summary>Converts a boolean (collapsed state) to sidebar width.</summary>
public sealed class SidebarWidthConverter : IValueConverter
{
    public double CollapsedWidth { get; set; } = 56;
    public double ExpandedWidth { get; set; } = 240;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool isCollapsed)
        {
            return isCollapsed ? CollapsedWidth : ExpandedWidth;
        }
        return ExpandedWidth;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

/// <summary>Converts boolean to expand/collapse tooltip text.</summary>
public sealed class SidebarTooltipConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool isCollapsed)
        {
            return isCollapsed ? "Expandera" : "Kollapsa";
        }
        return "Kollapsa";
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}