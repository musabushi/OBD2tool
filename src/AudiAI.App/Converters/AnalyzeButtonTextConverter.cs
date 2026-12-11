using System;
using System.Globalization;
using System.Windows.Data;

namespace AudiAI.App.Converters;

/// <summary>Converts the IsAnalyzing boolean to the analyze button text.</summary>
public sealed class AnalyzeButtonTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool isAnalyzing && isAnalyzing)
        {
            return "Analyserar…";
        }

        return "Hämta data och analysera";
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
