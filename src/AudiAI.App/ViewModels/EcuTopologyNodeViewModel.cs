using System.Collections.ObjectModel;
using System.Globalization;
using AudiAI.App.Services;
using AudiAI.Vehicle;
using AudiAI.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AudiAI.App.ViewModels;

/// <summary>
/// View model for a single ECU node in the topology visualization.
/// Contains both VAG logical addressing and physical CAN IDs, plus verification state.
/// </summary>
public sealed partial class EcuTopologyNodeViewModel : ObservableObject
{
    public EcuTopologyNodeViewModel(
        int? logicalAddress,
        uint canRequestId,
        uint? canResponseId,
        string diagnosticProtocol,
        string name,
        string? vin,
        int? faultCount,
        EcuVerificationState verificationState)
    {
        LogicalAddress = logicalAddress;
        CanRequestId = canRequestId;
        CanResponseId = canResponseId;
        DiagnosticProtocol = diagnosticProtocol;
        Name = name;
        Vin = vin;
        FaultCount = faultCount;
        VerificationState = verificationState;
    }

    /// <summary>VAG logical ECU address (e.g., 0x01 for Engine, 0x02 for Transmission).</summary>
    public int? LogicalAddress { get; }

    /// <summary>Physical CAN request ID used for diagnostic communication (e.g., 0x7E0).</summary>
    public uint CanRequestId { get; }

    /// <summary>Physical CAN response ID used for diagnostic communication (e.g., 0x7E8).</summary>
    public uint? CanResponseId { get; }

    /// <summary>Diagnostic protocol used (KWP2000, UDS, TP2.0).</summary>
    public string DiagnosticProtocol { get; }

    /// <summary>Display name from catalogue (e.g., "01 – Motor").</summary>
    public string Name { get; }

    /// <summary>Vehicle Identification Number read via UDS 0x22 F190, or null if not read.</summary>
    public string? Vin { get; }

    /// <summary>Number of fault codes read. Null = unknown (never display as 0).</summary>
    public int? FaultCount { get; }

    /// <summary>Verification state of this ECU.</summary>
    public EcuVerificationState VerificationState { get; }

    [ObservableProperty]
    private bool _isSelected;

    private LocalizationService? _text;
    public string VerificationStateDisplay => (_text ??= new LocalizationService())[VerificationState switch
    {
        EcuVerificationState.Discovered => "EcuTopology_VerificationDiscovered",
        EcuVerificationState.Verified => "EcuTopology_VerificationVerified",
        EcuVerificationState.Simulated => "EcuTopology_VerificationSimulated",
        _ => "EcuTopology_VerificationCatalogue"
    }];

    internal void RefreshLanguage() => OnPropertyChanged(nameof(VerificationStateDisplay));

    // UdsCatalogue only documents the A3 8P. Shared targets and functional broadcasts
    // cannot identify a controller. Never calculate a response address from a request.
    internal static ObservableCollection<EcuTopologyNodeViewModel> Build(
        VehicleProfile? profile, AutoScanResult? scan, LocalizationService text)
    {
        ObservableCollection<EcuTopologyNodeViewModel> nodes = [];
        if (profile is not { Manufacturer: "Audi", Model: "A3 8P", Platform: "PQ35" })
        {
            return nodes;
        }

        foreach (var group in UdsCatalogue.Ecus.GroupBy(ecu => ecu.CanId))
        {
            var entry = group.First();
            if (group.Count() != 1 || entry.Name.Contains(" / ", StringComparison.Ordinal)
                || entry.Name.Contains("funktionell", StringComparison.OrdinalIgnoreCase)
                || entry.Name.Length < 5 || entry.Name[2..5] != " – "
                || !int.TryParse(entry.Name.AsSpan(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var logical))
            {
                continue;
            }

            var state = EcuVerificationState.CatalogueExpected;
            int? faults = null;
            uint? response = null;
            var rows = scan?.Results.Where(row => row.CanId == entry.CanId).ToArray();
            if (scan?.Source is { Route: var route } && route.RequestCanId == entry.CanId
                && route.ResponseCanId > 0 && rows is [var row]
                && row.Status is AutoScanEcuStatus.Responded or AutoScanEcuStatus.Ok or AutoScanEcuStatus.Fault)
            {
                response = (uint)route.ResponseCanId;
                faults = row.VerifiedDtcCount is >= 0 ? row.VerifiedDtcCount : null;
                state = route.IsSimulated ? EcuVerificationState.Simulated
                    : faults.HasValue ? EcuVerificationState.Verified : EcuVerificationState.Discovered;
            }

            nodes.Add(new(logical, (uint)entry.CanId, response, response.HasValue ? "UDS" : "—",
                entry.Name[5..], null, faults, state) { _text = text });
        }

        return nodes;
    }

    /// <summary>Brush key for the verification state color.</summary>
    public string VerificationStateBrushKey => VerificationState switch
    {
        EcuVerificationState.CatalogueExpected => "TextMutedBrush",
        EcuVerificationState.Discovered => "SecondaryBrush",
        EcuVerificationState.Verified => "SuccessBrush",
        EcuVerificationState.Simulated => "SecondaryBrush",
        _ => "TextMutedBrush"
    };

    /// <summary>Fault count display — only shown when HasValue.</summary>
    public string FaultCountDisplay => FaultCount.HasValue ? FaultCount.Value.ToString() : string.Empty;

    /// <summary>True when fault count is known (shows badge).</summary>
    public bool HasFaultCount => FaultCount.HasValue;

    /// <summary>Logical address formatted as hex (e.g., "0x01").</summary>
    public string LogicalAddressHex => LogicalAddress is { } id ? $"0x{id:X2}" : "—";

    /// <summary>CAN request ID formatted as hex (e.g., "0x7E0").</summary>
    public string CanRequestIdHex => $"0x{CanRequestId:X3}";

    /// <summary>CAN response ID formatted as hex (e.g., "0x7E8").</summary>
    public string CanResponseIdHex => CanResponseId is { } id ? $"0x{id:X3}" : "—";
}
