using System;
using System.Collections.Generic;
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
            (uint _, IntPtr data, uint resourceId, IntPtr _, out uint cll, IntPtr flags) =>
            {
                var resource = Marshal.PtrToStructure<PduStructs.ResourceData>(data);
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

    [Fact]
    public void CreateComLogicalLink_WithDiscoveredId_PassesNullTupleAndInitializedFlags()
    {
        using var api = CreateApi((uint module, IntPtr tuple, uint resource, IntPtr _, out uint link, IntPtr flags) =>
        {
            Assert.Equal(FakePduApi.HMod, module);
            Assert.Equal(IntPtr.Zero, tuple);
            Assert.Equal(FakePduApi.ResourceId, resource);
            var createFlags = Marshal.PtrToStructure<PduStructs.PduFlagData>(flags);
            Assert.Equal(4u, createFlags.NumFlagBytes);
            Assert.Equal(0, Marshal.ReadInt32(createFlags.FlagData));
            link = FakePduApi.CllHandle;
            return 0;
        });

        Assert.Equal(0u, api.CreateComLogicalLink(FakePduApi.HMod, 1, 2, [new(6, 0), new(14, 1)],
            FakePduApi.ResourceId, out var link));
        Assert.Equal(FakePduApi.CllHandle, link);
    }

    [Theory]
    [InlineData(FakePduApi.HMod, true)]
    [InlineData(FakePduApi.HMod + 1, false)]
    public void GetResourceIds_CopiesAndReleasesMatchingModuleItem(uint reportedModule, bool success)
    {
        var allocations = new List<IntPtr>();
        try
        {
            var pointer = Allocate(FakePduApi.ResourceId, allocations);
            var data = Allocate(new PduStructs.ResourceIdItemData
            {
                HMod = reportedModule, NumIds = 1, ResourceIds = pointer,
            }, allocations);
            var table = Allocate(new PduStructs.ResourceIdItem
            {
                ItemType = PduConstants.ItemTypeResourceId, NumModules = 1, ModuleResources = data,
            }, allocations);

            var released = 0;
            using var api = CreateApi(
                getResources: (uint module, ref PduStructs.ResourceData request, out IntPtr item) =>
                {
                    Assert.Equal(FakePduApi.HMod, module);
                    Assert.Equal((1u, 2u, 2u), (request.BusTypeId, request.ProtocolId, request.NumPinData));
                    var first = Marshal.PtrToStructure<PduStructs.PinData>(request.DlCPinData);
                    var second = Marshal.PtrToStructure<PduStructs.PinData>(
                        IntPtr.Add(request.DlCPinData, Marshal.SizeOf<PduStructs.PinData>()));
                    Assert.Equal((6u, 0u), (first.DlCPinNumber, first.DlCPinTypeId));
                    Assert.Equal((14u, 1u), (second.DlCPinNumber, second.DlCPinTypeId));
                    item = table;
                    return 0;
                },
                destroy: item =>
                {
                    Assert.Equal(table, item);
                    released++;
                    FreeAllocations(allocations);
                    return 0;
                });

            var result = api.GetResourceIds(FakePduApi.HMod, 1, 2, [new(6, 0), new(14, 1)]);

            Assert.Equal(success, result.Success);
            Assert.Equal(1, released);
            if (success)
            {
                Assert.Equal(FakePduApi.ResourceId, Assert.Single(result.Value!));
            }
        }
        finally
        {
            FreeAllocations(allocations);
        }
    }

    [Fact]
    public void GetResourceIds_PreservesNativeErrorCode()
    {
        using var api = CreateApi(getResources: (uint _, ref PduStructs.ResourceData _, out IntPtr item) =>
        {
            item = IntPtr.Zero;
            return 0xA1;
        });

        var result = api.GetResourceIds(FakePduApi.HMod, 1, 2, [new(6, 0), new(14, 1)]);

        Assert.False(result.Success);
        Assert.Contains("0x000000A1", result.Message, StringComparison.Ordinal);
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
    [InlineData("AudiAI.Communication.Pdu.PduStructs+UniqueResponseTable", 16)]
    [InlineData("AudiAI.Communication.Pdu.PduStructs+UniqueResponseEntry", 16)]
    [InlineData("AudiAI.Communication.Pdu.PduStructs+EventItem", 32)]
    [InlineData("AudiAI.Communication.Pdu.PduStructs+ResultData", 72)]
    [InlineData("AudiAI.Communication.Pdu.PduStructs+ErrorData", 8)]
    public void StructLayout_MatchesPduApiHeader(string typeName, int expectedSize)
    {
        var type = typeof(PduApi).Assembly.GetType(typeName);

        Assert.NotNull(type);
        Assert.Equal(expectedSize, Marshal.SizeOf(type));
    }

    [Fact]
    public void UniqueResponseTable_CopiesTemplate_FreesNativeItem_AndWritesNewPhysicalEntry()
    {
        var allocations = new List<IntPtr>();
        try
        {
            var value = Allocate(0x7E0, allocations);
            var parameter = Allocate(new PduStructs.ParamItem
            {
                ItemType = 0x1200, ComParamId = 61, ComParamDataType = 0x105, ComParamClass = 6, ComParamData = value,
            }, allocations);
            var entry = Allocate(new PduStructs.UniqueResponseEntry
            {
                UniqueRespIdentifier = 0xFFFFFFFE, NumParamItems = 1, Parameters = parameter,
            }, allocations);
            var table = Allocate(new PduStructs.UniqueResponseTable
            {
                ItemType = 0x1700, NumEntries = 1, Entries = entry,
            }, allocations);

            var nativeDestroyed = false;
            using var api = CreateApi(
                getUnique: (uint _, uint _, out IntPtr item) => { item = table; return 0; },
                destroy: item =>
                {
                    Assert.Equal(table, item);
                    FreeAllocations(allocations);
                    nativeDestroyed = true;
                    return 0;
                },
                setUnique: (uint module, uint link, ref PduStructs.UniqueResponseTable setting) =>
                {
                    Assert.Equal(FakePduApi.HMod, module);
                    Assert.Equal(FakePduApi.CllHandle, link);
                    Assert.Equal(0x1700u, setting.ItemType);
                    Assert.Equal(1u, setting.NumEntries);
                    var configured = Marshal.PtrToStructure<PduStructs.UniqueResponseEntry>(setting.Entries);
                    Assert.Equal(1u, configured.UniqueRespIdentifier);
                    Assert.Equal(2u, configured.NumParamItems);
                    var request = Marshal.PtrToStructure<PduStructs.ParamItem>(configured.Parameters);
                    var response = Marshal.PtrToStructure<PduStructs.ParamItem>(configured.Parameters + 24);
                    Assert.Equal((0x1200u, 61u, 0x105u, 6u, 0x7E0),
                        (request.ItemType, request.ComParamId, request.ComParamDataType, request.ComParamClass,
                            Marshal.ReadInt32(request.ComParamData)));
                    Assert.Equal((64u, 0x7E8), (response.ComParamId, Marshal.ReadInt32(response.ComParamData)));
                    return 0x63;
                });

            var template = api.GetUniqueResponseTemplate(FakePduApi.HMod, FakePduApi.CllHandle);
            Assert.True(template.Success);
            Assert.True(nativeDestroyed);
            Assert.Equal(new PduUniqueParameter(61, 0x7E0), Assert.Single(template.Value!));
            Assert.Equal(0x63u, api.SetUniqueResponse(FakePduApi.HMod, FakePduApi.CllHandle, 1,
                [template.Value![0], new(64, 0x7E8)]));
        }
        finally
        {
            FreeAllocations(allocations);
        }
    }

    [Fact]
    public void StartAndRead_PreservesUridForBothAcceptancePatternsAndDecodedResult()
    {
        var allocations = new List<IntPtr>();
        try
        {
            var payload = Allocate(0x00410C62, allocations);
            var result = Allocate(new PduStructs.ResultData
            {
                UniqueRespIdentifier = 17, NumDataBytes = 3, DataBytes = payload,
            }, allocations);
            var item = Allocate(new PduStructs.EventItem
            {
                ItemType = 0x1300, HCop = 42, Data = result,
            }, allocations);
            using var api = CreateApi(
                start: (uint _, uint _, uint primitive, uint size, IntPtr _, ref PduStructs.ComPrimitiveControlData control,
                    IntPtr _, out uint handle) =>
                {
                    Assert.Equal(0x8004u, primitive);
                    Assert.Equal(3u, size);
                    Assert.Equal(0u, control.TempParamUpdate);
                    Assert.Equal(2u, control.NumPossibleExpectedResponses);
                    var shape = Marshal.SizeOf<PduStructs.ExpectedResponseData>();
                    for (var index = 0; index < 2; index++)
                    {
                        var pattern = Marshal.PtrToStructure<PduStructs.ExpectedResponseData>(
                            control.ExpectedResponseArray + index * shape);
                        Assert.Equal((uint)index, pattern.ResponseType);
                        Assert.Equal(index == 0 ? 0x62 : 0x7F, Marshal.ReadByte(pattern.PatternData));
                        Assert.Equal(1u, pattern.NumUniqueRespIds);
                        Assert.Equal(17, Marshal.ReadInt32(pattern.UniqueRespIds));
                    }
                    handle = 42;
                    return 0;
                },
                getEvent: (uint _, uint _, out IntPtr output) => { output = item; return 0; },
                destroy: pointer => { Assert.Equal(item, pointer); FreeAllocations(allocations); return 0; });

            Assert.Equal(0u, api.StartSendReceive(1, 2, [0x22, 0xF1, 0x90], 17, out var cop));
            Assert.Equal(42u, cop);
            Assert.Equal(0u, api.GetEventItem(1, 2, out var response));
            Assert.Equal(42u, response.HCop);
            Assert.Equal(17u, response.UniqueResponseIdentifier);
            Assert.Equal(new byte[] { 0x62, 0x0C, 0x41 }, response.Data);
            Assert.Empty(allocations);
        }
        finally
        {
            FreeAllocations(allocations);
        }
    }

    private static IntPtr Allocate<T>(T value, List<IntPtr> allocations) where T : struct
    {
        var pointer = Marshal.AllocHGlobal(Marshal.SizeOf<T>());
        allocations.Add(pointer);
        Marshal.StructureToPtr(value, pointer, false);
        return pointer;
    }

    private static void FreeAllocations(List<IntPtr> allocations)
    {
        foreach (var pointer in allocations)
        {
            Marshal.FreeHGlobal(pointer);
        }
        allocations.Clear();
    }

    private static PduApi CreateApi(
        PduApi.CreateComLogicalLinkDelegate? create = null,
        PduApi.GetUniqueResponsesDelegate? getUnique = null,
        PduApi.SetUniqueResponsesDelegate? setUnique = null,
        PduApi.StartComPrimitiveDelegate? start = null,
        PduApi.GetEventItemDelegate? getEvent = null,
        PduApi.DestroyItemDelegate? destroy = null,
        PduApi.GetResourceIdsDelegate? getResources = null)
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
            destroyItem: destroy ?? ((IntPtr _) => throw new InvalidOperationException()),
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
            createComLogicalLink: create ?? ((uint _, IntPtr _, uint _, IntPtr _, out uint _, IntPtr _) =>
                throw new InvalidOperationException()),
            getUniqueResponses: getUnique ?? ((uint _, uint _, out IntPtr _) => throw new InvalidOperationException()),
            setUniqueResponses: setUnique ?? ((uint _, uint _, ref PduStructs.UniqueResponseTable _) =>
                throw new InvalidOperationException()),
            connect: (uint _, uint _) => PduConstants.StatusNoError,
            disconnect: (uint _, uint _) => PduConstants.StatusNoError,
            destroyComLogicalLink: (uint _, uint _) => PduConstants.StatusNoError,
            startComPrimitive: start ?? ((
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
            }),
            getEventItem: getEvent ?? ((uint _, uint _, out IntPtr _) => throw new InvalidOperationException()),
            cancelComPrimitive: (uint _, uint _, uint _) => PduConstants.StatusNoError,
            getResourceIds: getResources);
    }
}
