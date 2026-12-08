using AudiAI.App.Services;
using AudiAI.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AudiAI.App.ViewModels;

/// <summary>Row wrapper for the interface table.</summary>
public sealed partial class InterfaceRowViewModel : ObservableObject
{
    public InterfaceRowViewModel(DiagnosticInterfaceDescriptor descriptor) => Descriptor = descriptor;

    public DiagnosticInterfaceDescriptor Descriptor { get; }

    public string DisplayName => Descriptor.DisplayName;

    public string Technology => Descriptor.Technology;

    public string Vendor => string.IsNullOrWhiteSpace(Descriptor.Vendor) ? "-" : Descriptor.Vendor;

    public string BitnessText => Descriptor.Bitness switch
    {
        TransportBitness.X86 => "x86 (32-bit)",
        TransportBitness.X64 => "x64 (64-bit)",
        TransportBitness.Arm64 => "ARM64",
        _ => "okänd"
    };

    public InterfaceAvailability Availability => Descriptor.Availability;

    public string StatusText => InterfaceStatusText.ToSwedish(Descriptor.Availability);

    public string StatusReason => Descriptor.StatusReason;

    public string LibraryPath => string.IsNullOrWhiteSpace(Descriptor.LibraryPath) ? "-" : Descriptor.LibraryPath;

    public bool IsReady => Descriptor.Availability is InterfaceAvailability.DriverReady
        or InterfaceAvailability.DevicePresent
        or InterfaceAvailability.Connected;

    /// <summary>True while a diagnostic session is open for this interface.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SessionText))]
    [NotifyPropertyChangedFor(nameof(CanConnect))]
    private bool isConnected;

    public string SessionText => IsConnected ? "Ansluten" : "Ej ansluten";

    /// <summary>False when the interface is already in use or not ready for a session.</summary>
    public bool CanConnect => IsReady && !IsConnected;
}
