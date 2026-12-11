using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using AudiAI.Core.Models;

namespace AudiAI.App.Converters;

/// <summary>Colours a live sensor tile with the theme's semantic brushes.</summary>
public sealed class ReadingStatusToBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var status = value is ReadingStatus s ? s : ReadingStatus.Disconnected;

        var key = status switch
        {
            ReadingStatus.Live => "SuccessBrush",
            ReadingStatus.Unsupported => "WarningBrush",
            ReadingStatus.Error => "DangerBrush",
            _ => "TextSecondaryBrush"
        };

        return Application.Current?.TryFindResource(key) as Brush ?? Brushes.Gray;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
