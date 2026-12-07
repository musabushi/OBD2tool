using AudiAI.Core.Models;

namespace AudiAI.App.Services;

/// <summary>Swedish display text for interface states. The UI language of this build is Swedish.</summary>
public static class InterfaceStatusText
{
    public static string ToSwedish(InterfaceAvailability availability) => availability switch
    {
        InterfaceAvailability.NotInstalled => "Ej installerad",
        InterfaceAvailability.DriverMissing => "Drivrutin saknas",
        InterfaceAvailability.IncompatibleBitness => "Fel arkitektur",
        InterfaceAvailability.DriverReady => "Drivrutin redo",
        InterfaceAvailability.DevicePresent => "Enhet hittad",
        InterfaceAvailability.NotConnected => "Ej ansluten",
        InterfaceAvailability.Connected => "Ansluten",
        _ => "Okänd"
    };
}
