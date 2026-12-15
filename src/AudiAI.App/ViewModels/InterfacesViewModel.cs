using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using AudiAI.App.Services;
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
    private readonly DiagnosticWorkspace? _workspace;
    private readonly bool _qualifyVwTp20;
    private readonly HashSet<string> _connectedInterfaceIds = new(StringComparer.Ordinal);
    private bool _qualificationAttempted;

    internal bool IsTp20Qualification => _qualifyVwTp20;

    public InterfacesViewModel(
        IInterfaceDiscoveryService discovery,
        IDiagnosticSessionManager? sessions = null,
        DiagnosticWorkspace? workspace = null,
        bool qualifyVwTp20 = false)
    {
        _discovery = discovery;
        _sessions = sessions;
        _workspace = workspace;
        _qualifyVwTp20 = qualifyVwTp20;
        if (qualifyVwTp20)
        {
            ConnectionStatusText = "VW TP 2.0-prov: välj Anslut på VAS-raden för kanalstart och en läsning av ECU 01 (1A 9B).";
        }
    }

    public ObservableCollection<InterfaceRowViewModel> Interfaces { get; } = [];

    internal void MarkSessionClosed(string interfaceId)
    {
        _connectedInterfaceIds.Remove(interfaceId);
        foreach (var row in Interfaces.Where(row => row.Descriptor.Id == interfaceId))
        {
            row.IsConnected = false;
        }
    }

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private bool hasDiscoveryError;

    [ObservableProperty]
    private DateTimeOffset? lastSessionOpenedAt;

    [ObservableProperty]
    private string lastScanText = "Inte skannad ännu.";

    [ObservableProperty]
    private string connectionStatusText = "Ingen session öppnad.";

    /// <summary>
    /// When enabled, pressing <c>Uppdatera</c> also opens the first J2534 interface that answers.
    /// The initial scan at startup never connects on its own, so no hardware is touched until the
    /// user asks for it.
    /// </summary>
    [ObservableProperty]
    private bool autoConnect = true;

    [RelayCommand]
    public Task RefreshAsync() => RefreshCoreAsync(autoConnect: false);

    /// <summary>Explicit rescan. Connects automatically when <see cref="AutoConnect"/> is on.</summary>
    [RelayCommand]
    public Task ScanAsync() => RefreshCoreAsync(AutoConnect);

    private async Task RefreshCoreAsync(bool autoConnect)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        HasDiscoveryError = false;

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

            if (autoConnect)
            {
                await AutoConnectAsync();
            }
        }
        catch (Exception ex)
        {
            LastScanText = $"Skanna misslyckades: {ex.Message}";
            HasDiscoveryError = true;
            Log.Error(ex, "Interface discovery failed");
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Tries the J2534 interfaces in order until one opens. Only one session can be open at a
    /// time, so the first that answers wins and the rest are left alone.
    /// </summary>
    private async Task AutoConnectAsync()
    {
        if (_qualifyVwTp20 || _sessions is null || _connectedInterfaceIds.Count > 0)
        {
            return;
        }

        foreach (var row in Interfaces
            .Where(r => r.Descriptor.Technology == "J2534" && r.IsSessionCapable)
            .ToList())
        {
            await ConnectAsync(row);
            if (row.IsConnected)
            {
                return;
            }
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

        if (_qualifyVwTp20)
        {
            if (row.Descriptor.Technology == "VAS 6154")
            {
                await ConnectQualifiedTp20Async(row);
            }
            return;
        }

        var interfaceId = row.Descriptor.Id;

        row.IsConnecting = true;
        row.HasError = false;

        try
        {
            await _sessions.OpenSession(interfaceId);
            LastSessionOpenedAt = DateTimeOffset.UtcNow;
            _connectedInterfaceIds.Add(interfaceId);
            row.IsConnected = true;
            ConnectionStatusText = $"Session öppnad för {row.DisplayName}. Ingen biltrafik har skickats.";
            Log.Information("Opened diagnostic session for {InterfaceId}", interfaceId);
        }
        catch (Exception ex)
        {
            row.HasError = true;
            ConnectionStatusText = $"Anslutning misslyckades för {row.DisplayName}: {ex.Message}";
            Log.Error(ex, "Failed to open session for {InterfaceId}", interfaceId);
        }
        finally
        {
            row.IsConnecting = false;
        }
    }

    private async Task ConnectQualifiedTp20Async(InterfaceRowViewModel row)
    {
        if (_workspace is null || _sessions is null || row.IsConnecting || row.IsConnected)
        {
            return;
        }
        if (_qualificationAttempted)
        {
            ConnectionStatusText = "VW TP 2.0-provet är redan utfört i den här körningen.";
            return;
        }
        _qualificationAttempted = true;

        var id = row.Descriptor.Id;
        IKwpIdentificationSession? session = null;
        row.IsConnecting = true;
        row.HasError = false;
        try
        {
            session = await _sessions.OpenQualifiedTp20Session(id);
            LastSessionOpenedAt = DateTimeOffset.UtcNow;
            _connectedInterfaceIds.Add(id);
            row.IsConnected = true;
            row.IsConnecting = false;
            ConnectionStatusText = "VW TP 2.0-kanalen är öppen. ECU-identifikation väntar.";
            _workspace.UpdateSession(id);
            var result = await _workspace.ReadKwpIdentificationAsync(session);
            if (result.Identification is { } ecu && result.Success)
            {
                ConnectionStatusText = $"ECU 01 identifierad via VW TP 2.0: {ecu.Component} · {ecu.PartNumber} · {ecu.SoftwareVersion}.";
                return;
            }
            throw new InvalidOperationException(result.Message);
        }
        catch (Exception ex)
        {
            var message = ex.Message;
            if (session is not null)
            {
                try
                {
                    await _sessions.CloseSessionIfCurrentAsync(id, session);
                }
                catch (Exception close)
                {
                    message += $" Städning: {close.Message}";
                }
                if (_sessions.TryGetOpenSession(id) is null)
                {
                    MarkSessionClosed(id);
                    row.IsConnected = false;
                    if (ReferenceEquals(_workspace.Session, session))
                    {
                        _workspace.UpdateSession(null);
                    }
                }
            }
            row.HasError = true;
            ConnectionStatusText = $"VW TP 2.0-provet avslutades: {message}";
            Log.Warning("VW TP 2.0 qualification for {InterfaceId}: {Outcome}", id, message);
        }
        finally
        {
            row.IsConnecting = false;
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

        row.IsConnecting = true;
        row.HasError = false;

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
            row.HasError = true;
            ConnectionStatusText = $"Frånkoppling misslyckades för {row.DisplayName}: {ex.Message}";
            Log.Error(ex, "Failed to close session for {InterfaceId}", interfaceId);
        }
        finally
        {
            row.IsConnecting = false;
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
