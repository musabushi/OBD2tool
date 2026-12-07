using CommunityToolkit.Mvvm.ComponentModel;

namespace AudiAI.App.ViewModels;

/// <summary>A page that is honestly marked as not implemented yet.</summary>
public class PlaceholderPageViewModel : ObservableObject
{
    public PlaceholderPageViewModel(string title, string description, string phase)
    {
        Title = title;
        Description = description;
        Phase = phase;
    }

    public string Title { get; }

    public string Description { get; }

    public string Phase { get; }

    public string Body =>
        "Den här vyn är en platshållare. Funktionen är medvetet inte byggd ännu och "
        + "aktiveras först när föregående fas är verifierad mot fordon eller dokumenterad API.";
}

public sealed class DiagnosticsViewModel : PlaceholderPageViewModel
{
    public DiagnosticsViewModel()
        : base(
            "Diagnostik",
            "Läsning av felkoder, frysta data och livedata via standardiserat OBD-II.",
            "Fas 4")
    {
    }
}

public sealed class AiMechanicViewModel : PlaceholderPageViewModel
{
    public AiMechanicViewModel()
        : base(
            "AI-mekaniker",
            "AI-analys av felkoder och mätvärden med rangordnade hypoteser och tydlig osäkerhet.",
            "Fas 7")
    {
    }
}

public sealed class HistoryViewModel : PlaceholderPageViewModel
{
    public HistoryViewModel()
        : base(
            "Historik",
            "Diagnostikhistorik, reparationsanteckningar och PDF-rapporter.",
            "Fas 8")
    {
    }
}
