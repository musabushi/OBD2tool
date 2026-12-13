using AudiAI.App.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AudiAI.App.ViewModels;

/// <summary>One entry in the sidebar. The view model is what the content area displays.</summary>
public sealed class NavigationEntry(
    string key, string labelKey, string glyph, object? viewModel, NavigationGroup group, bool enabled = true) : ObservableObject
{
    public string Key { get; } = key;
    public string Title => Group.Localization[labelKey];
    public string Glyph { get; } = glyph;
    public object? ViewModel { get; } = viewModel;
    public NavigationGroup Group { get; } = group;
    public bool IsAvailable => enabled && ViewModel is not null;
    public string AvailabilityText => Group.Localization["Shell_Planned"];

    internal void UpdateLanguage()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(AvailabilityText));
    }

    public override string ToString() => Title;
}

public sealed class NavigationGroup(string labelKey, LocalizationService localization) : ObservableObject
{
    internal LocalizationService Localization { get; } = localization;
    public string Title => Localization[labelKey];
    internal void UpdateLanguage() => OnPropertyChanged(nameof(Title));
    public override string ToString() => Title;
}
