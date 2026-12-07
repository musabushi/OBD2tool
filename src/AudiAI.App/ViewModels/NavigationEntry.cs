using AudiAI.Core.Models;

namespace AudiAI.App.ViewModels;

/// <summary>One entry in the sidebar. The view model is what the content area displays.</summary>
public sealed record NavigationEntry(string Key, string Title, string Glyph, object ViewModel)
{
    // Used by accessibility tools (and UI Automation) as the item's name.
    public override string ToString() => Title;
}
