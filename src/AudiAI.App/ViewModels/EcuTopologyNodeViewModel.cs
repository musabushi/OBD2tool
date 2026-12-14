using System.ComponentModel;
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
        int logicalAddress,
        uint canRequestId,
        uint canResponseId,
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
    public int LogicalAddress { get; }

    /// <summary>Physical CAN request ID used for diagnostic communication (e.g., 0x7E0).</summary>
    public uint CanRequestId { get; }

    /// <summary>Physical CAN response ID used for diagnostic communication (e.g., 0x7E8).</summary>
    public uint CanResponseId { get; }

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

    /// <summary>Localized display text for the verification state.</summary>
    public string VerificationStateDisplay => VerificationState switch
    {
        EcuVerificationState.CatalogueExpected => "Katalog",
        EcuVerificationState.Discovered => "Upptäckt",
        EcuVerificationState.Verified => "Verifierad",
        EcuVerificationState.Simulated => "Simulerad",
        _ => "Okänd"
    };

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
    public string LogicalAddressHex => $"0x{LogicalAddress:X2}";

    /// <summary>CAN request ID formatted as hex (e.g., "0x7E0").</summary>
    public string CanRequestIdHex => $"0x{CanRequestId:X3}";

    /// <summary>CAN response ID formatted as hex (e.g., "0x7E8").</summary>
    public string CanResponseIdHex => $"0x{CanResponseId:X3}";
}