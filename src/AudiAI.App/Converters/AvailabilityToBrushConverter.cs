using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using AudiAI.Core.Models;

namespace AudiAI.App.Converters;

/// <summary>Colours an interface state with the theme's semantic brushes.</summary>
public sealed class AvailabilityToBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var availability = value is InterfaceAvailability state ? state : InterfaceAvailability.NotInstalled;

        var key = availability switch
        {
            InterfaceAvailability.DriverReady or InterfaceAvailability.DevicePresent or InterfaceAvailability.Connected => "SuccessBrush",
            InterfaceAvailability.IncompatibleBitness or InterfaceAvailability.DriverMissing => "DangerBrush",
            InterfaceAvailability.NotConnected => "WarningBrush",
            _ => "TextSecondaryBrush"
        };

        return Application.Current?.TryFindResource(key) as Brush ?? Brushes.Gray;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
