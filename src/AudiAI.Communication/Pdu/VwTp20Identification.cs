using System.Diagnostics;
using System.Xml.Linq;
using static AudiAI.Communication.Pdu.PduConstants;

namespace AudiAI.Communication.Pdu;

/// <summary>Opaque KWP identification record. Variant-specific fields require a matching definition.</summary>
public sealed record KwpIdentification(byte LogicalAddress, ReadOnlyMemory<byte> Record);

/// <summary>One explicit, exclusive identification attempt using the VW MDF engine profile.</summary>
public static class VwTp20Identification
{
    internal const string Protocol = "MSP_VW2000LP_on_TP20";
    private const uint Urid = 1;
    private static readonly SemaphoreSlim Gate = new(1, 1);

    // Names and defaults from VW OS 34.0.0 MDF, protocol 100. Never substitute ISO-TP IDs.
    public static bool MatchesProfile(byte address, string? observedLink) =>
        address == 1 && observedLink is "LL_EnginContrModul1KWP2000CAN20" or "KWP2000/TP20";

    public static bool SupportsInstalledProfile(byte address, string observedLink) =>
        MatchesProfile(address, observedLink) && ResolveProfile() != null;

    private static string? ResolveProfile()
    {
        var path = PduApiLocator.Resolve();
        if (path == null || !Environment.Is64BitProcess ||
            FileVersionInfo.GetVersionInfo(path).FileVersion != "34.0.0") return null;
        var mdf = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, "MDF_VW.xml");
        return File.Exists(mdf) && HasResource(XElement.Load(mdf)) ? path : null;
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
        var clock = Stopwatch.StartNew();
        var cleanup = new Stack<(string Name, Func<uint> Release)>();
        Exception? primary = null;
        uint module = 0, link = 0;

        void CheckBudget()
        {
            token.ThrowIfCancellationRequested();
            if (clock.Elapsed >= timeout) throw new TimeoutException("Tidsgräns för TP 2.0 överskriden.");
        }

        uint Resolve(uint type, string name)
        {
            CheckBudget();
            Check(api.GetObjectId(type, name, out var id), name);
            if (id == IdUndefined) throw new NotSupportedException(name);
            return id;
        }

        try
        {
            CheckBudget();
            Check(api.Construct(), "PDUConstruct");
            cleanup.Push(("PDUDestruct", api.Destruct));
            var modules = api.GetModules();
            if (!modules.Success) throw new IOException(modules.Message);
            var candidates = modules.Value!.Where(m => m.ModuleTypeId == Vas6154ModuleTypeId).ToArray();
            if (candidates.Length != 1 || modules.Value!.Count(m => m.Name.Contains("6154", StringComparison.Ordinal)) != 1 ||
                !candidates[0].Name.Contains("6154", StringComparison.Ordinal) || candidates[0].Status != ModuleStatusAvailable)
                throw new InvalidOperationException("En entydig, ledig VAS krävs.");
            module = candidates[0].HMod;
            CheckBudget();
            Check(api.ModuleConnect(module), "PDUModuleConnect");
            cleanup.Push(("PDUModuleDisconnect", () => api.ModuleDisconnect(module)));
            Check(api.GetStatus(module, HandleUndefined, HandleUndefined, out var state, out _), "PDUGetStatus");
            if (state != ModuleStatusReady) throw new IOException($"VAS-status 0x{state:X8}");
            var discovered = PduResourceProfile.VwTp20.FindSingle(api, module, token);
            if (!discovered.Success) throw new IOException(discovered.Message);
            var resource = discovered.Value!;
            if (resource.ProtocolId != 100) throw new NotSupportedException("Okänd VW TP 2.0-profil.");
            CheckBudget();
            Check(api.CreateComLogicalLink(module, resource.BusTypeId, resource.ProtocolId, resource.Pins,
                resource.ResourceId, out link), "PDUCreateComLogicalLink");
            cleanup.Push(("PDUDestroyComLogicalLink", () => api.DestroyComLogicalLink(module, link)));

            foreach (var (name, expected) in new (string, uint)[] { ("DestAddr", 1), ("TesterAddr", 0) })
            {
                var id = Resolve(ObjectTypeComParam, "CPM_VWTP_" + name);
                Check(api.ReadInitValue(module, link, id, out var value), name);
                if (value != expected) throw new InvalidDataException($"Fel TP-adress i {name}.");
            }

            var table = api.GetUniqueResponseTemplate(module, link);
            if (!table.Success) throw new IOException(table.Message);
            var values = table.Value!.ToDictionary(p => p.Id, p => p.Value);
            foreach (var (name, expected) in new (string, uint)[] {
                ("PhysIdFormat", 0), ("PhysReqIdSetup", 512), ("PhysRespIdSetup", 513),
                ("PhysReqIdCon", 1856), ("PhysRespIdCon", 768) })
            {
                var id = Resolve(ObjectTypeComParam, "CPM_VWTP_" + name);
                if (!values.TryGetValue(id, out var value) || value != expected)
                    throw new InvalidDataException($"Obekräftad TP 2.0-rutt i {name}.");
            }
            Check(api.SetUniqueResponse(module, link, Urid, table.Value!), "PDUSetUniqueRespIdTable");
            CheckBudget();
            Check(api.Connect(module, link), "PDUConnect");
            cleanup.Push(("PDUDisconnect", () => api.Disconnect(module, link)));
            CheckBudget();
            Check(api.StartChannelCommunication(module, link, out var start), "STARTCOMM");
            await FinishAsync(start, false).ConfigureAwait(false);
            Check(api.GetStatus(module, link, HandleUndefined, out var linkState, out _), "PDUGetStatus(CLL)");
            if (linkState != 0x8052) throw new IOException($"TP-kanal ej startad 0x{linkState:X8}");
            CheckBudget();
            Check(api.StartSendReceive(module, link, [0x1A, 0x9B], Urid, out var read), "SENDRECV");
            var data = await FinishAsync(read, true).ConfigureAwait(false);
            CheckBudget();
            return new KwpIdentification(1, data.AsMemory(2));
        }
        catch (Exception ex)
        {
            primary = ex;
            throw;
        }
        finally
        {
            var errors = new List<Exception>();
            while (cleanup.TryPop(out var step))
            {
                try { Check(step.Release(), step.Name); }
                catch (Exception ex) { errors.Add(ex); }
            }
            if (errors.Count > 0)
            {
                if (primary != null) errors.Insert(0, primary);
                throw new AggregateException(errors);
            }
        }

        async Task<byte[]> FinishAsync(uint cop, bool read)
        {
            cleanup.Push(("PDUCancelComPrimitive", () => api.CancelComPrimitive(module, link, cop)));
            byte[]? reply = null;
            IOException? failure = null;
            while (true)
            {
                if (failure != null && clock.Elapsed >= timeout) throw failure;
                CheckBudget();
                var result = api.GetEventItem(module, link, out var item);
                if (result == ErrEventQueueEmpty)
                {
                    await Task.Delay(5, token).ConfigureAwait(false);
                    continue;
                }
                Check(result, "PDUGetEventItem");
                if (item.HCop != cop && item.HCop != HandleUndefined) continue;
                if (item.ItemType == ItemTypeError)
                    failure ??= new IOException($"TP 2.0 0x{item.ErrorCode:X8}, extra 0x{item.ExtraErrorInfo:X8}");
                if (item.HCop != cop) continue;
                if (item.ItemType == ItemTypeResult && read)
                {
                    if (item.UniqueResponseIdentifier != Urid || reply != null)
                        failure ??= new IOException("Tvetydig KWP-svarskälla.");
                    else if (item.Data is [0x7F, 0x1A, var nrc])
                    {
                        if (nrc != 0x78) failure ??= new IOException($"KWP NRC 0x{nrc:X2}");
                    }
                    else if (item.Data is [0x5A, 0x9B, _, ..]) reply = item.Data;
                    else failure ??= new IOException("Ogiltigt KWP-identifieringssvar.");
                }
                if (item.ItemType != ItemTypeStatus || item.Status is not (CoPStatusFinished or CoPStatusCancelled))
                    continue;
                cleanup.Pop();
                if (failure != null) throw failure;
                if (item.Status == CoPStatusCancelled) throw new IOException("D-PDU avbröt begäran.");
                if (read && reply == null) throw new IOException("Inget slutligt KWP-svar.");
                return reply ?? [];
            }
        }
    }

    private static void Check(uint code, string step)
    {
        if (code != 0) throw new IOException($"{step} 0x{code:X8}");
    }
}
