using AudiAI.App.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AudiAI.App.ViewModels;

/// <summary>One entry in the sidebar. The view model is what the content area displays.</summary>
public sealed class NavigationEntry(
    string key, string labelKey, string glyph, object? viewModel, NavigationGroup group, bool enabled = true) : ObservableObject
{
    private bool _isGroupExpanded = true;

    public string Key { get; } = key;
    public string Title => Group.Localization[labelKey];
    public string Glyph { get; } = glyph;
    public object? ViewModel { get; } = viewModel;
    public NavigationGroup Group { get; } = group;
    public bool IsAvailable => enabled && ViewModel is not null;
    public string AvailabilityText => Group.Localization["Shell_Planned"];

    /// <summary>Mirrors <see cref="NavigationGroup.IsExpanded"/> so the list can hide entries of
    /// a collapsed category without filtering (the page list itself never changes).</summary>
    public bool IsGroupExpanded
    {
        get => _isGroupExpanded;
        internal set => SetProperty(ref _isGroupExpanded, value);
    }

    internal void UpdateLanguage()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(AvailabilityText));
    }

    public override string ToString() => Title;
}

/// <summary>A collapsible navigation category. Collapsing only affects presentation; every page
/// stays in <see cref="MainViewModel.Pages"/> and stays reachable through commands.</summary>
public sealed class NavigationGroup(string labelKey, LocalizationService localization) : ObservableObject
{
    private readonly List<NavigationEntry> _entries = [];
    private bool _isExpanded = true;

    internal LocalizationService Localization { get; } = localization;
    public string Title => Localization[labelKey];
    public string Chevron => IsExpanded ? "\uE70E" : "\uE70D";
    public bool HasMultiplePages => _entries.Count > 1;

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (!SetProperty(ref _isExpanded, value))
            {
                return;
            }

            OnPropertyChanged(nameof(Chevron));
            foreach (var entry in _entries)
            {
                entry.IsGroupExpanded = value;
            }
        }
    }

    internal void Register(NavigationEntry entry)
    {
        _entries.Add(entry);
        entry.IsGroupExpanded = IsExpanded;
    }

    internal void UpdateLanguage()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(HasMultiplePages));
    }

    public override string ToString() => Title;
}
