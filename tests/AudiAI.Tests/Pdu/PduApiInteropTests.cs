using System;
using System.Runtime.InteropServices;
using AudiAI.Communication.Pdu;
using Xunit;

namespace AudiAI.Tests.Pdu;

/// <summary>
/// Interop tests for the native <see cref="PduApi"/> marshalling. They build the API with
/// stub delegates, so no DLL is loaded and no vehicle traffic happens; the point is to prove
/// exactly what is handed to <c>PDUCreateComLogicalLink</c>.
/// </summary>
public sealed class PduApiInteropTests
{
    [Fact]
    public void CreateComLogicalLink_PassesCreateFlagsAndUndefinedResourceId()
    {
        uint capturedResourceId = 0;
        uint capturedNumFlagBytes = 0;
        byte[]? capturedFlags = null;
        PduStructs.ResourceData capturedResource = default;
        PduPin[] capturedPins = [];

        PduApi.CreateComLogicalLinkDelegate create =
            (uint _, ref PduStructs.ResourceData resource, uint resourceId, IntPtr _, out uint cll, IntPtr flags) =>
            {
                capturedResource = resource;
                capturedResourceId = resourceId;

                // ISO 22900-2: a NULL pCllCreateFlag is PDU_ERR_INVALID_PARAMETERS (0x50).
                Assert.NotEqual(IntPtr.Zero, flags);
                var flagData = Marshal.PtrToStructure<PduStructs.PduFlagData>(flags);
                capturedNumFlagBytes = flagData.NumFlagBytes;
                capturedFlags = new byte[flagData.NumFlagBytes];
                if (flagData.NumFlagBytes > 0)
                {
                    Marshal.Copy(flagData.FlagData, capturedFlags, 0, capturedFlags.Length);
                }

                var pinSize = Marshal.SizeOf<PduStructs.PinData>();
                capturedPins = new PduPin[resource.NumPinData];
                for (var index = 0; index < resource.NumPinData; index++)
                {
                    var pin = Marshal.PtrToStructure<PduStructs.PinData>(
                        IntPtr.Add(resource.DlCPinData, index * pinSize));
                    capturedPins[index] = new PduPin(pin.DlCPinNumber, pin.DlCPinTypeId);
                }

                cll = 0x42;
                return PduConstants.StatusNoError;
            };

        var api = CreateApi(create);

        var result = api.CreateComLogicalLink(
            FakePduApi.HMod,
            busTypeId: 0x0101,
            protocolId: 0x0102,
            pins: [new PduPin(6, 0x0103), new PduPin(14, 0x0104)],
            resourceId: PduConstants.IdUndefined,
            out var cllHandle);

        Assert.Equal(PduConstants.StatusNoError, result);
        Assert.Equal(0x42u, cllHandle);
        Assert.Equal(PduConstants.IdUndefined, capturedResourceId);
        Assert.Equal(0x0101u, capturedResource.BusTypeId);
        Assert.Equal(0x0102u, capturedResource.ProtocolId);
        Assert.Equal(2u, capturedResource.NumPinData);
        Assert.Equal(new[] { new PduPin(6, 0x0103), new PduPin(14, 0x0104) }, capturedPins);
        Assert.Equal(4u, capturedNumFlagBytes);
        Assert.Equal(new byte[4], capturedFlags);
    }

    [Theory]
    [InlineData("AudiAI.Communication.Pdu.PduStructs+ModuleItem", 16)]
    [InlineData("AudiAI.Communication.Pdu.PduStructs+ModuleData", 32)]
    [InlineData("AudiAI.Communication.Pdu.PduStructs+PinData", 8)]
    [InlineData("AudiAI.Communication.Pdu.PduStructs+ResourceData", 24)]
    [InlineData("AudiAI.Communication.Pdu.PduStructs+PduFlagData", 16)]
    [InlineData("AudiAI.Communication.Pdu.PduStructs+ExpectedResponseData", 48)]
    [InlineData("AudiAI.Communication.Pdu.PduStructs+ComPrimitiveControlData", 48)]
    [InlineData("AudiAI.Communication.Pdu.PduStructs+ParamItem", 24)]
    [InlineData("AudiAI.Communication.Pdu.PduStructs+EventItem", 32)]
    [InlineData("AudiAI.Communication.Pdu.PduStructs+ResultData", 72)]
    [InlineData("AudiAI.Communication.Pdu.PduStructs+ErrorData", 8)]
    public void StructLayout_MatchesPduApiHeader(string typeName, int expectedSize)
    {
        var type = typeof(PduApi).Assembly.GetType(typeName);

        Assert.NotNull(type);
        Assert.Equal(expectedSize, Marshal.SizeOf(type));
    }

    private static PduApi CreateApi(PduApi.CreateComLogicalLinkDelegate create)
    {
        return new PduApi(
            library: IntPtr.Zero,
            construct: (IntPtr _, IntPtr _) => PduConstants.StatusNoError,
            destruct: () => PduConstants.StatusNoError,
            getModuleIds: (out IntPtr item) =>
            {
                item = IntPtr.Zero;
                return PduConstants.StatusNoError;
            },
            destroyItem: (IntPtr _) => PduConstants.StatusNoError,
            moduleConnect: (uint _) => PduConstants.StatusNoError,
            moduleDisconnect: (uint _) => PduConstants.StatusNoError,
            getLastError: (uint _, uint _, out uint errorCode, out uint copHandle, out uint timestamp, out uint extraInfo) =>
            {
                errorCode = 0;
                copHandle = PduConstants.HandleUndefined;
                timestamp = 0;
                extraInfo = 0;
                return PduConstants.StatusNoError;
            },
            getStatus: (uint _, uint _, uint _, out uint status, out uint timestamp, out uint extraInfo) =>
            {
                status = PduConstants.ModuleStatusReady;
                timestamp = 0;
                extraInfo = 0;
                return PduConstants.StatusNoError;
            },
            getObjectId: (uint _, string _, out uint objectId) =>
            {
                objectId = 0;
                return PduConstants.StatusNoError;
            },
            createComLogicalLink: create,
            setComParam: (uint _, uint _, ref PduStructs.ParamItem _) => PduConstants.StatusNoError,
            connect: (uint _, uint _) => PduConstants.StatusNoError,
            disconnect: (uint _, uint _) => PduConstants.StatusNoError,
            destroyComLogicalLink: (uint _, uint _) => PduConstants.StatusNoError,
            startComPrimitive: (
                uint _,
                uint _,
                uint _,
                uint _,
                IntPtr _,
                ref PduStructs.ComPrimitiveControlData _,
                IntPtr _,
                out uint copHandle) =>
            {
                copHandle = 0;
                return PduConstants.StatusNoError;
            },
            getEventItem: (uint _, uint _, out IntPtr item) =>
            {
                item = IntPtr.Zero;
                return PduConstants.StatusNoError;
            },
            cancelComPrimitive: (uint _, uint _, uint _) => PduConstants.StatusNoError);
    }
}
