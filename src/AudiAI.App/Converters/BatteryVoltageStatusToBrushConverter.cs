using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using AudiAI.Core.ObdII;

namespace AudiAI.App.Converters;

/// <summary>Colours the dashboard battery card with the theme's semantic brushes.</summary>
public sealed class BatteryVoltageStatusToBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var status = value is BatteryVoltageStatus s ? s : BatteryVoltageStatus.Disconnected;

        var key = status switch
        {
            BatteryVoltageStatus.Live => "SuccessBrush",
            BatteryVoltageStatus.Unsupported => "WarningBrush",
            BatteryVoltageStatus.Error => "DangerBrush",
            _ => "TextSecondaryBrush"
        };

        return Application.Current?.TryFindResource(key) as Brush ?? Brushes.Gray;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
