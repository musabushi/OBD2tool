using System;
using System.Collections.Generic;
using AudiAI.Communication.Pdu;
using AudiAI.Core.Abstractions;

namespace AudiAI.Tests.Pdu;

/// <summary>
/// In-memory <see cref="IPduApi"/> that records every call and lets each test script the
/// module list and the next ComPrimitive result. No native code and no vehicle traffic.
/// </summary>
internal sealed class FakePduApi : ITp20PduApi
{
    public uint Destination { get; set; } = 1;
    public uint StartChannelResult { get; set; }
    public uint StartChannelStatus { get; set; } = PduConstants.CoPStatusFinished;
    public uint StopChannelResult { get; set; }
    public uint StopChannelStatus { get; set; } = PduConstants.CoPStatusFinished;
    public bool StopChannelEmitsEvent { get; set; } = true;

    public uint ReadInitValue(uint module, uint link, uint id, out uint value)
    {
        value = id == 158 ? Destination : 0;
        return 0;
    }

    public uint StartChannelCommunication(uint module, uint link, out uint cop)
    {
        Calls.Add("StartChannel");
        cop = CopHandle - 1;
        if (StartChannelResult == 0)
        {
            Events.Enqueue(new(PduConstants.ItemTypeStatus, cop, StartChannelStatus, 0, 0, []));
        }
        return StartChannelResult;
    }

    public uint StopChannelCommunication(uint module, uint link, out uint cop)
    {
        Calls.Add("StopChannel");
        cop = _nextCopHandle++;
        if (StopChannelResult == 0 && StopChannelEmitsEvent)
        {
            Events.Enqueue(new(PduConstants.ItemTypeStatus, cop, StopChannelStatus, 0, 0, []));
        }
        return StopChannelResult;
    }
    public const uint CopHandle = 0x2001;
    public const uint HMod = 0x1000_0001;
    public const uint CllHandle = 0x3001;
    public const uint ResourceId = 0x4017;

    public List<string> Calls { get; } = [];

    public List<PduModuleInfo> Modules { get; } =
    [
        new PduModuleInfo(
            PduConstants.Vas6154ModuleTypeId,
            HMod,
            "VAS6154A",
            "6005622",
            PduConstants.ModuleStatusAvailable),
    ];

    public Dictionary<string, uint> ObjectIds { get; } = new(StringComparer.Ordinal)
    {
        [PduConstants.BusTypeCan] = 0x0101,
        [PduConstants.ProtocolIsoTp] = 0x0102,
        [PduConstants.PinTypeHigh] = 0x0103,
        [PduConstants.PinTypeLow] = 0x0104,
        [PduConstants.ComParamCanPhysReqId] = 0x0105,
        [PduConstants.ComParamCanRespUsdtId] = 0x0106,
    };

    public Queue<PduEvent> Events { get; } = new();

    /// <summary>Response payload returned as a PDU_IT_RESULT on the next send.</summary>
    public byte[]? NextResponse { get; set; }

    /// <summary>Returns the response for one request, so a scenario can answer by service.</summary>
    public Func<byte[], byte[]?>? ResponseFactory { get; set; }
    public uint? ResponseIdentifierOverride { get; set; }
    public uint EmptyEventResult { get; set; } = PduConstants.ErrEventQueueEmpty;
    public uint CancelResult { get; set; }
    public Action<uint>? OnCancel { get; set; }
    public uint DisconnectResult { get; set; }
    public uint DestroyResult { get; set; }
    public uint ModuleDisconnectResult { get; set; }
    public uint LastErrorLink { get; private set; }
    public Action? OnModuleConnect { get; set; }
    public Action? OnStartSendReceive { get; set; }
    public Action<PduEvent>? OnEventRead { get; set; }

    /// <summary>When true the next send never produces an event (timeout).</summary>
    public bool EmitTimeout { get; set; }

    public bool StartSendReceiveFails { get; set; }

    /// <summary>Return code for <see cref="CreateComLogicalLink"/> (0x50 reproduces INVALID_PARAMETERS).</summary>
    public uint CreateCllResult { get; set; } = PduConstants.StatusNoError;

    /// <summary>Module status reported by <see cref="GetStatus"/> after connect.</summary>
    public uint StatusAfterConnect { get; set; } = PduConstants.ModuleStatusReady;

    /// <summary>CLL status reported by <see cref="GetStatus"/> once a link exists.</summary>
    public uint CllStatus { get; set; } = PduConstants.CllStatusCommStarted;

    public uint? ModuleStatusResult { get; set; }

    public uint? CllStatusResult { get; set; }

    public uint GetStatusResult { get; set; } = PduConstants.StatusNoError;

    public uint GetStatusExtraInfo { get; set; }

    public uint LastErrorResult { get; set; } = PduConstants.StatusNoError;

    public uint LastErrorCode { get; set; }

    public uint LastErrorExtraInfo { get; set; }

    public uint SetUniqueResponseResult { get; set; }
    public List<PduUniqueParameter> Template { get; } = [new(0x0105, 0x7E0), new(0x0106, 0x7E8), new(0x0107, 5)];
    public PduUniqueParameter[] ConfiguredParameters { get; private set; } = [];

    public List<byte[]> Sent { get; } = [];

    public List<uint> ExpectedResponseIds { get; } = [];

    public List<(int CanId, int ResponseCanId)> RequestedCanIds { get; } = [];

    public List<PduPin> CreatedPins { get; } = [];
    public List<(uint Module, uint Bus, uint Protocol, PduPin[] Pins)> ResourceQueries { get; } = [];
    public OperationResult<IReadOnlyList<uint>> Resources { get; set; } =
        OperationResult<IReadOnlyList<uint>>.Ok([ResourceId]);
    public uint CreatedResourceId { get; private set; }

    public List<uint> Cancelled { get; } = [];

    private uint _activeResponseId;
    private uint _nextCopHandle = CopHandle;
    private bool _disposed;

    public uint Construct()
    {
        Calls.Add("Construct");
        return PduConstants.StatusNoError;
    }

    public uint Destruct()
    {
        Calls.Add("Destruct");
        return PduConstants.StatusNoError;
    }

    public OperationResult<IReadOnlyList<PduModuleInfo>> GetModules()
    {
        Calls.Add("GetModules");
        return OperationResult<IReadOnlyList<PduModuleInfo>>.Ok(Modules);
    }

    public uint ModuleConnect(uint hMod)
    {
        Calls.Add($"ModuleConnect:0x{hMod:X8}");
        OnModuleConnect?.Invoke();
        return PduConstants.StatusNoError;
    }

    public uint ModuleDisconnect(uint hMod)
    {
        Calls.Add("ModuleDisconnect");
        return ModuleDisconnectResult;
    }

    public uint GetObjectId(uint objectType, string shortName, out uint objectId)
    {
        Calls.Add($"GetObjectId:{shortName}");
        if (ObjectIds.TryGetValue(shortName, out objectId))
        {
            return PduConstants.StatusNoError;
        }

        objectId = 0;
        return 0xC0DE_0001;
    }

    public OperationResult<IReadOnlyList<uint>> GetResourceIds(
        uint hMod, uint busTypeId, uint protocolId, IReadOnlyList<PduPin> pins)
    {
        Calls.Add("GetResourceIds");
        ResourceQueries.Add((hMod, busTypeId, protocolId, [.. pins]));
        return Resources;
    }

    public uint CreateComLogicalLink(
        uint hMod,
        uint busTypeId,
        uint protocolId,
        IReadOnlyList<PduPin> pins,
        uint resourceId,
        out uint cllHandle)
    {
        Calls.Add($"CreateComLogicalLink:bus=0x{busTypeId:X} proto=0x{protocolId:X}");
        CreatedResourceId = resourceId;
        CreatedPins.Clear();
        CreatedPins.AddRange(pins);
        cllHandle = CllHandle;
        return CreateCllResult;
    }

    public OperationResult<IReadOnlyList<PduUniqueParameter>> GetUniqueResponseTemplate(
        uint hMod, uint cllHandle)
    {
        Calls.Add("GetUniqueResponseTemplate");
        return OperationResult<IReadOnlyList<PduUniqueParameter>>.Ok(Template);
    }

    public uint SetUniqueResponse(uint hMod, uint cllHandle, uint responseIdentifier,
        IReadOnlyList<PduUniqueParameter> parameters)
    {
        Calls.Add("SetUniqueResponse");
        if (SetUniqueResponseResult != PduConstants.StatusNoError)
        {
            return SetUniqueResponseResult;
        }

        ConfiguredParameters = [.. parameters];
        var addresses = new Dictionary<uint, uint>();
        foreach (var parameter in parameters)
        {
            addresses.Add(parameter.Id, parameter.Value);
        }
        if (addresses.ContainsKey(0x0105))
            RequestedCanIds.Add(((int)addresses[0x0105], (int)addresses[0x0106]));
        _activeResponseId = responseIdentifier;
        return PduConstants.StatusNoError;
    }

    public uint Connect(uint hMod, uint cllHandle)
    {
        Calls.Add("Connect");
        return PduConstants.StatusNoError;
    }

    public uint GetStatus(
        uint hMod,
        uint cllHandle,
        uint copHandle,
        out uint status,
        out uint extraInfo)
    {
        Calls.Add("GetStatus");
        var moduleStatus = cllHandle == PduConstants.HandleUndefined;
        status = moduleStatus ? StatusAfterConnect : CllStatus;
        extraInfo = GetStatusExtraInfo;
        return moduleStatus
            ? ModuleStatusResult ?? GetStatusResult
            : CllStatusResult ?? GetStatusResult;
    }

    public uint GetLastError(
        uint hMod,
        uint cllHandle,
        out uint errorCode,
        out uint extraErrorInfo)
    {
        Calls.Add("GetLastError");
        LastErrorLink = cllHandle;
        errorCode = LastErrorCode;
        extraErrorInfo = LastErrorExtraInfo;
        return LastErrorResult;
    }

    public uint Disconnect(uint hMod, uint cllHandle)
    {
        Calls.Add("Disconnect");
        return DisconnectResult;
    }

    public uint DestroyComLogicalLink(uint hMod, uint cllHandle)
    {
        Calls.Add("DestroyComLogicalLink");
        return DestroyResult;
    }

    public uint StartSendReceive(
        uint hMod,
        uint cllHandle,
        byte[] data,
        uint responseIdentifier,
        out uint copHandle)
    {
        Calls.Add("StartSendReceive");
        Sent.Add(data);
        ExpectedResponseIds.Add(responseIdentifier);
        OnStartSendReceive?.Invoke();
        copHandle = _nextCopHandle++;

        if (StartSendReceiveFails)
        {
            return 0xC0DE_0002;
        }

        if (EmitTimeout)
        {
            return PduConstants.StatusNoError;
        }

        if (ResponseFactory?.Invoke(data) is { } factoryResponse)
        {
            Events.Enqueue(new PduEvent(
                PduConstants.ItemTypeResult,
                copHandle,
                0,
                0,
                0,
                factoryResponse,
                ResponseIdentifierOverride ?? _activeResponseId));
        }
        else if (NextResponse is not null)
        {
            Events.Enqueue(new PduEvent(
                PduConstants.ItemTypeResult,
                copHandle,
                0,
                0,
                0,
                NextResponse,
                ResponseIdentifierOverride ?? _activeResponseId));
        }

        Events.Enqueue(new PduEvent(PduConstants.ItemTypeStatus, copHandle, PduConstants.CoPStatusFinished, 0, 0, []));
        return PduConstants.StatusNoError;
    }

    public uint GetEventItem(uint hMod, uint cllHandle, out PduEvent item)
    {
        if (Events.TryDequeue(out item))
        {
            OnEventRead?.Invoke(item);
            return PduConstants.StatusNoError;
        }

        item = default;
        return EmptyEventResult;
    }

    public uint CancelComPrimitive(uint hMod, uint cllHandle, uint copHandle)
    {
        Calls.Add("CancelComPrimitive");
        Cancelled.Add(copHandle);
        OnCancel?.Invoke(copHandle);
        return CancelResult;
    }

    public void Dispose()
    {
        Calls.Add("Dispose");
        _disposed = true;
    }

    public bool IsDisposed => _disposed;
}
