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

    /// <summary>
    /// True when this row's 32-bit J2534 driver can still be opened, because the bridge host is a
    /// separate 32-bit process even though this application is 64-bit.
    /// </summary>
    private bool IsOpenableThroughBridge =>
        Descriptor.Technology == "J2534" && Descriptor.Bitness == TransportBitness.X86;

    /// <summary>
    /// Availability as the user should read it. A 32-bit J2534 driver is not "wrong
    /// architecture" in practice — the bridge host loads it — so it is shown as ready.
    /// </summary>
    public InterfaceAvailability DisplayAvailability =>
        Descriptor.Availability == InterfaceAvailability.IncompatibleBitness && IsOpenableThroughBridge
            ? InterfaceAvailability.DriverReady
            : Descriptor.Availability;

    public InterfaceAvailability StateAvailability =>
        IsConnected ? InterfaceAvailability.Connected : DisplayAvailability;

    public string StatusText =>
        Descriptor.Availability == InterfaceAvailability.IncompatibleBitness && IsOpenableThroughBridge
            ? "Redo (32-bitars brygga)"
            : InterfaceStatusText.ToSwedish(Descriptor.Availability);

    public string StateText => IsConnected ? "Ansluten" : StatusText;

    public string StatusReason => Descriptor.StatusReason;

    public string LibraryPath => string.IsNullOrWhiteSpace(Descriptor.LibraryPath) ? "-" : Descriptor.LibraryPath;

    public bool IsReady => Descriptor.Availability is InterfaceAvailability.DriverReady
        or InterfaceAvailability.DevicePresent
        or InterfaceAvailability.Connected;

    /// <summary>
    /// True when this row can open a session. A 32-bit J2534 driver is deliberately reported as
    /// <see cref="InterfaceAvailability.IncompatibleBitness"/> in this 64-bit process, but the
    /// session runs in the 32-bit host, so it is still connectable.
    /// </summary>
    public bool IsSessionCapable => IsReady
        || (Descriptor.Technology == "J2534"
            && Descriptor.Availability == InterfaceAvailability.IncompatibleBitness
            && Descriptor.Bitness == TransportBitness.X86);

    /// <summary>True while a diagnostic session is open for this interface.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SessionText))]
    [NotifyPropertyChangedFor(nameof(StateText))]
    [NotifyPropertyChangedFor(nameof(StateAvailability))]
    [NotifyPropertyChangedFor(nameof(CanConnect))]
    private bool isConnected;

    /// <summary>True while a connection attempt is in progress.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StateAvailability))]
    [NotifyPropertyChangedFor(nameof(CanConnect))]
    private bool isConnecting;

    /// <summary>True if the last connection attempt failed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StateAvailability))]
    private bool hasError;

    public string SessionText => IsConnected ? "Ansluten" : "Ej ansluten";

    /// <summary>False when the interface is already in use or cannot host a session.</summary>
    public bool CanConnect => IsSessionCapable && !IsConnected;
}
