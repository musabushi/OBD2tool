using System.Collections.ObjectModel;
using System.Collections.Generic;
using AudiAI.Communication.Sessions;
using AudiAI.Core.Abstractions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Serilog;

namespace AudiAI.App.ViewModels;

public sealed partial class InterfacesViewModel : ObservableObject
{
    private readonly IInterfaceDiscoveryService _discovery;
    private readonly IDiagnosticSessionManager? _sessions;
    private readonly HashSet<string> _connectedInterfaceIds = [];

    public InterfacesViewModel(
        IInterfaceDiscoveryService discovery,
        IDiagnosticSessionManager? sessions = null)
    {
        _discovery = discovery;
        _sessions = sessions;
    }

    public ObservableCollection<InterfaceRowViewModel> Interfaces { get; } = [];

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string lastScanText = "Inte skannad ännu.";

    /// <summary>True when a session is currently open for the given row's interface.</summary>
    public bool IsConnected(InterfaceRowViewModel row) =>
        row is not null && _connectedInterfaceIds.Contains(row.Descriptor.Id);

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

    /// <summary>Opens the diagnostic session for <paramref name="row"/>'s interface.</summary>
    /// <remarks>
    /// Never auto-connects at startup; the user invokes this consciously per interface.
    /// J2534 and VAS sessions are kept fully separate by the session manager.
    /// </remarks>
    [RelayCommand]
    public async Task ConnectAsync(InterfaceRowViewModel row)
    {
        if (row is null || _sessions is null)
        {
            return;
        }

        var interfaceId = row.Descriptor.Id;

        try
        {
            await _sessions.OpenSession(interfaceId);
            _connectedInterfaceIds.Add(interfaceId);
            Log.Information("Opened diagnostic session for {InterfaceId}", interfaceId);
        }
        catch (Exception ex)
        {
            LastScanText = $"Anslutning misslyckades för {row.DisplayName}: {ex.Message}";
            Log.Error(ex, "Failed to open session for {InterfaceId}", interfaceId);
        }
    }
}
