using System.Collections.Generic;
using System.Collections.ObjectModel;
using AudiAI.Communication.Sessions;
using AudiAI.Core.Abstractions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Serilog;

namespace AudiAI.App.ViewModels;

/// <summary>View model for the interface list and per-interface diagnostic sessions.</summary>
public sealed partial class InterfacesViewModel : ObservableObject
{
    private readonly IInterfaceDiscoveryService _discovery;
    private readonly IDiagnosticSessionManager? _sessions;
    private readonly HashSet<string> _connectedInterfaceIds = new(StringComparer.Ordinal);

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

    [ObservableProperty]
    private string connectionStatusText = "Ingen session öppnad.";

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
            var discovered = await _discovery.DiscoverAsync();

            // Sync connected state with actual session health before rebuilding rows.
            // If a transport died (bridge process or TCP peer), clear the stale flag.
            if (_sessions is not null)
            {
                var toRemove = new List<string>();
                foreach (var id in _connectedInterfaceIds)
                {
                    if (!await _sessions.TryGetSessionIsOpen(id))
                    {
                        toRemove.Add(id);
                        Log.Warning("Session for {InterfaceId} is no longer open; clearing stale state.", id);
                    }
                }
                foreach (var id in toRemove)
                {
                    _connectedInterfaceIds.Remove(id);
                }
            }

            Interfaces.Clear();
            foreach (var descriptor in discovered)
            {
                var row = new InterfaceRowViewModel(descriptor);
                row.IsConnected = _connectedInterfaceIds.Contains(descriptor.Id);
                Interfaces.Add(row);
            }

            LastScanText = $"Senast skannad {DateTime.Now:HH:mm:ss} - {Interfaces.Count} gränssnitt hittade.";
        }
        catch (Exception ex)
        {
            LastScanText = $"Skanna misslyckades: {ex.Message}";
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
        if (row is null)
        {
            return;
        }

        if (_sessions is null)
        {
            ConnectionStatusText = "Sessionshanteraren är inte tillgänglig i denna miljö.";
            return;
        }

        var interfaceId = row.Descriptor.Id;

        try
        {
            await _sessions.OpenSession(interfaceId);
            _connectedInterfaceIds.Add(interfaceId);
            row.IsConnected = true;
            ConnectionStatusText = $"Session öppnad för {row.DisplayName}. Ingen biltrafik har skickats.";
            Log.Information("Opened diagnostic session for {InterfaceId}", interfaceId);
        }
        catch (Exception ex)
        {
            ConnectionStatusText = $"Anslutning misslyckades för {row.DisplayName}: {ex.Message}";
            Log.Error(ex, "Failed to open session for {InterfaceId}", interfaceId);
        }
    }

    /// <summary>Closes the diagnostic session bound to <paramref name="row"/>'s interface.</summary>
    [RelayCommand]
    public async Task DisconnectAsync(InterfaceRowViewModel row)
    {
        if (row is null || _sessions is null)
        {
            return;
        }

        var interfaceId = row.Descriptor.Id;

        // Verify the session is actually alive before treating it as connected.
        var isActuallyOpen = await _sessions.TryGetSessionIsOpen(interfaceId);
        if (!isActuallyOpen)
        {
            _connectedInterfaceIds.Remove(interfaceId);
            row.IsConnected = false;
            ConnectionStatusText = $"Ingen session är öppen för {row.DisplayName}.";
            return;
        }

        try
        {
            await _sessions.CloseSession(interfaceId);
            _connectedInterfaceIds.Remove(interfaceId);
            row.IsConnected = false;
            ConnectionStatusText = $"Session stängd för {row.DisplayName}.";
            Log.Information("Closed diagnostic session for {InterfaceId}", interfaceId);
        }
        catch (Exception ex)
        {
            ConnectionStatusText = $"Frånkoppling misslyckades för {row.DisplayName}: {ex.Message}";
            Log.Error(ex, "Failed to close session for {InterfaceId}", interfaceId);
        }
    }
}
