using System.Globalization;
using System.Resources;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AudiAI.App.Services;

/// <summary>
/// Localization service using .resx resource files.
/// </summary>
public sealed class LocalizationService : ObservableObject
{
    private readonly ResourceManager _resourceManager;
    private CultureInfo _currentCulture;

    public LocalizationService()
    {
        _resourceManager = new ResourceManager("AudiAI.App.Resources.Strings", typeof(LocalizationService).Assembly);
        _currentCulture = CultureInfo.GetCultureInfo("sv-SE");
    }

    public CultureInfo CurrentCulture
    {
        get => _currentCulture;
        set
        {
            if (value is null)
            {
                throw new ArgumentNullException(nameof(value));
            }
            if (SetProperty(ref _currentCulture, value))
            {
                OnPropertyChanged("Item[]");
            }
        }
    }

    public string this[string key] => GetString(key);

    public string GetString(string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return string.Empty;
        }

        var value = _resourceManager.GetString(key, _currentCulture);
        return value ?? key; // Fallback to key if not found
    }

    public string GetString(string key, params object[] args)
    {
        var format = GetString(key);
        if (args is null || args.Length == 0)
        {
            return format;
        }
        return string.Format(_currentCulture, format, args);
    }

    public void SetCulture(string cultureName)
    {
        if (string.IsNullOrWhiteSpace(cultureName))
        {
            CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");
            return;
        }

        try
        {
            CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
        }
        catch
        {
            CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");
        }
    }
}
