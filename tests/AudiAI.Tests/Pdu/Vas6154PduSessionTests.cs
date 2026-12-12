using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using AudiAI.Communication.Pdu;
using AudiAI.Communication.Sessions;
using AudiAI.Core.ObdII;
using Xunit;

namespace AudiAI.Tests.Pdu;

/// <summary>
/// Tests for the read-only VAS 6154 D-PDU API session. A fake <see cref="IPduApi"/> replaces
/// the vendor DLL, so the tests verify the call flow, the read-only refusals and the cleanup
/// order without native code or vehicle traffic.
/// </summary>
public sealed class Vas6154PduSessionTests
{
    [Fact]
    public async Task OpenAsync_SelectsVasModule_AndConfiguresIsoTpComParams()
    {
        var api = new FakePduApi();
        await using var session = new Vas6154PduSession(api);

        var result = await session.OpenAsync();

        Assert.True(result.Success);
        Assert.True(session.IsOpen);
        Assert.Equal(
            new[]
            {
                "Construct",
                "GetModules",
                $"ModuleConnect:0x{FakePduApi.HMod:X8}",
                "GetStatus",
                "GetObjectId:ISO_11898_2_DWCAN",
                "GetObjectId:ISO_15765_3_on_ISO_15765_2",
                "GetObjectId:HI",
                "GetObjectId:LOW",
                "GetObjectId:CP_CanPhysReqId",
                "GetObjectId:CP_CanRespUSDTId",
                "CreateComLogicalLink:bus=0x101 proto=0x102",
                "SetComParam:0x0105=0x07E0",
                "SetComParam:0x0106=0x07E8",
                "Connect",
            },
            api.Calls);

        Assert.Equal(
            new[] { new PduPin(6, 0x0103), new PduPin(14, 0x0104) },
            api.CreatedPins);
        Assert.Equal(
            new[] { (0x7E0, 0x7E8) },
            api.RequestedCanIds);
    }

    [Fact]
    public async Task OpenAsync_WithoutVasModule_Fails_AndReleasesNativeState()
    {
        var api = new FakePduApi();
        api.Modules.Clear();
        await using var session = new Vas6154PduSession(api);

        var result = await session.OpenAsync();

        Assert.False(result.Success);
        Assert.False(session.IsOpen);
        Assert.Contains("Ingen VAS 6154", result.Message, StringComparison.Ordinal);
        Assert.Contains("Destruct", api.Calls);
    }

    [Fact]
    public async Task OpenAsync_SkipsNonVasModules_AndConnectsTheVasCable()
    {
        var api = new FakePduApi();
        api.Modules.Insert(
            0,
            new PduModuleInfo(0x000C, 0xDEAD_BEEF, "DENSO CORPORATION", string.Empty, PduConstants.ModuleStatusAvailable));
        await using var session = new Vas6154PduSession(api);

        var result = await session.OpenAsync();

        Assert.True(result.Success);
        Assert.Contains($"ModuleConnect:0x{FakePduApi.HMod:X8}", api.Calls);
        Assert.DoesNotContain($"ModuleConnect:0x{0xDEAD_BEEF:X8}", api.Calls);
    }

    [Fact]
    public async Task OpenAsync_WhenVasModuleIsNotAvailable_FailsHonestly()
    {
        var api = new FakePduApi();
        api.Modules[0] = api.Modules[0] with { Status = PduConstants.ModuleStatusNotAvailable };
        await using var session = new Vas6154PduSession(api);

        var result = await session.OpenAsync();

        Assert.False(result.Success);
        Assert.Contains("inte tillgänglig", result.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Connect", api.Calls);
    }

    [Fact]
    public async Task OpenAsync_LogsEveryPduCallInHex()
    {
        var api = new FakePduApi();
        var trace = new List<string>();
        await using var session = new Vas6154PduSession(api, trace.Add);

        var result = await session.OpenAsync();

        Assert.True(result.Success);
        Assert.Contains("PDUConstruct=0x00000000", trace);
        Assert.Contains("PDUGetModuleIds=0x00000000 moduler=1", trace);
        Assert.Contains("PDUModuleConnect=0x00000000", trace);
        Assert.Contains("PDUGetStatus=0x00000000 status=0x00008060", string.Join('\n', trace));
        Assert.Contains("PDUGetObjectId('CP_CanPhysReqId')=0x00000000 id=0x00000105", trace);
        Assert.Contains("PDUCreateComLogicalLink=0x00000000", trace);
        Assert.Contains("PDUConnect=0x00000000", trace);
        Assert.DoesNotContain("PDUGetLastError", string.Join('\n', trace));
    }

    [Fact]
    public async Task OpenAsync_WhenCllFails_ReportsPduAndLastErrorCodes()
    {
        var api = new FakePduApi
        {
            CreateCllResult = 0x00000050,
            LastErrorCode = 0x0000000A,
            LastErrorExtraInfo = 0x0000001F,
        };
        var trace = new List<string>();
        await using var session = new Vas6154PduSession(api, trace.Add);

        var result = await session.OpenAsync();

        Assert.False(result.Success);
        Assert.False(session.IsOpen);
        Assert.Contains("0x00000050", result.Message, StringComparison.Ordinal);
        Assert.Contains("PDUGetLastError", result.Message, StringComparison.Ordinal);
        Assert.Contains("0x0000000A", result.Message, StringComparison.Ordinal);
        Assert.Contains("0x0000001F", result.Message, StringComparison.Ordinal);
        Assert.Contains("PDUCreateComLogicalLink=0x00000050", trace);
        Assert.Contains("PDUGetLastError=0x00000000 fel=0x0000000A extra=0x0000001F", trace);
        Assert.Contains("ModuleDisconnect", api.Calls);
        Assert.Contains("Destruct", api.Calls);
        Assert.DoesNotContain("Connect", api.Calls);
    }

    [Fact]
    public async Task OpenAsync_WhenModuleIsNotReady_FailsBeforeCreatingCll()
    {
        var api = new FakePduApi { StatusAfterConnect = PduConstants.ModuleStatusNotReady };
        await using var session = new Vas6154PduSession(api);

        var result = await session.OpenAsync();

        Assert.False(result.Success);
        Assert.Contains("inte redo", result.Message, StringComparison.Ordinal);
        Assert.Contains("0x00008061", result.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("CreateComLogicalLink", api.Calls);
        Assert.DoesNotContain("Connect", api.Calls);
    }

    [Fact]
    public async Task OpenAsync_WhenSetComParamReturnsNotSupported_ContinuesSuccessfully()
    {
        var api = new FakePduApi { SetComParamReturnsNotSupported = true };
        var trace = new List<string>();
        await using var session = new Vas6154PduSession(api, trace.Add);

        var result = await session.OpenAsync();

        Assert.True(result.Success);
        Assert.True(session.IsOpen);
        Assert.Contains("PDUSetComParam(CP_CanPhysReqId)=0x00000063 value=0x7E0", trace);
        Assert.Contains("PDUSetComParam(CP_CanRespUSDTId)=0x00000063 value=0x7E8", trace);
        Assert.Contains("PDUConnect=0x00000000", trace);
    }

    [Fact]
    public async Task SendObdRequestAsync_SendsModeAndPid_AndParsesPositiveResponse()
    {
        var api = new FakePduApi();
        await using var session = new Vas6154PduSession(api);
        await session.OpenAsync();
        api.NextResponse = [0x41, 0x0C, 0x1A, 0xF8];

        var result = await session.SendObdRequestAsync(new ObdIIRequest(0x01, 0x0C));

        Assert.True(result.Success);
        Assert.NotNull(result.Response);
        Assert.Equal((byte)0x41, result.Response.Mode);
        Assert.Equal(new byte[] { 0x1A, 0xF8 }, result.Response.Data);
        Assert.Equal(new byte[] { 0x01, 0x0C }, api.Sent[0]);
        Assert.False(api.UsedWorkingBuffers[0]);
    }

    [Fact]
    public async Task SendObdRequestAsync_WriteMode_IsRefusedWithoutTraffic()
    {
        var api = new FakePduApi();
        await using var session = new Vas6154PduSession(api);
        await session.OpenAsync();

        var result = await session.SendObdRequestAsync(new ObdIIRequest(0x04, 0x00));

        Assert.False(result.Success);
        Assert.Empty(api.Sent);
        Assert.DoesNotContain("StartSendReceive", api.Calls);
    }

    [Fact]
    public async Task SendUdsRequestAsync_NegativeResponse_ReturnsNegativeResult()
    {
        var api = new FakePduApi();
        await using var session = new Vas6154PduSession(api);
        await session.OpenAsync();
        api.NextResponse = [0x7F, 0x22, 0x31];

        var result = await session.SendUdsRequestAsync(0x7E0, [0x22, 0xF1, 0x90]);

        Assert.False(result.Success);
        Assert.Equal(new byte[] { 0x7F, 0x22, 0x31 }, result.Data);
        Assert.Contains("NRC 0x31", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SendUdsRequestAsync_WriteService_IsRefusedWithoutTraffic()
    {
        var api = new FakePduApi();
        await using var session = new Vas6154PduSession(api);
        await session.OpenAsync();

        var result = await session.SendUdsRequestAsync(0x7E0, [0x2E, 0xF1, 0x90, 0x00]);

        Assert.False(result.Success);
        Assert.Empty(api.Sent);
        Assert.DoesNotContain("StartSendReceive", api.Calls);
    }

    [Fact]
    public async Task SendUdsRequestAsync_UsesRequestedCanIdAsTemporaryParam()
    {
        var api = new FakePduApi();
        await using var session = new Vas6154PduSession(api);
        await session.OpenAsync();
        api.NextResponse = [0x62, 0xF1, 0x90];

        var result = await session.SendUdsRequestAsync(0x7E1, [0x22, 0xF1, 0x90]);

        Assert.True(result.Success);
        Assert.Equal((0x7E1, 0x7E9), api.RequestedCanIds[^1]);
        Assert.True(api.UsedWorkingBuffers[^1]);
    }

    [Fact]
    public async Task SendUdsRequestAsync_NoResponse_TimesOut_AndCancelsComPrimitive()
    {
        var api = new FakePduApi();
        await using var session = new Vas6154PduSession(api);
        await session.OpenAsync();
        api.EmitTimeout = true;

        var stopwatch = Stopwatch.StartNew();
        var result = await session.SendUdsRequestAsync(
            0x7E0,
            [0x22, 0xF1, 0x90],
            timeout: TimeSpan.FromMilliseconds(40));
        stopwatch.Stop();

        Assert.False(result.Success);
        Assert.Contains("Tidsgräns", result.Message, StringComparison.Ordinal);
        Assert.Contains(FakePduApi.CopHandle, api.Cancelled);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task SendUdsRequestAsync_ClosedSession_FailsWithoutTraffic()
    {
        var api = new FakePduApi();
        await using var session = new Vas6154PduSession(api);

        var result = await session.SendUdsRequestAsync(0x7E0, [0x22, 0xF1, 0x90]);

        Assert.False(result.Success);
        Assert.Equal("Ingen öppen session.", result.Message);
        Assert.Empty(api.Sent);
    }

    [Fact]
    public async Task CloseAsync_ReleasesNativeStateInReverseOrder()
    {
        var api = new FakePduApi();
        var session = new Vas6154PduSession(api);
        await session.OpenAsync();

        await session.CloseAsync();

        Assert.False(session.IsOpen);
        Assert.Equal(
            new[] { "Disconnect", "DestroyComLogicalLink", "ModuleDisconnect", "Destruct" },
            api.Calls.TakeLast(4));

        await session.DisposeAsync();
        Assert.True(api.IsDisposed);
    }

    [Fact]
    public async Task ReadBatteryMillivolts_IsAlwaysNull()
    {
        var api = new FakePduApi();
        await using var session = new Vas6154PduSession(api);

        Assert.Null(await session.ReadBatteryMillivoltsAsync());
    }
}
