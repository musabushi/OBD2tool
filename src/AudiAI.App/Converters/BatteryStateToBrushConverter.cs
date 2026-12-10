using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using AudiAI.App.Services;

namespace AudiAI.App.Converters;

/// <summary>Colours the corner battery gauge with the theme's semantic brushes.</summary>
public sealed class BatteryStateToBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var state = value is BatteryGaugeState s ? s : BatteryGaugeState.NoSession;

        var key = state switch
        {
            BatteryGaugeState.Ok => "SuccessBrush",
            BatteryGaugeState.Low => "WarningBrush",
            BatteryGaugeState.Critical => "DangerBrush",
            _ => "TextSecondaryBrush"
        };

        return Application.Current?.TryFindResource(key) as Brush ?? Brushes.Gray;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
