using System.Windows;

namespace AudiAI.App.Services;

internal static class UiTheme
{
    public static void Apply(ResourceDictionary resources, bool useLightTheme)
    {
        var dictionaries = resources.MergedDictionaries;
        var source = useLightTheme ? "Themes/Colors.Light.xaml" : "Themes/Colors.xaml";
        for (var index = 0; index < dictionaries.Count; index++)
        {
            var current = dictionaries[index].Source?.OriginalString;
            if (current is null || (!current.EndsWith("Themes/Colors.xaml", StringComparison.Ordinal)
                && !current.EndsWith("Themes/Colors.Light.xaml", StringComparison.Ordinal)))
            {
                continue;
            }

            if (!current.EndsWith(source, StringComparison.Ordinal))
            {
                dictionaries[index] = new ResourceDictionary
                {
                    Source = new Uri($"pack://application:,,,/AudiAI.App;component/{source}", UriKind.Absolute)
                };
            }
            return;
        }
    }
}
