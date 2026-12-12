using System;
using System.Collections.Generic;
using AudiAI.Core.Abstractions;

namespace AudiAI.Communication.Pdu;

/// <summary>An MVCI protocol module reported by <c>PDUGetModuleIds</c>.</summary>
public readonly record struct PduModuleInfo(
    uint ModuleTypeId,
    uint HMod,
    string Name,
    string AdditionalInfo,
    uint Status);

/// <summary>One DLC pin and its MDF pin type id (CAN high/low).</summary>
public readonly record struct PduPin(uint Number, uint PinTypeId);

/// <summary>A decoded event item from <c>PDUGetEventItem</c>.</summary>
public readonly record struct PduEvent(
    uint ItemType,
    uint HCop,
    uint Status,
    uint ErrorCode,
    uint ExtraErrorInfo,
    byte[] Data);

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

    uint CreateComLogicalLink(
        uint hMod,
        uint busTypeId,
        uint protocolId,
        IReadOnlyList<PduPin> pins,
        uint resourceId,
        out uint cllHandle);

    uint SetComParam(
        uint hMod,
        uint cllHandle,
        uint comParamId,
        uint comParamDataType,
        uint comParamClass,
        uint value);

    uint Connect(uint hMod, uint cllHandle);

    uint Disconnect(uint hMod, uint cllHandle);

    uint DestroyComLogicalLink(uint hMod, uint cllHandle);

    /// <summary>Starts one send/receive ComPrimitive (physical CAN ids from the ComParams).</summary>
    /// <param name="useWorkingBuffer">
    /// True attaches the working ComParam buffer to this ComPrimitive only (temporary CAN ids).
    /// </param>
    uint StartSendReceive(
        uint hMod,
        uint cllHandle,
        byte[] data,
        bool useWorkingBuffer,
        out uint copHandle);

    /// <summary>
    /// Pops one event item. Returns <see cref="PduConstants.StatusNoError"/> when an item was
    /// read (the native item is destroyed and its data copied); any other value means the
    /// queue is empty.
    /// </summary>
    uint GetEventItem(uint hMod, uint cllHandle, out PduEvent item);

    uint CancelComPrimitive(uint hMod, uint cllHandle, uint copHandle);
}
