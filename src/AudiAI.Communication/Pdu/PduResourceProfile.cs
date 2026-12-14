using System;
using System.Collections.Generic;
using System.Threading;
using AudiAI.Core.Abstractions;

namespace AudiAI.Communication.Pdu;

/// <summary>Vendor object names for one protocol, bus and connector pin assignment.</summary>
internal sealed record PduResourceProfile(
    string Protocol, string Bus, IReadOnlyList<(uint Number, string Type)> Pins)
{
    internal static readonly PduResourceProfile UdsIsoTp = HighSpeedCan(PduConstants.ProtocolIsoTp);
    internal static readonly PduResourceProfile ObdIsoTp = HighSpeedCan("ISO_OBD_on_ISO_15765_4");
    internal static readonly PduResourceProfile VwTp20 = HighSpeedCan("MSP_VW2000LP_on_TP20");
    internal static readonly PduResourceProfile VwTp16 = HighSpeedCan("MSP_VW2000LP_on_TP16");
    internal static readonly PduResourceProfile Kw1281Tp16 = HighSpeedCan("MSP_KW1281_on_TP16");
    internal static readonly PduResourceProfile Kw1281KLine =
        new("MSP_KW1281_on_ISO_9141_2", "ISO_9141_2_UART", [(7, "K")]);

    private static PduResourceProfile HighSpeedCan(string protocol) =>
        new(protocol, PduConstants.BusTypeCan, [(6, PduConstants.PinTypeHigh), (14, PduConstants.PinTypeLow)]);

    internal OperationResult<PduResourceSelection> FindSingle(
        IPduApi api, uint module, CancellationToken token, Action<string>? trace = null)
    {
        var bus = Resolve(PduConstants.ObjectTypeBusType, Bus);
        if (!bus.Success)
        {
            return OperationResult<PduResourceSelection>.Failed(bus.Message);
        }

        var protocol = Resolve(PduConstants.ObjectTypeProtocol, Protocol);
        if (!protocol.Success)
        {
            return OperationResult<PduResourceSelection>.Failed(protocol.Message);
        }

        var pins = new PduPin[Pins.Count];
        for (var index = 0; index < pins.Length; index++)
        {
            var (number, name) = Pins[index];
            var pin = Resolve(PduConstants.ObjectTypePinType, name);
            if (!pin.Success)
            {
                return OperationResult<PduResourceSelection>.Failed(pin.Message);
            }
            pins[index] = new PduPin(number, pin.Value);
        }

        token.ThrowIfCancellationRequested();
        var resources = api.GetResourceIds(module, bus.Value, protocol.Value, pins);
        var route = $"{Protocol}, {Bus}, DLC {string.Join("/", Array.ConvertAll(pins, pin => pin.Number))}";
        if (!resources.Success)
        {
            return OperationResult<PduResourceSelection>.Failed($"{route}: {resources.Message}");
        }

        var ids = resources.Value!;
        if (ids.Count == 0)
        {
            return OperationResult<PduResourceSelection>.NotSupported($"Ingen D-PDU-resurs för {route} på vald modul.");
        }
        if (ids.Count != 1)
        {
            return OperationResult<PduResourceSelection>.Failed(
                $"Tvetydigt D-PDU-resursval för {route}: {ids.Count} resurser på vald modul.");
        }
        if (ids[0] is PduConstants.IdUndefined or PduConstants.HandleUndefined)
        {
            return OperationResult<PduResourceSelection>.Failed($"Ogiltigt D-PDU-resurs-id för {route}.");
        }

        trace?.Invoke($"PDUGetResourceIds=0x00000000 resurs=0x{ids[0]:X8} ({route})");
        return OperationResult<PduResourceSelection>.Ok(new(bus.Value, protocol.Value, pins, ids[0]));

        OperationResult<uint> Resolve(uint objectType, string name)
        {
            token.ThrowIfCancellationRequested();
            var status = api.GetObjectId(objectType, name, out var id);
            trace?.Invoke($"PDUGetObjectId('{name}')=0x{status:X8} id=0x{id:X8}");
            return status == PduConstants.StatusNoError && id is not (PduConstants.IdUndefined or PduConstants.HandleUndefined)
                ? OperationResult<uint>.Ok(id)
                : OperationResult<uint>.Failed($"PDUGetObjectId('{name}')=0x{status:X8}, id=0x{id:X8}.");
        }
    }
}

internal sealed record PduResourceSelection(uint BusTypeId, uint ProtocolId, PduPin[] Pins, uint ResourceId);
