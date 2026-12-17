using System.Diagnostics;
using System.Xml.Linq;
using AudiAI.Communication.Sessions;

namespace AudiAI.Communication.Pdu;

/// <summary>Opaque KWP identification record. Variant-specific fields require a matching definition.</summary>
public sealed record KwpIdentification(byte LogicalAddress, ReadOnlyMemory<byte> Record);

/// <summary>One explicit, exclusive identification attempt using the VW MDF engine profile.</summary>
public static class VwTp20Identification
{
    internal const string Protocol = "MSP_VW2000LP_on_TP20";
    private static readonly SemaphoreSlim Gate = new(1, 1);

    // Names and defaults from VW OS 34.0.0 MDF, protocol 100. Never substitute ISO-TP IDs.
    public static bool MatchesProfile(byte address, string? observedLink) =>
        address == 1 && observedLink is "LL_EnginContrModul1KWP2000CAN20" or "KWP2000/TP20";

    public static bool SupportsInstalledProfile(byte address, string observedLink) =>
        MatchesProfile(address, observedLink) && ResolveProfile() != null;

    private static string? ResolveProfile(string? path = null)
    {
        path ??= PduApiLocator.Resolve();
        if (path == null || !File.Exists(path) || !Environment.Is64BitProcess ||
            FileVersionInfo.GetVersionInfo(path).FileVersion != "34.0.0") return null;
        var mdf = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, "MDF_VW.xml");
        return File.Exists(mdf) && HasResource(XElement.Load(mdf)) ? path : null;
    }

    internal static Vas6154Tp20Session CreateQualifiedSession(Action<string>? trace)
    {
        if (!Gate.Wait(0))
        {
            throw new InvalidOperationException("En TP 2.0-session äger redan VW D-PDU API.");
        }

        try
        {
            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var path = ResolveProfile(Path.Combine(programFiles, "VW_PDUAPI_OS", "PDUAPI_VW.dll"))
                ?? throw new NotSupportedException("Matchande VW OS D-PDU 34.0.0 x64 och MDF krävs.");
            if (!PduApiLoader.TryLoad(path, out var api, out var error))
            {
                throw new InvalidOperationException(error);
            }
            if (api is not ITp20PduApi tp20)
            {
                api?.Dispose();
                throw new NotSupportedException("TP 2.0 saknas.");
            }
            return new(tp20, trace, releaseLease: () => Gate.Release(),
                requiredResourceId: Vas6154Tp20Session.QualifiedEcu01ResourceId);
        }
        catch
        {
            Gate.Release();
            throw;
        }
    }

    internal static bool HasResource(XElement root)
    {
        const string resource = "ID_VAS6154_TP20_CAN1_HS_OBD6_14";
        const string protocol = "ID_" + Protocol;
        var module = root.Elements("MODULETYPE").SingleOrDefault(e => (string?)e.Element("ID") == "14");
        var route = root.Elements("RESOURCE").SingleOrDefault(e => (string?)e.Attribute("EID") == resource);
        var profile = root.Elements("PROTOCOL").SingleOrDefault(e => (string?)e.Attribute("EID") == protocol);
        if (module == null || route == null || profile == null) return false;
        bool Pin(string number, string type) => route.Elements("PIN_ON_MODULE").Any(e =>
            (string?)e.Element("PIN_ON_MODULE") == number && (string?)e.Element("PINTYPE")?.Attribute("IDREF") == type);
        return (string?)module.Element("SHORT_NAME") == "VAS6154A" &&
            module.Descendants("RESOURCE").Any(e => (string?)e.Attribute("IDREF") == resource) &&
            (string?)profile.Element("SHORT_NAME") == Protocol && (string?)profile.Element("ID") == "100" &&
            (string?)route.Element("BUSTYPE")?.Attribute("IDREF") == "ID_ISO_11898_2_DWCAN" &&
            (string?)route.Element("PROTOCOL")?.Attribute("IDREF") == protocol &&
            route.Elements("PIN_ON_MODULE").Count() == 2 && Pin("6", "ID_HI") && Pin("14", "ID_LOW");
    }

    public static async Task<KwpIdentification> ReadAsync(byte logicalAddress, string observedLink,
        CancellationToken cancellationToken = default)
    {
        if (!MatchesProfile(logicalAddress, observedLink))
            throw new NotSupportedException("Ingen belagd TP 2.0-profil för vald styrenhet.");
        if (!await Gate.WaitAsync(0, cancellationToken).ConfigureAwait(false))
            throw new InvalidOperationException("TP 2.0-läsning pågår.");
        try
        {
            return await Task.Run(async () =>
            {
                var path = ResolveProfile() ?? throw new NotSupportedException("Matchande VW D-PDU 34.0.0 och MDF krävs.");
                if (!PduApiLoader.TryLoad(path, out var api, out var error))
                    throw new InvalidOperationException(error);
                using (api)
                {
                    if (api is not ITp20PduApi tp20) throw new NotSupportedException("TP 2.0 saknas.");
                    return await IdentifyAsync(tp20, TimeSpan.FromSeconds(8), cancellationToken).ConfigureAwait(false);
                }
            }, cancellationToken).ConfigureAwait(false);
        }
        finally { Gate.Release(); }
    }

    internal static async Task<KwpIdentification> IdentifyAsync(ITp20PduApi api, TimeSpan timeout, CancellationToken token)
    {
        await using var session = new Vas6154Tp20Session(api, ownsApi: false);
        KwpIdentification result;
        try
        {
            result = await session.RunProbeAsync(timeout, token).ConfigureAwait(false);
        }
        catch (Exception primary)
        {
            var failureCleanup = await session.CloseAsync().ConfigureAwait(false);
            if (!failureCleanup.Success)
            {
                throw new AggregateException(primary, new IOException(failureCleanup.Message));
            }
            throw;
        }

        var close = await session.CloseAsync().ConfigureAwait(false);
        if (!close.Success)
        {
            throw new IOException(close.Message);
        }
        return result;
    }
}
