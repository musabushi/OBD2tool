using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using AudiAI.Core.Abstractions;

namespace AudiAI.Communication.Pdu;

/// <summary>
/// Locates the installed VW D-PDU API DLL. The environment variable
/// <c>AUDI_PDUAPI_DLL</c> wins, then the documented install locations.
/// </summary>
public static class PduApiLocator
{
    public const string EnvironmentVariable = "AUDI_PDUAPI_DLL";

    private static readonly string[] CandidatePaths =
    [
        @"C:\Program Files\VW_PDUAPI_OS\PDUAPI_VW.dll",
        @"C:\Program Files (x86)\VCTool\PDU-APIs\VW_D_PDU_API_VCTOOL_34_0_0_X64\PDUAPI_VW.dll",
    ];

    /// <summary>Returns an existing DLL path, or null when the D-PDU API is not installed.</summary>
    public static string? Resolve()
    {
        var fromEnvironment = Environment.GetEnvironmentVariable(EnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(fromEnvironment) && File.Exists(fromEnvironment))
        {
            return fromEnvironment;
        }

        foreach (var candidate in CandidatePaths)
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }
}

/// <summary>Loads <c>PDUAPI_VW.dll</c> and binds the ISO 22900-2 exports.</summary>
public static class PduApiLoader
{
    /// <summary>Loads the first installed D-PDU API DLL, or returns null when none is usable.</summary>
    public static IPduApi? TryLoadDefault(out string? error)
    {
        var dllPath = PduApiLocator.Resolve();
        if (dllPath is null)
        {
            error = "Ingen D-PDU API-dll hittades (PDUAPI_VW.dll).";
            return null;
        }

        return TryLoad(dllPath, out var api, out error) ? api : null;
    }

    public static bool TryLoad(string dllPath, out IPduApi? api, out string? error)
    {
        ArgumentNullException.ThrowIfNull(dllPath);
        api = null;

        IntPtr handle;
        try
        {
            handle = NativeLibrary.Load(dllPath);
        }
        catch (Exception ex)
        {
            error = $"D-PDU API-dll:en kunde inte laddas: {ex.Message}";
            return false;
        }

        var construct = GetDelegate<PduApi.ConstructDelegate>(handle, "PDUConstruct", out error);
        var destruct = GetDelegate<PduApi.DestructDelegate>(handle, "PDUDestruct", out var destructError);
        error ??= destructError;
        var getModuleIds = GetDelegate<PduApi.GetModuleIdsDelegate>(handle, "PDUGetModuleIds", out var getModulesError);
        error ??= getModulesError;
        var destroyItem = GetDelegate<PduApi.DestroyItemDelegate>(handle, "PDUDestroyItem", out var destroyItemError);
        error ??= destroyItemError;
        var moduleConnect = GetDelegate<PduApi.ModuleConnectDelegate>(handle, "PDUModuleConnect", out var moduleConnectError);
        error ??= moduleConnectError;
        var moduleDisconnect = GetDelegate<PduApi.ModuleDisconnectDelegate>(handle, "PDUModuleDisconnect", out var moduleDisconnectError);
        error ??= moduleDisconnectError;
        var getLastError = GetDelegate<PduApi.GetLastErrorDelegate>(handle, "PDUGetLastError", out var getLastErrorError);
        error ??= getLastErrorError;
        var getStatus = GetDelegate<PduApi.GetStatusDelegate>(handle, "PDUGetStatus", out var getStatusError);
        error ??= getStatusError;
        var getObjectId = GetDelegate<PduApi.GetObjectIdDelegate>(handle, "PDUGetObjectId", out var getObjectIdError);
        error ??= getObjectIdError;
        var getResourceIds = GetDelegate<PduApi.GetResourceIdsDelegate>(handle, "PDUGetResourceIds", out _);
        var createCll = GetDelegate<PduApi.CreateComLogicalLinkDelegate>(handle, "PDUCreateComLogicalLink", out var createCllError);
        error ??= createCllError;
        var getUniqueResponses = GetDelegate<PduApi.GetUniqueResponsesDelegate>(
            handle, "PDUGetUniqueRespIdTable", out var getUniqueError);
        error ??= getUniqueError;
        var setUniqueResponses = GetDelegate<PduApi.SetUniqueResponsesDelegate>(
            handle, "PDUSetUniqueRespIdTable", out var setUniqueError);
        error ??= setUniqueError;
        var connect = GetDelegate<PduApi.ConnectDelegate>(handle, "PDUConnect", out var connectError);
        error ??= connectError;
        var disconnect = GetDelegate<PduApi.DisconnectDelegate>(handle, "PDUDisconnect", out var disconnectError);
        error ??= disconnectError;
        var destroyCll = GetDelegate<PduApi.DestroyComLogicalLinkDelegate>(handle, "PDUDestroyComLogicalLink", out var destroyCllError);
        error ??= destroyCllError;
        var startComPrimitive = GetDelegate<PduApi.StartComPrimitiveDelegate>(handle, "PDUStartComPrimitive", out var startComPrimitiveError);
        error ??= startComPrimitiveError;
        var getEventItem = GetDelegate<PduApi.GetEventItemDelegate>(handle, "PDUGetEventItem", out var getEventItemError);
        error ??= getEventItemError;
        var cancelComPrimitive = GetDelegate<PduApi.CancelComPrimitiveDelegate>(handle, "PDUCancelComPrimitive", out var cancelComPrimitiveError);
        error ??= cancelComPrimitiveError;

        if (error is not null)
        {
            NativeLibrary.Free(handle);
            return false;
        }

        api = new PduApi(
            handle,
            construct!,
            destruct!,
            getModuleIds!,
            destroyItem!,
            moduleConnect!,
            moduleDisconnect!,
            getLastError!,
            getStatus!,
            getObjectId!,
            createCll!,
            getUniqueResponses!,
            setUniqueResponses!,
            connect!,
            disconnect!,
            destroyCll!,
            startComPrimitive!,
            getEventItem!,
            cancelComPrimitive!,
            getResourceIds);
        return true;
    }

    private static TDelegate? GetDelegate<TDelegate>(IntPtr handle, string name, out string? error)
        where TDelegate : Delegate
    {
        error = null;
        if (!NativeLibrary.TryGetExport(handle, name, out var address))
        {
            error = $"Exporten '{name}' saknas i D-PDU API-dll:en.";
            return null;
        }

        return Marshal.GetDelegateForFunctionPointer<TDelegate>(address);
    }
}

/// <summary>Native ISO 22900-2 implementation of <see cref="IPduApi"/>.</summary>
internal sealed class PduApi : ITp20PduApi
{
    private const uint MaxModuleEntries = 64;
    private const uint MaxResourceIds = 4096;
    private const uint MaxResultBytes = 65535;
    private const int MaxUniqueParameters = 64;

    private readonly IntPtr _library;
    private readonly ConstructDelegate _construct;
    private readonly DestructDelegate _destruct;
    private readonly GetModuleIdsDelegate _getModuleIds;
    private readonly DestroyItemDelegate _destroyItem;
    private readonly ModuleConnectDelegate _moduleConnect;
    private readonly ModuleDisconnectDelegate _moduleDisconnect;
    private readonly GetLastErrorDelegate _getLastError;
    private readonly GetStatusDelegate _getStatus;
    private readonly GetObjectIdDelegate _getObjectId;
    private readonly GetResourceIdsDelegate? _getResourceIds;
    private readonly CreateComLogicalLinkDelegate _createComLogicalLink;
    private readonly GetUniqueResponsesDelegate _getUniqueResponses;
    private readonly SetUniqueResponsesDelegate _setUniqueResponses;
    private readonly ConnectDelegate _connect;
    private readonly DisconnectDelegate _disconnect;
    private readonly DestroyComLogicalLinkDelegate _destroyComLogicalLink;
    private readonly StartComPrimitiveDelegate _startComPrimitive;
    private readonly GetEventItemDelegate _getEventItem;
    private readonly CancelComPrimitiveDelegate _cancelComPrimitive;

    private bool _disposed;

    internal PduApi(
        IntPtr library,
        ConstructDelegate construct,
        DestructDelegate destruct,
        GetModuleIdsDelegate getModuleIds,
        DestroyItemDelegate destroyItem,
        ModuleConnectDelegate moduleConnect,
        ModuleDisconnectDelegate moduleDisconnect,
        GetLastErrorDelegate getLastError,
        GetStatusDelegate getStatus,
        GetObjectIdDelegate getObjectId,
        CreateComLogicalLinkDelegate createComLogicalLink,
        GetUniqueResponsesDelegate getUniqueResponses,
        SetUniqueResponsesDelegate setUniqueResponses,
        ConnectDelegate connect,
        DisconnectDelegate disconnect,
        DestroyComLogicalLinkDelegate destroyComLogicalLink,
        StartComPrimitiveDelegate startComPrimitive,
        GetEventItemDelegate getEventItem,
        CancelComPrimitiveDelegate cancelComPrimitive,
        GetResourceIdsDelegate? getResourceIds = null)
    {
        _library = library;
        _construct = construct;
        _destruct = destruct;
        _getModuleIds = getModuleIds;
        _destroyItem = destroyItem;
        _moduleConnect = moduleConnect;
        _moduleDisconnect = moduleDisconnect;
        _getLastError = getLastError;
        _getStatus = getStatus;
        _getObjectId = getObjectId;
        _getResourceIds = getResourceIds;
        _createComLogicalLink = createComLogicalLink;
        _getUniqueResponses = getUniqueResponses;
        _setUniqueResponses = setUniqueResponses;
        _connect = connect;
        _disconnect = disconnect;
        _destroyComLogicalLink = destroyComLogicalLink;
        _startComPrimitive = startComPrimitive;
        _getEventItem = getEventItem;
        _cancelComPrimitive = cancelComPrimitive;
    }

    public uint Construct() => _construct(IntPtr.Zero, IntPtr.Zero);

    public uint Destruct() => _destruct();

    public OperationResult<IReadOnlyList<PduModuleInfo>> GetModules()
    {
        var result = _getModuleIds(out var itemPointer);
        if (result != PduConstants.StatusNoError)
        {
            return OperationResult<IReadOnlyList<PduModuleInfo>>.Failed(
                $"PDUGetModuleIds misslyckades (0x{result:X8}).");
        }

        if (itemPointer == IntPtr.Zero)
        {
            return OperationResult<IReadOnlyList<PduModuleInfo>>.Ok(Array.Empty<PduModuleInfo>());
        }

        try
        {
            var item = Marshal.PtrToStructure<PduStructs.ModuleItem>(itemPointer);
            if (item.ItemType != PduConstants.ItemTypeModuleId
                || item.NumEntries > MaxModuleEntries
                || (item.NumEntries > 0 && item.ModuleData == IntPtr.Zero))
            {
                return OperationResult<IReadOnlyList<PduModuleInfo>>.Failed(
                    "PDUGetModuleIds returnerade en oväntad modullista.");
            }

            var modules = new List<PduModuleInfo>((int)item.NumEntries);
            var entrySize = Marshal.SizeOf<PduStructs.ModuleData>();
            for (var index = 0u; index < item.NumEntries; index++)
            {
                var entry = Marshal.PtrToStructure<PduStructs.ModuleData>(
                    IntPtr.Add(item.ModuleData, checked((int)index) * entrySize));
                modules.Add(new PduModuleInfo(
                    entry.ModuleTypeId,
                    entry.HMod,
                    Marshal.PtrToStringAnsi(entry.VendorModuleName) ?? string.Empty,
                    Marshal.PtrToStringAnsi(entry.VendorAdditionalInfo) ?? string.Empty,
                    entry.ModuleStatus));
            }

            return OperationResult<IReadOnlyList<PduModuleInfo>>.Ok(modules);
        }
        finally
        {
            _destroyItem(itemPointer);
        }
    }

    public uint ModuleConnect(uint hMod) => _moduleConnect(hMod);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint GetParam(uint module, uint link, uint id, out IntPtr item);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint StartChannel(uint module, uint link, uint type, uint size,
        IntPtr data, IntPtr control, IntPtr tag, out uint cop);

    public uint StartChannelCommunication(uint module, uint link, out uint cop) =>
        StartComPrimitive(module, link, PduConstants.CoPStartComm, out cop);

    public uint StopChannelCommunication(uint module, uint link, out uint cop) =>
        StartComPrimitive(module, link, PduConstants.CoPStopComm, out cop);

    private uint StartComPrimitive(uint module, uint link, uint type, out uint cop)
    {
        // STARTCOMM/STOPCOMM without an application payload or control structure.
        var start = Marshal.GetDelegateForFunctionPointer<StartChannel>(
            NativeLibrary.GetExport(_library, "PDUStartComPrimitive"));
        return start(module, link, type, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, out cop);
    }

    public uint ReadInitValue(uint module, uint link, uint id, out uint value)
    {
        value = 0;
        var get = Marshal.GetDelegateForFunctionPointer<GetParam>(
            NativeLibrary.GetExport(_library, "PDUGetComParam"));
        var code = get(module, link, id, out var item);
        if (code != 0) return code;
        if (item == IntPtr.Zero) throw new InvalidDataException("Tom D-PDU-parameter.");
        uint released;
        try
        {
            var param = Marshal.PtrToStructure<PduStructs.ParamItem>(item);
            if (param.ItemType != PduConstants.ItemTypeParam || param.ComParamId != id ||
                param.ComParamClass != 2 || param.ComParamDataType != PduConstants.ComParamTypeUnum32 ||
                param.ComParamData == IntPtr.Zero)
                throw new InvalidDataException("Ogiltig INIT-parameter.");
            value = unchecked((uint)Marshal.ReadInt32(param.ComParamData));
        }
        finally
        {
            released = _destroyItem(item);
        }
        return released;
    }

    public uint ModuleDisconnect(uint hMod) => _moduleDisconnect(hMod);

    public uint GetLastError(uint hMod, uint cllHandle, out uint errorCode, out uint extraErrorInfo) =>
        _getLastError(hMod, cllHandle, out errorCode, out _, out _, out extraErrorInfo);

    public uint GetStatus(
        uint hMod,
        uint cllHandle,
        uint copHandle,
        out uint status,
        out uint extraInfo) =>
        _getStatus(hMod, cllHandle, copHandle, out status, out _, out extraInfo);

    public uint GetObjectId(uint objectType, string shortName, out uint objectId) =>
        _getObjectId(objectType, shortName, out objectId);

    public unsafe OperationResult<IReadOnlyList<uint>> GetResourceIds(
        uint hMod, uint busTypeId, uint protocolId, IReadOnlyList<PduPin> pins)
    {
        if (_getResourceIds is null)
        {
            return OperationResult<IReadOnlyList<uint>>.NotSupported("Exporten 'PDUGetResourceIds' saknas i D-PDU API-dll:en.");
        }

        var nativePins = ToNativePins(pins);
        IntPtr item;
        fixed (PduStructs.PinData* pinPointer = nativePins)
        {
            var resource = new PduStructs.ResourceData
            {
                BusTypeId = busTypeId,
                ProtocolId = protocolId,
                NumPinData = (uint)nativePins.Length,
                DlCPinData = (IntPtr)pinPointer,
            };
            var result = _getResourceIds(hMod, ref resource, out item);
            if (result != PduConstants.StatusNoError)
            {
                return OperationResult<IReadOnlyList<uint>>.Failed($"PDUGetResourceIds misslyckades (0x{result:X8}).");
            }
        }

        if (item == IntPtr.Zero)
        {
            return OperationResult<IReadOnlyList<uint>>.Failed("PDUGetResourceIds returnerade ingen resurslista.");
        }

        OperationResult<IReadOnlyList<uint>> resources;
        uint destroyResult;
        try
        {
            resources = ReadResourceIds(item, hMod);
        }
        finally
        {
            destroyResult = _destroyItem(item);
        }

        if (destroyResult != PduConstants.StatusNoError)
        {
            return OperationResult<IReadOnlyList<uint>>.Failed(
                $"{resources.Message} PDUDestroyItem för resurslistan misslyckades (0x{destroyResult:X8}).".TrimStart());
        }
        return resources;
    }

    private static OperationResult<IReadOnlyList<uint>> ReadResourceIds(IntPtr item, uint hMod)
    {
        const string invalidList = "PDUGetResourceIds returnerade en ogiltig resurslista för vald modul.";
        // ISO 22900-2 §10.1.4.7. The caller selected one module, so only its row is valid.
        var list = Marshal.PtrToStructure<PduStructs.ResourceIdItem>(item);
        if (list.ItemType != PduConstants.ItemTypeResourceId || list.NumModules > 1)
        {
            return OperationResult<IReadOnlyList<uint>>.Failed(invalidList);
        }
        if (list.NumModules == 0)
        {
            return OperationResult<IReadOnlyList<uint>>.Ok(Array.Empty<uint>());
        }
        if (list.ModuleResources == IntPtr.Zero)
        {
            return OperationResult<IReadOnlyList<uint>>.Failed(invalidList);
        }

        var row = Marshal.PtrToStructure<PduStructs.ResourceIdItemData>(list.ModuleResources);
        if (row.HMod != hMod || row.NumIds > MaxResourceIds || (row.NumIds > 0 && row.ResourceIds == IntPtr.Zero))
        {
            return OperationResult<IReadOnlyList<uint>>.Failed(invalidList);
        }

        var ids = new uint[row.NumIds];
        for (var index = 0; index < ids.Length; index++)
        {
            ids[index] = unchecked((uint)Marshal.ReadInt32(row.ResourceIds, index * sizeof(uint)));
        }
        return OperationResult<IReadOnlyList<uint>>.Ok(ids);
    }

    private static PduStructs.PinData[] ToNativePins(IReadOnlyList<PduPin> pins)
    {
        ArgumentNullException.ThrowIfNull(pins);
        var nativePins = new PduStructs.PinData[pins.Count];
        for (var index = 0; index < pins.Count; index++)
        {
            nativePins[index] = new PduStructs.PinData
            {
                DlCPinNumber = pins[index].Number,
                DlCPinTypeId = pins[index].PinTypeId,
            };
        }
        return nativePins;
    }

    public unsafe uint CreateComLogicalLink(
        uint hMod,
        uint busTypeId,
        uint protocolId,
        IReadOnlyList<PduPin> pins,
        uint resourceId,
        out uint cllHandle)
    {
        // The known-resource form requires a null resource pointer, but still needs create flags.
        byte* flagBytes = stackalloc byte[4] { 0, 0, 0, 0 };
        var flags = new PduStructs.PduFlagData { NumFlagBytes = 4, FlagData = (IntPtr)flagBytes };
        if (resourceId != PduConstants.IdUndefined)
        {
            return _createComLogicalLink(hMod, IntPtr.Zero, resourceId, IntPtr.Zero, out cllHandle, (IntPtr)(&flags));
        }

        var nativePins = ToNativePins(pins);
        fixed (PduStructs.PinData* pinPointer = nativePins)
        {
            var resource = new PduStructs.ResourceData
            {
                BusTypeId = busTypeId,
                ProtocolId = protocolId,
                NumPinData = (uint)nativePins.Length,
                DlCPinData = (IntPtr)pinPointer,
            };
            return _createComLogicalLink(hMod, (IntPtr)(&resource), resourceId, IntPtr.Zero, out cllHandle, (IntPtr)(&flags));
        }
    }

    public OperationResult<IReadOnlyList<PduUniqueParameter>> GetUniqueResponseTemplate(
        uint hMod, uint cllHandle)
    {
        var result = _getUniqueResponses(hMod, cllHandle, out var item);
        if (result != PduConstants.StatusNoError)
        {
            return OperationResult<IReadOnlyList<PduUniqueParameter>>.Failed(
                $"PDUGetUniqueRespIdTable misslyckades (0x{result:X8}).");
        }

        if (item == IntPtr.Zero)
        {
            return OperationResult<IReadOnlyList<PduUniqueParameter>>.Failed(
                "PDUGetUniqueRespIdTable returnerade ingen tabell.");
        }

        OperationResult<IReadOnlyList<PduUniqueParameter>> template;
        uint destroyResult;
        try
        {
            template = DecodeUniqueResponseTemplate(item);
        }
        finally
        {
            destroyResult = _destroyItem(item);
        }

        return destroyResult == PduConstants.StatusNoError
            ? template
            : OperationResult<IReadOnlyList<PduUniqueParameter>>.Failed(
                $"PDUDestroyItem (URID-mall) misslyckades (0x{destroyResult:X8}). {template.Message}");
    }

    private static OperationResult<IReadOnlyList<PduUniqueParameter>> DecodeUniqueResponseTemplate(IntPtr item)
    {
        const string invalidTemplate = "PDUGetUniqueRespIdTable returnerade en oväntad URID-mall.";
        var table = Marshal.PtrToStructure<PduStructs.UniqueResponseTable>(item);
        if (table.ItemType != PduConstants.ItemTypeUniqueResponseTable ||
            table.NumEntries != 1 || table.Entries == IntPtr.Zero)
        {
            return OperationResult<IReadOnlyList<PduUniqueParameter>>.Failed(invalidTemplate);
        }

        var entry = Marshal.PtrToStructure<PduStructs.UniqueResponseEntry>(table.Entries);
        if (entry.NumParamItems is 0 or > MaxUniqueParameters || entry.Parameters == IntPtr.Zero)
        {
            return OperationResult<IReadOnlyList<PduUniqueParameter>>.Failed(invalidTemplate);
        }

        var parameters = new PduUniqueParameter[entry.NumParamItems];
        var parameterSize = Marshal.SizeOf<PduStructs.ParamItem>();
        var ids = new HashSet<uint>();
        for (var index = 0; index < parameters.Length; index++)
        {
            var param = Marshal.PtrToStructure<PduStructs.ParamItem>(entry.Parameters + index * parameterSize);
            if (param.ItemType != PduConstants.ItemTypeParam ||
                param.ComParamClass != PduConstants.ComParamClassUniqueId ||
                param.ComParamDataType != PduConstants.ComParamTypeUnum32 ||
                param.ComParamData == IntPtr.Zero || !ids.Add(param.ComParamId))
            {
                return OperationResult<IReadOnlyList<PduUniqueParameter>>.Failed(invalidTemplate);
            }

            parameters[index] = new(param.ComParamId, unchecked((uint)Marshal.ReadInt32(param.ComParamData)));
        }

        return OperationResult<IReadOnlyList<PduUniqueParameter>>.Ok(parameters);
    }

    public unsafe uint SetUniqueResponse(uint hMod, uint cllHandle, uint responseIdentifier,
        IReadOnlyList<PduUniqueParameter> parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentOutOfRangeException.ThrowIfLessThan(parameters.Count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(parameters.Count, MaxUniqueParameters);

        var values = stackalloc uint[parameters.Count];
        var items = stackalloc PduStructs.ParamItem[parameters.Count];
        for (var index = 0; index < parameters.Count; index++)
        {
            values[index] = parameters[index].Value;
            items[index] = new()
            {
                ItemType = PduConstants.ItemTypeParam,
                ComParamId = parameters[index].Id,
                ComParamDataType = PduConstants.ComParamTypeUnum32,
                ComParamClass = PduConstants.ComParamClassUniqueId,
                ComParamData = (IntPtr)(values + index),
            };
        }

        var entry = new PduStructs.UniqueResponseEntry
        {
            UniqueRespIdentifier = responseIdentifier,
            NumParamItems = (uint)parameters.Count,
            Parameters = (IntPtr)items,
        };
        var table = new PduStructs.UniqueResponseTable
        {
            ItemType = PduConstants.ItemTypeUniqueResponseTable,
            NumEntries = 1,
            Entries = (IntPtr)(&entry),
        };
        return _setUniqueResponses(hMod, cllHandle, ref table);
    }

    public uint Connect(uint hMod, uint cllHandle) => _connect(hMod, cllHandle);

    public uint Disconnect(uint hMod, uint cllHandle) => _disconnect(hMod, cllHandle);

    public uint DestroyComLogicalLink(uint hMod, uint cllHandle) =>
        _destroyComLogicalLink(hMod, cllHandle);

    public unsafe uint StartSendReceive(
        uint hMod,
        uint cllHandle,
        byte[] data,
        uint responseIdentifier,
        out uint copHandle)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.Length == 0)
        {
            throw new ArgumentException("Request data is empty.", nameof(data));
        }

        var dataPointer = Marshal.AllocHGlobal(data.Length);
        var expectedPointer = Marshal.AllocHGlobal(Marshal.SizeOf<PduStructs.ExpectedResponseData>() * 2);
        var maskPointer = Marshal.AllocHGlobal(2);
        var positivePatternPointer = Marshal.AllocHGlobal(2);
        var negativePatternPointer = Marshal.AllocHGlobal(2);
        try
        {
            Marshal.Copy(data, 0, dataPointer, data.Length);

            // Acceptance filtering as in the vendor demonstrator: one positive (service + 0x40)
            // and one negative (0x7F) expected response.
            Marshal.WriteByte(maskPointer, 0xFF);
            Marshal.WriteByte(positivePatternPointer, (byte)(data[0] + 0x40));
            Marshal.WriteByte(negativePatternPointer, 0x7F);

            var expectedSize = Marshal.SizeOf<PduStructs.ExpectedResponseData>();
            Marshal.StructureToPtr(
                new PduStructs.ExpectedResponseData
                {
                    ResponseType = 0,
                    AcceptanceId = 1,
                    NumMaskPatternBytes = 1,
                    MaskData = maskPointer,
                    PatternData = positivePatternPointer,
                    NumUniqueRespIds = 1,
                    UniqueRespIds = (IntPtr)(&responseIdentifier),
                },
                expectedPointer,
                fDeleteOld: false);
            Marshal.StructureToPtr(
                new PduStructs.ExpectedResponseData
                {
                    ResponseType = 1,
                    AcceptanceId = 2,
                    NumMaskPatternBytes = 1,
                    MaskData = maskPointer,
                    PatternData = negativePatternPointer,
                    NumUniqueRespIds = 1,
                    UniqueRespIds = (IntPtr)(&responseIdentifier),
                },
                IntPtr.Add(expectedPointer, expectedSize),
                fDeleteOld: false);

            var control = new PduStructs.ComPrimitiveControlData
            {
                Time = 0,
                NumSendCycles = 1,
                NumReceiveCycles = 1,
                TempParamUpdate = 0,
                TxFlag = default,
                NumPossibleExpectedResponses = 2,
                ExpectedResponseArray = expectedPointer,
            };

            return _startComPrimitive(
                hMod,
                cllHandle,
                PduConstants.CoPSendRecv,
                (uint)data.Length,
                dataPointer,
                ref control,
                IntPtr.Zero,
                out copHandle);
        }
        finally
        {
            Marshal.FreeHGlobal(dataPointer);
            Marshal.FreeHGlobal(expectedPointer);
            Marshal.FreeHGlobal(maskPointer);
            Marshal.FreeHGlobal(positivePatternPointer);
            Marshal.FreeHGlobal(negativePatternPointer);
        }
    }

    public uint GetEventItem(uint hMod, uint cllHandle, out PduEvent item)
    {
        var result = _getEventItem(hMod, cllHandle, out var itemPointer);
        if (result != PduConstants.StatusNoError || itemPointer == IntPtr.Zero)
        {
            item = default;
            return result == PduConstants.StatusNoError ? PduConstants.ErrFunctionFailed : result;
        }

        uint destroyResult;
        try
        {
            item = Decode(Marshal.PtrToStructure<PduStructs.EventItem>(itemPointer));
        }
        finally
        {
            destroyResult = _destroyItem(itemPointer);
        }
        return destroyResult;
    }

    public uint CancelComPrimitive(uint hMod, uint cllHandle, uint copHandle) =>
        _cancelComPrimitive(hMod, cllHandle, copHandle);

    private static PduEvent Decode(PduStructs.EventItem item)
    {
        switch (item.ItemType)
        {
            case PduConstants.ItemTypeResult:
            {
                if (item.Data == IntPtr.Zero)
                {
                    return new PduEvent(item.ItemType, item.HCop, 0, 0, 0, Array.Empty<byte>());
                }

                var result = Marshal.PtrToStructure<PduStructs.ResultData>(item.Data);
                var data = Array.Empty<byte>();
                if (result.NumDataBytes is > 0 and <= MaxResultBytes && result.DataBytes != IntPtr.Zero)
                {
                    data = new byte[result.NumDataBytes];
                    Marshal.Copy(result.DataBytes, data, 0, data.Length);
                }

                return new PduEvent(item.ItemType, item.HCop, 0, 0, 0, data, result.UniqueRespIdentifier);
            }

            case PduConstants.ItemTypeError:
            {
                if (item.Data == IntPtr.Zero)
                {
                    return new PduEvent(item.ItemType, item.HCop, 0, 0, 0, Array.Empty<byte>());
                }

                var error = Marshal.PtrToStructure<PduStructs.ErrorData>(item.Data);
                return new PduEvent(
                    item.ItemType,
                    item.HCop,
                    0,
                    error.ErrorCodeId,
                    error.ExtraErrorInfoId,
                    Array.Empty<byte>());
            }

            case PduConstants.ItemTypeStatus:
                return new PduEvent(
                    item.ItemType,
                    item.HCop,
                    item.Data == IntPtr.Zero ? 0 : unchecked((uint)Marshal.ReadInt32(item.Data)),
                    0,
                    0,
                    Array.Empty<byte>());

            case PduConstants.ItemTypeInfo:
                return new PduEvent(
                    item.ItemType,
                    item.HCop,
                    item.Data == IntPtr.Zero ? 0 : unchecked((uint)Marshal.ReadInt32(item.Data)),
                    0,
                    0,
                    Array.Empty<byte>());

            default:
                return new PduEvent(item.ItemType, item.HCop, 0, 0, 0, Array.Empty<byte>());
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        NativeLibrary.Free(_library);
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate uint ConstructDelegate(IntPtr optionStr, IntPtr apiTag);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate uint DestructDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate uint GetModuleIdsDelegate(out IntPtr moduleItemList);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate uint DestroyItemDelegate(IntPtr item);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate uint ModuleConnectDelegate(uint hMod);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate uint ModuleDisconnectDelegate(uint hMod);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate uint GetLastErrorDelegate(
        uint hMod,
        uint cllHandle,
        out uint errorCode,
        out uint copHandle,
        out uint timestamp,
        out uint extraErrorInfo);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate uint GetStatusDelegate(
        uint hMod,
        uint cllHandle,
        uint copHandle,
        out uint status,
        out uint timestamp,
        out uint extraInfo);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate uint GetObjectIdDelegate(
        uint objectType,
        [MarshalAs(UnmanagedType.LPStr)] string shortName,
        out uint objectId);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate uint GetResourceIdsDelegate(
        uint hMod, ref PduStructs.ResourceData resourceData, out IntPtr resourceIdItem);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate uint CreateComLogicalLinkDelegate(
        uint hMod,
        IntPtr resourceData,
        uint resourceId,
        IntPtr cllTag,
        out uint cllHandle,
        IntPtr cllCreateFlag);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate uint GetUniqueResponsesDelegate(uint hMod, uint cllHandle, out IntPtr table);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate uint SetUniqueResponsesDelegate(
        uint hMod,
        uint cllHandle,
        ref PduStructs.UniqueResponseTable table);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate uint ConnectDelegate(uint hMod, uint cllHandle);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate uint DisconnectDelegate(uint hMod, uint cllHandle);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate uint DestroyComLogicalLinkDelegate(uint hMod, uint cllHandle);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate uint StartComPrimitiveDelegate(
        uint hMod,
        uint cllHandle,
        uint copType,
        uint copDataSize,
        IntPtr copData,
        ref PduStructs.ComPrimitiveControlData controlData,
        IntPtr copTag,
        out uint copHandle);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate uint GetEventItemDelegate(uint hMod, uint cllHandle, out IntPtr eventItem);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    internal delegate uint CancelComPrimitiveDelegate(uint hMod, uint cllHandle, uint copHandle);
}
