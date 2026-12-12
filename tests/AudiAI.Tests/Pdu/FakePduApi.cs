using System;
using System.Collections.Generic;
using AudiAI.Communication.Pdu;
using AudiAI.Core.Abstractions;

namespace AudiAI.Tests.Pdu;

/// <summary>
/// In-memory <see cref="IPduApi"/> that records every call and lets each test script the
/// module list and the next ComPrimitive result. No native code and no vehicle traffic.
/// </summary>
internal sealed class FakePduApi : IPduApi
{
    public const uint CopHandle = 0x2001;
    public const uint HMod = 0x1000_0001;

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

    /// <summary>When true the next send never produces an event (timeout).</summary>
    public bool EmitTimeout { get; set; }

    public bool StartSendReceiveFails { get; set; }

    /// <summary>Return code for <see cref="CreateComLogicalLink"/> (0x50 reproduces INVALID_PARAMETERS).</summary>
    public uint CreateCllResult { get; set; } = PduConstants.StatusNoError;

    /// <summary>Module status reported by <see cref="GetStatus"/> after connect.</summary>
    public uint StatusAfterConnect { get; set; } = PduConstants.ModuleStatusReady;

    public uint GetStatusResult { get; set; } = PduConstants.StatusNoError;

    public uint GetStatusExtraInfo { get; set; }

    public uint LastErrorResult { get; set; } = PduConstants.StatusNoError;

    public uint LastErrorCode { get; set; }

    public uint LastErrorExtraInfo { get; set; }

    /// <summary>If true, <see cref="SetComParam"/> returns <see cref="PduConstants.ErrComParamNotSupported"/> for unique ID params.</summary>
    public bool SetComParamReturnsNotSupported { get; set; }

    public List<byte[]> Sent { get; } = [];

    public List<bool> UsedWorkingBuffers { get; } = [];

    public List<(int CanId, int ResponseCanId)> RequestedCanIds { get; } = [];

    public List<PduPin> CreatedPins { get; } = [];

    public List<uint> Cancelled { get; } = [];

    private uint _lastRequestComParam;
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
        return PduConstants.StatusNoError;
    }

    public uint ModuleDisconnect(uint hMod)
    {
        Calls.Add("ModuleDisconnect");
        return PduConstants.StatusNoError;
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

    public uint CreateComLogicalLink(
        uint hMod,
        uint busTypeId,
        uint protocolId,
        IReadOnlyList<PduPin> pins,
        uint resourceId,
        out uint cllHandle)
    {
        Calls.Add($"CreateComLogicalLink:bus=0x{busTypeId:X} proto=0x{protocolId:X}");
        CreatedPins.Clear();
        CreatedPins.AddRange(pins);
        cllHandle = 0x3001;
        return CreateCllResult;
    }

    public uint SetComParam(
        uint hMod,
        uint cllHandle,
        uint comParamId,
        uint comParamDataType,
        uint comParamClass,
        uint value)
    {
        Calls.Add($"SetComParam:0x{comParamId:X4}=0x{value:X4}");
        if (comParamId == ObjectIds[PduConstants.ComParamCanPhysReqId])
        {
            _lastRequestComParam = value;
            RequestedCanIds.Add((unchecked((int)value), 0));
        }
        else if (comParamId == ObjectIds[PduConstants.ComParamCanRespUsdtId])
        {
            var last = RequestedCanIds[^1];
            RequestedCanIds[^1] = (last.CanId, unchecked((int)value));
        }

        if (SetComParamReturnsNotSupported &&
            (comParamId == ObjectIds[PduConstants.ComParamCanPhysReqId] ||
             comParamId == ObjectIds[PduConstants.ComParamCanRespUsdtId]))
        {
            return PduConstants.ErrComParamNotSupported;
        }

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
        status = StatusAfterConnect;
        extraInfo = GetStatusExtraInfo;
        return GetStatusResult;
    }

    public uint GetLastError(
        uint hMod,
        uint cllHandle,
        out uint errorCode,
        out uint extraErrorInfo)
    {
        Calls.Add("GetLastError");
        errorCode = LastErrorCode;
        extraErrorInfo = LastErrorExtraInfo;
        return LastErrorResult;
    }

    public uint Disconnect(uint hMod, uint cllHandle)
    {
        Calls.Add("Disconnect");
        return PduConstants.StatusNoError;
    }

    public uint DestroyComLogicalLink(uint hMod, uint cllHandle)
    {
        Calls.Add("DestroyComLogicalLink");
        return PduConstants.StatusNoError;
    }

    public uint StartSendReceive(
        uint hMod,
        uint cllHandle,
        byte[] data,
        bool useWorkingBuffer,
        out uint copHandle)
    {
        Calls.Add("StartSendReceive");
        Sent.Add(data);
        UsedWorkingBuffers.Add(useWorkingBuffer);
        copHandle = CopHandle;

        if (StartSendReceiveFails)
        {
            return 0xC0DE_0002;
        }

        if (EmitTimeout)
        {
            return PduConstants.StatusNoError;
        }

        if (NextResponse is not null)
        {
            Events.Enqueue(new PduEvent(
                PduConstants.ItemTypeResult,
                CopHandle,
                0,
                0,
                0,
                NextResponse));
        }
        else
        {
            Events.Enqueue(new PduEvent(
                PduConstants.ItemTypeStatus,
                CopHandle,
                PduConstants.CoPStatusFinished,
                0,
                0,
                []));
        }

        return PduConstants.StatusNoError;
    }

    public uint GetEventItem(uint hMod, uint cllHandle, out PduEvent item)
    {
        if (Events.TryDequeue(out item))
        {
            return PduConstants.StatusNoError;
        }

        item = default;
        return 0x0000_0001;
    }

    public uint CancelComPrimitive(uint hMod, uint cllHandle, uint copHandle)
    {
        Calls.Add("CancelComPrimitive");
        Cancelled.Add(copHandle);
        return PduConstants.StatusNoError;
    }

    public void Dispose()
    {
        Calls.Add("Dispose");
        _disposed = true;
    }

    public bool LastRequestCanIdWas(uint value) => _lastRequestComParam == value;

    public bool IsDisposed => _disposed;
}
