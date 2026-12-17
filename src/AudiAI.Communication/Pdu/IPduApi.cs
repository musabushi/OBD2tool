using System;
using System.Collections.Generic;
using AudiAI.Core.Abstractions;

namespace AudiAI.Communication.Pdu;

internal interface ITp20PduApi : IPduApi
{
    uint ReadInitValue(uint module, uint link, uint id, out uint value);
    uint StartChannelCommunication(uint module, uint link, out uint cop);
    uint StopChannelCommunication(uint module, uint link, out uint cop);
}

/// <summary>An MVCI protocol module reported by <c>PDUGetModuleIds</c>.</summary>
public readonly record struct PduModuleInfo(
    uint ModuleTypeId,
    uint HMod,
    string Name,
    string AdditionalInfo,
    uint Status);

/// <summary>One DLC pin and its MDF pin type id (CAN high/low).</summary>
public readonly record struct PduPin(uint Number, uint PinTypeId);

/// <summary>One unsigned 32-bit UNIQUE_ID parameter from the CAN profile.</summary>
public readonly record struct PduUniqueParameter(uint Id, uint Value);

/// <summary>A decoded event item from <c>PDUGetEventItem</c>.</summary>
public readonly record struct PduEvent(
    uint ItemType,
    uint HCop,
    uint Status,
    uint ErrorCode,
    uint ExtraErrorInfo,
    byte[] Data,
    uint? UniqueResponseIdentifier = null);

/// <summary>
/// Testable facade over the ISO 22900-2 D-PDU API functions. Every method returns the raw
/// <c>T_PDU_ERROR</c> code; <see cref="PduConstants.StatusNoError"/> means success.
/// </summary>
public interface IPduApi : IDisposable
{
    uint Construct();

    uint Destruct();

    /// <summary>Reads and destroys the module list item, returning the decoded modules.</summary>
    OperationResult<IReadOnlyList<PduModuleInfo>> GetModules();

    uint ModuleConnect(uint hMod);

    uint ModuleDisconnect(uint hMod);

    /// <summary>Reads the last error stored for a module or ComLogicalLink.</summary>
    uint GetLastError(uint hMod, uint cllHandle, out uint errorCode, out uint extraErrorInfo);

    /// <summary>Reads the status of a module, ComLogicalLink or ComPrimitive.</summary>
    uint GetStatus(uint hMod, uint cllHandle, uint copHandle, out uint status, out uint extraInfo);

    uint GetObjectId(uint objectType, string shortName, out uint objectId);

    /// <summary>Returns the selected module's resource IDs for an exact bus, protocol and DLC pin tuple.</summary>
    OperationResult<IReadOnlyList<uint>> GetResourceIds(
        uint hMod, uint busTypeId, uint protocolId, IReadOnlyList<PduPin> pins) =>
        OperationResult<IReadOnlyList<uint>>.NotSupported("PDUGetResourceIds stöds inte av detta D-PDU API.");

    uint CreateComLogicalLink(
        uint hMod,
        uint busTypeId,
        uint protocolId,
        IReadOnlyList<PduPin> pins,
        uint resourceId,
        out uint cllHandle);

    OperationResult<IReadOnlyList<PduUniqueParameter>> GetUniqueResponseTemplate(uint hMod, uint cllHandle);

    uint SetUniqueResponse(uint hMod, uint cllHandle, uint responseIdentifier,
        IReadOnlyList<PduUniqueParameter> parameters);

    uint Connect(uint hMod, uint cllHandle);

    uint Disconnect(uint hMod, uint cllHandle);

    uint DestroyComLogicalLink(uint hMod, uint cllHandle);

    /// <summary>Starts one send/receive ComPrimitive on the active physical link.</summary>
    uint StartSendReceive(
        uint hMod,
        uint cllHandle,
        byte[] data,
        uint responseIdentifier,
        out uint copHandle);

    /// <summary>
    /// Pops one event item. Returns <see cref="PduConstants.StatusNoError"/> when an item was
    /// read and copied. Only PDU_ERR_EVENT_QUEUE_EMPTY means no event is currently available.
    /// </summary>
    uint GetEventItem(uint hMod, uint cllHandle, out PduEvent item);

    uint CancelComPrimitive(uint hMod, uint cllHandle, uint copHandle);
}
