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

    /// <summary>True when a session is currently open for the given row's interface.</summary>
    public bool IsConnected(InterfaceRowViewModel row) =>
        row is not null && row.IsConnected;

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

            Interfaces.Clear();
            foreach (var descriptor in discovered)
            {
                var row = new InterfaceRowViewModel(descriptor);
                // Keep the session state across a rescan: an open session is still open.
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

        if (!row.IsConnected)
        {
            ConnectionStatusText = $"Ingen session är öppen för {row.DisplayName}.";
            return;
        }

        var interfaceId = row.Descriptor.Id;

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
