using System;
using System.Windows.Markup;
using AudiAI.App.Services;

namespace AudiAI.App.Converters;

/// <summary>Markup extension for localization in XAML.</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class LocExtension : MarkupExtension
{
    public string Key { get; set; } = string.Empty;

    public LocExtension() { }

    public LocExtension(string key)
    {
        Key = key;
    }

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        if (string.IsNullOrEmpty(Key))
        {
            return string.Empty;
        }

        var loc = new LocalizationService();
        return loc.GetString(Key);
    }
}
