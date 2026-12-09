using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using AudiAI.Communication.Sessions;
using AudiAI.Core.Abstractions;
using AudiAI.Core.ObdII;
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

    [ObservableProperty]
    private string obdIIResponseText = "Ingen OBD-II-förfrågan skickad ännu.";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSendObdII))]
    private InterfaceRowViewModel? obdIISelectedRow;

    public bool CanSendObdII => ObdIISelectedRow is not null && ObdIISelectedRow.IsConnected;

    /// <summary>Sends an OBD-II request over the selected row's open session.</summary>
    [RelayCommand]
    public async Task SendObdIIRequestAsync(InterfaceRowViewModel row)
    {
        if (row is null || _sessions is null)
        {
            return;
        }

        var interfaceId = row.Descriptor.Id;

        var isActuallyOpen = await _sessions.TryGetSessionIsOpen(interfaceId);
        if (!isActuallyOpen)
        {
            ObdIIResponseText = $"Ingen öppen session för {row.DisplayName}. Anslut först.";
            return;
        }

        ObdIISelectedRow = row;

        // Default: Mode 01 PID 0x00 (Supported PIDs)
        var request = new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x00);

        try
        {
            var result = await _sessions.SendObdRequestAsync(interfaceId, request, TimeSpan.FromSeconds(5));
            if (result.Success && result.Response is not null)
            {
                ObdIIResponseText = $"Svar: Mode=0x{result.Response.Mode:X2}, PID=0x{result.Response.Pid:X2}, Data={Convert.ToHexString(result.Response.Data.ToArray())}";
            }
            else
            {
                ObdIIResponseText = $"Misslyckades: {result.Message}";
            }
        }
        catch (Exception ex)
        {
            ObdIIResponseText = $"Fel: {ex.Message}";
            Log.Error(ex, "OBD-II request failed for {InterfaceId}", interfaceId);
        }
    }

    /// <summary>Sends Mode 01 PID 0x0C (Engine RPM) over the selected row's open session.</summary>
    [RelayCommand]
    public async Task SendEngineRpmAsync(InterfaceRowViewModel row)
    {
        if (row is null || _sessions is null)
        {
            return;
        }

        var interfaceId = row.Descriptor.Id;

        var isActuallyOpen = await _sessions.TryGetSessionIsOpen(interfaceId);
        if (!isActuallyOpen)
        {
            ObdIIResponseText = $"Ingen öppen session för {row.DisplayName}. Anslut först.";
            return;
        }

        ObdIISelectedRow = row;

        var request = new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x0C);

        try
        {
            var result = await _sessions.SendObdRequestAsync(interfaceId, request, TimeSpan.FromSeconds(5));
            if (result.Success && result.Response is not null && result.Response.Data.Count >= 2)
            {
                var raw = (ushort)((result.Response.Data[0] << 8) | result.Response.Data[1]);
                var rpm = raw * 0.25;
                ObdIIResponseText = $"Motorvarvtal: {rpm:F1} rpm (Data={Convert.ToHexString(result.Response.Data.ToArray())})";
            }
            else
            {
                ObdIIResponseText = result.Success ? $"Oväntat svar: {Convert.ToHexString(result.Response?.Data.ToArray() ?? Array.Empty<byte>())}" : $"Misslyckades: {result.Message}";
            }
        }
        catch (Exception ex)
        {
            ObdIIResponseText = $"Fel: {ex.Message}";
            Log.Error(ex, "Engine RPM request failed for {InterfaceId}", interfaceId);
        }
    }

    /// <summary>Sends Mode 03 (Confirmed DTCs) over the selected row's open session.</summary>
    [RelayCommand]
    public async Task SendConfirmedDtcsAsync(InterfaceRowViewModel row)
    {
        if (row is null || _sessions is null)
        {
            return;
        }

        var interfaceId = row.Descriptor.Id;

        var isActuallyOpen = await _sessions.TryGetSessionIsOpen(interfaceId);
        if (!isActuallyOpen)
        {
            ObdIIResponseText = $"Ingen öppen session för {row.DisplayName}. Anslut först.";
            return;
        }

        ObdIISelectedRow = row;

        var request = new ObdIIRequest(ObdIIMode.ShowConfirmedDTCs, 0x00);

        try
        {
            var result = await _sessions.SendObdRequestAsync(interfaceId, request, TimeSpan.FromSeconds(5));
            if (result.Success && result.Response is not null)
            {
                var data = result.Response.Data.ToArray();
                var dtcs = new List<string>();
                for (var i = 0; i + 2 < data.Length; i += 3)
                {
                    dtcs.Add(ObdIIProtocol.DecodeDtc(data[i], data[i + 1]));
                }
                ObdIIResponseText = $"Bekräftade felkoder: {string.Join(", ", dtcs)} (Data={Convert.ToHexString(data)})";
            }
            else
            {
                ObdIIResponseText = result.Success ? $"Oväntat svar: {Convert.ToHexString(result.Response?.Data.ToArray() ?? Array.Empty<byte>())}" : $"Misslyckades: {result.Message}";
            }
        }
        catch (Exception ex)
        {
            ObdIIResponseText = $"Fel: {ex.Message}";
            Log.Error(ex, "Confirmed DTCs request failed for {InterfaceId}", interfaceId);
        }
    }

    /// <summary>Sends Mode 09 PID 0x02 (VIN) over the selected row's open session.</summary>
    [RelayCommand]
    public async Task SendVinRequestAsync(InterfaceRowViewModel row)
    {
        if (row is null || _sessions is null)
        {
            return;
        }

        var interfaceId = row.Descriptor.Id;

        var isActuallyOpen = await _sessions.TryGetSessionIsOpen(interfaceId);
        if (!isActuallyOpen)
        {
            ObdIIResponseText = $"Ingen öppen session för {row.DisplayName}. Anslut först.";
            return;
        }

        ObdIISelectedRow = row;

        var request = new ObdIIRequest(ObdIIMode.RequestVehicleInformation, 0x02);

        try
        {
            var result = await _sessions.SendObdRequestAsync(interfaceId, request, TimeSpan.FromSeconds(5));
            if (result.Success && result.Response is not null)
            {
                var data = result.Response.Data.ToArray();
                if (data.Length >= 2 && data[0] == 0x49 && data[1] == 0x02)
                {
                    var vin = Encoding.ASCII.GetString(data, 2, data.Length - 2).TrimEnd('\0');
                    ObdIIResponseText = $"VIN: {vin} (Data={Convert.ToHexString(data)})";
                }
                else
                {
                    ObdIIResponseText = $"Svar: Mode=0x{result.Response.Mode:X2}, PID=0x{result.Response.Pid:X2}, Data={Convert.ToHexString(data)}";
                }
            }
            else
            {
                ObdIIResponseText = result.Success ? $"Oväntat svar: {Convert.ToHexString(result.Response?.Data.ToArray() ?? Array.Empty<byte>())}" : $"Misslyckades: {result.Message}";
            }
        }
        catch (Exception ex)
        {
            ObdIIResponseText = $"Fel: {ex.Message}";
            Log.Error(ex, "VIN request failed for {InterfaceId}", interfaceId);
        }
    }
}
