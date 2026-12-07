using System.Collections.ObjectModel;
using AudiAI.Core.Abstractions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Serilog;

namespace AudiAI.App.ViewModels;

public sealed partial class InterfacesViewModel : ObservableObject
{
    private readonly IInterfaceDiscoveryService _discovery;

    public InterfacesViewModel(IInterfaceDiscoveryService discovery) => _discovery = discovery;

    public ObservableCollection<InterfaceRowViewModel> Interfaces { get; } = [];

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string lastScanText = "Inte skannad ännu.";

    [RelayCommand]
    public async Task RefreshAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var found = await _discovery.DiscoverAsync();
            Interfaces.Clear();
            foreach (var descriptor in found)
            {
                Interfaces.Add(new InterfaceRowViewModel(descriptor));
            }

            LastScanText = $"Senast skannad {DateTime.Now:HH:mm:ss} · {found.Count} gränssnitt";
            Log.Information("Interface discovery returned {Count} entries", found.Count);
        }
        catch (Exception ex)
        {
            LastScanText = "Skanningen misslyckades: " + ex.Message;
            Log.Error(ex, "Interface discovery failed");
        }
        finally
        {
            IsBusy = false;
        }
    }
}
