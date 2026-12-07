namespace AudiAI.Communication.Vas;

/// <summary>Abstraction over Windows PnP enumeration so detection can be tested without hardware.</summary>
public interface IPnpDeviceEnumerator
{
    IReadOnlyList<PnpDevice> GetDevices();
}
