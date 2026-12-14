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
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConfiguredReadServices_AllowOnlyTheSelectedServiceFamily(bool obd)
    {
        var api = new FakePduApi
        {
            NextResponse = obd ? [0x41, 0x00, 0x80, 0, 0, 0] : [0x62, 0xF1, 0x90, 0x41],
        };
        await using var session = new Vas6154PduSession(api, services: obd ? PduIsoTpServices.Obd : PduIsoTpServices.Uds);
        Assert.True((await session.OpenAsync()).Success);

        var obdResult = await session.SendObdRequestAsync(new ObdIIRequest(0x01, 0x00));
        var udsResult = await session.SendUdsRequestAsync(0x7E0, [0x22, 0xF1, 0x90]);

        Assert.Equal(obd, obdResult.Success);
        Assert.Equal(!obd, udsResult.Success);
        Assert.Equal(!obd, session.UdsReadRoute is not null);
        Assert.Single(api.Sent);
    }

    [Theory]
    [InlineData(0, "Ingen D-PDU-resurs")]
    [InlineData(2, "Tvetydigt D-PDU-resursval")]
    public async Task OpenAsync_RejectsMissingOrAmbiguousResource(int count, string message)
    {
        var api = new FakePduApi
        {
            Resources = AudiAI.Core.Abstractions.OperationResult<IReadOnlyList<uint>>.Ok(
                count == 0 ? [] : [0x4001, 0x4002]),
        };
        await using var session = new Vas6154PduSession(api);

        var result = await session.OpenAsync();

        Assert.False(result.Success);
        Assert.Contains(message, result.Message, StringComparison.Ordinal);
        Assert.Equal(0u, api.CreatedResourceId);
        Assert.Empty(api.Sent);
        Assert.Equal(new[] { "ModuleDisconnect", "Destruct" }, api.Calls.TakeLast(2));
    }

    [Fact]
    public async Task OpenAsync_DiscoveryFailurePreservesNativeError()
    {
        var api = new FakePduApi
        {
            Resources = AudiAI.Core.Abstractions.OperationResult<IReadOnlyList<uint>>.Failed(
                "PDUGetResourceIds misslyckades (0x00000050)."),
            LastErrorCode = 0x103,
            LastErrorExtraInfo = 0x133,
        };
        await using var session = new Vas6154PduSession(api);

        var result = await session.OpenAsync();

        Assert.False(result.Success);
        Assert.Contains("0x00000050", result.Message, StringComparison.Ordinal);
        Assert.Contains("0x00000133", result.Message, StringComparison.Ordinal);
        Assert.Equal(0u, api.CreatedResourceId);
    }

    [Theory]
    [InlineData(0x03, "4300", 0, false)]
    [InlineData(0x07, "47010300", 1, true)]
    [InlineData(0x03, "430203000123", 2, true)]
    public async Task SendObdRequestAsync_DtcReadUsesNoPidAndValidatesCount(byte mode, string hex, byte count, bool pidLess)
    {
        var body = Convert.FromHexString(hex);
        var api = new FakePduApi { NextResponse = body };
        await using var session = new Vas6154PduSession(api, physicalAddress: (0x712, 0x756));
        Assert.True((await session.OpenAsync()).Success);

        var response = await session.SendObdRequestAsync(pidLess ? new ObdIIRequest(mode) : new ObdIIRequest(mode, 0));

        Assert.True(response.Success, response.Message);
        var decoded = Assert.IsType<ObdIIResponse>(response.Response);
        Assert.Equal((byte)(mode | 0x40), decoded.Mode);
        Assert.Equal(count, decoded.DtcCount);
        Assert.Equal(body[2..], decoded.Data);
        Assert.Equal(new byte[] { mode }, Assert.Single(api.Sent));
        Assert.Equal((0x712, 0x756), Assert.Single(api.RequestedCanIds));
        Assert.Equal(1u, Assert.Single(api.ExpectedResponseIds));
        Assert.True(session.HasVerifiedEcuResponse);
    }

    [Theory]
    [InlineData("43", 1u, DiagnosticReadFailure.InvalidResponse)]
    [InlineData("430103", 1u, DiagnosticReadFailure.InvalidResponse)]
    [InlineData("43000300", 1u, DiagnosticReadFailure.InvalidResponse)]
    [InlineData("4700", 1u, DiagnosticReadFailure.InvalidResponse)]
    [InlineData("4300", 2u, DiagnosticReadFailure.InvalidResponse)]
    [InlineData("7F0311", 1u, DiagnosticReadFailure.Unsupported)]
    [InlineData("7F0322", 1u, DiagnosticReadFailure.NegativeResponse)]
    [InlineData(null, 1u, DiagnosticReadFailure.NoResponse)]
    public async Task SendObdRequestAsync_DtcReadDistinguishesFailedResponses(
        string? hex, uint urid, DiagnosticReadFailure failure)
    {
        var api = new FakePduApi
        {
            NextResponse = hex is null ? null : Convert.FromHexString(hex),
            ResponseIdentifierOverride = urid,
        };
        await using var session = new Vas6154PduSession(api);
        Assert.True((await session.OpenAsync()).Success);

        var result = await session.SendObdRequestAsync(new ObdIIRequest(0x03));

        Assert.False(result.Success);
        Assert.Null(result.Response);
        Assert.Equal(failure, result.Failure);
        Assert.Equal(failure is DiagnosticReadFailure.Unsupported or DiagnosticReadFailure.NegativeResponse,
            session.HasVerifiedEcuResponse);
    }

    [Theory]
    [InlineData(0x03, 1, "")]
    [InlineData(0x07, 0, "01")]
    [InlineData(0x04, 0, "")]
    public async Task SendObdRequestAsync_DtcPolicyBlocksWritingAndMalformedReads(byte mode, byte pid, string data)
    {
        var api = new FakePduApi();
        await using var session = new Vas6154PduSession(api);
        Assert.True((await session.OpenAsync()).Success);

        Assert.False((await session.SendObdRequestAsync(new ObdIIRequest(mode, pid, Convert.FromHexString(data)))).Success);
        Assert.Empty(api.Sent);
    }
    [Fact]
    public async Task SendUdsRequestAsync_UnconfirmedEcuIsRejectedBeforeSending()
    {
        var api = new FakePduApi();
        await using var session = new Vas6154PduSession(api);
        Assert.True((await session.OpenAsync()).Success);
        api.NextResponse = [0x62, 0xF1, 0x90, 0x41];

        var result = await session.SendUdsRequestAsync(0x7E1, [0x22, 0xF1, 0x90]);

        Assert.False(result.Success);
        Assert.Empty(api.Sent);
    }

    [Fact]
    public async Task SendObdRequestAsync_ResponseWithWrongPidIsRejected()
    {
        var api = new FakePduApi { NextResponse = [0x41, 0x0D, 0x20] };
        await using var session = new Vas6154PduSession(api);
        Assert.True((await session.OpenAsync()).Success);

        var result = await session.SendObdRequestAsync(new ObdIIRequest(0x01, 0x0C));

        Assert.False(result.Success);
        Assert.Single(api.Sent);
    }

    [Theory]
    [InlineData(0x01, 0x00, "4100800000")]
    [InlineData(0x01, 0x20, "41208000000000")]
    [InlineData(0x01, 0x01, "410180")]
    [InlineData(0x01, 0x0C, "410C1A")]
    [InlineData(0x01, 0x42, "414236")]
    [InlineData(0x02, 0x0C, "420C00")]
    public async Task SendObdRequestAsync_RejectsMalformedPositiveLength(int mode, int pid, string reply)
    {
        var api = new FakePduApi { NextResponse = Convert.FromHexString(reply) };
        await using var session = new Vas6154PduSession(api);
        Assert.True((await session.OpenAsync()).Success);

        var result = await session.SendObdRequestAsync(new ObdIIRequest((byte)mode, (byte)pid));

        Assert.False(result.Success);
        Assert.Null(result.Response);
        Assert.False(session.HasVerifiedEcuResponse);
    }

    [Theory]
    [InlineData(0x01, "FF")]
    [InlineData(0x09, "FF")]
    [InlineData(0x02, "0000")]
    public async Task SendObdRequestAsync_InvalidReadShapeDoesNotSend(int mode, string extraBytes)
    {
        var api = new FakePduApi();
        await using var session = new Vas6154PduSession(api);
        Assert.True((await session.OpenAsync()).Success);

        var result = await session.SendObdRequestAsync(new ObdIIRequest((byte)mode, 0, Convert.FromHexString(extraBytes)));

        Assert.False(result.Success);
        Assert.Empty(api.Sent);
    }

    [Fact]
    public async Task SendObdRequestAsync_UsesConfiguredPhysicalPairForSupportedPidRead()
    {
        var api = new FakePduApi { NextResponse = [0x41, 0x00, 0x80, 0x00, 0x00, 0x00] };
        // The nondefault pair is a synthetic API-double test vector.
        await using var session = new Vas6154PduSession(api, physicalAddress: (0x712, 0x756));
        Assert.True((await session.OpenAsync()).Success);

        var result = await session.SendObdRequestAsync(new ObdIIRequest(0x01, 0x00));

        Assert.True(result.Success);
        Assert.Equal(new byte[] { 0x01, 0x00 }, Assert.Single(api.Sent));
        Assert.Equal((0x712, 0x756), Assert.Single(api.RequestedCanIds));
        Assert.Equal(new byte[] { 0x80, 0x00, 0x00, 0x00 }, result.Response!.Data);
        Assert.True(session.HasVerifiedEcuResponse);
    }

    [Fact]
    public async Task OpenAsync_ConfiguresDefaultPhysicalUridBeforeConnect()
    {
        var api = new FakePduApi();
        await using var session = new Vas6154PduSession(api);

        var result = await session.OpenAsync();

        Assert.True(result.Success);
        Assert.True(session.IsOpen);
        Assert.False(session.HasVerifiedEcuResponse);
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
                "GetResourceIds",
                "GetObjectId:CP_CanPhysReqId",
                "GetObjectId:CP_CanRespUSDTId",
                "CreateComLogicalLink:bus=0x101 proto=0x102",
                "GetUniqueResponseTemplate",
                "SetUniqueResponse",
                "Connect",
            },
            api.Calls);

        Assert.Equal(
            new[] { new PduPin(6, 0x0103), new PduPin(14, 0x0104) },
            api.CreatedPins);
        Assert.Equal(FakePduApi.ResourceId, api.CreatedResourceId);
        var query = Assert.Single(api.ResourceQueries);
        Assert.Equal((FakePduApi.HMod, 0x0101u, 0x0102u), (query.Module, query.Bus, query.Protocol));
        Assert.Equal(api.CreatedPins, query.Pins);
        Assert.Equal(
            new[] { (0x7E0, 0x7E8) },
            api.RequestedCanIds);
        Assert.Contains(new PduUniqueParameter(0x0107, 5), api.ConfiguredParameters);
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
        Assert.Equal(PduConstants.HandleUndefined, api.LastErrorLink);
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
    public async Task OpenAsync_CancelledAfterModuleConnectReleasesModuleBeforeReconnect()
    {
        using var cts = new CancellationTokenSource();
        var api = new FakePduApi { OnModuleConnect = cts.Cancel };
        await using var session = new Vas6154PduSession(api);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => session.OpenAsync(cts.Token));

        Assert.False(session.IsOpen);
        Assert.DoesNotContain("GetStatus", api.Calls);
        Assert.Equal(new[] { "ModuleDisconnect", "Destruct" }, api.Calls.TakeLast(2));
        Assert.True((await session.OpenAsync()).Success);
        Assert.False(session.HasVerifiedEcuResponse);
    }

    [Fact]
    public async Task OpenAsync_WhenUridSetReturns63_ClosesBeforeConnectAndPreservesCode()
    {
        var api = new FakePduApi { SetUniqueResponseResult = 0x63 };
        var trace = new List<string>();
        await using var session = new Vas6154PduSession(api, trace.Add);

        var result = await session.OpenAsync();

        Assert.False(result.Success);
        Assert.False(session.IsOpen);
        Assert.Contains("PDUSetUniqueRespIdTable misslyckades (0x00000063)", result.Message, StringComparison.Ordinal);
        Assert.Equal(FakePduApi.CllHandle, api.LastErrorLink);
        Assert.DoesNotContain("Connect", api.Calls);
        Assert.Empty(api.Sent);
        Assert.Equal(new[] { "DestroyComLogicalLink", "ModuleDisconnect", "Destruct" }, api.Calls.TakeLast(3));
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
        Assert.Equal(1u, Assert.Single(api.ExpectedResponseIds));
        Assert.True(session.HasVerifiedEcuResponse);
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
    public async Task SendUdsRequestAsync_UsesExplicitPhysicalPairWithoutOffsetGuess()
    {
        var api = new FakePduApi { NextResponse = [0x62, 0xF1, 0x90, 0x41] };
        // Synthetic pair intentionally does not follow request + 8.
        await using var session = new Vas6154PduSession(api, physicalAddress: (0x712, 0x756));
        Assert.True((await session.OpenAsync()).Success);

        var result = await session.SendUdsRequestAsync(0x712, [0x22, 0xF1, 0x90]);

        Assert.True(result.Success);
        Assert.Equal((0x712, 0x756), Assert.Single(api.RequestedCanIds));
        Assert.Equal(1u, Assert.Single(api.ExpectedResponseIds));
        Assert.True(session.HasVerifiedEcuResponse);
    }

    [Theory]
    [InlineData(2u)]
    [InlineData(0xFFFFFFFEu)]
    public async Task SendUdsRequestAsync_RejectsWrongOrUndefinedResponseIdentifier(uint urid)
    {
        var api = new FakePduApi { NextResponse = [0x62, 0xF1, 0x90, 0x41], ResponseIdentifierOverride = urid };
        await using var session = new Vas6154PduSession(api);
        Assert.True((await session.OpenAsync()).Success);

        var result = await session.SendUdsRequestAsync(0x7E0, [0x22, 0xF1, 0x90]);

        Assert.False(result.Success);
        Assert.Contains("obekräftad ECU", result.Message, StringComparison.Ordinal);
        Assert.Contains(urid.ToString("X8"), result.Message, StringComparison.Ordinal);
        Assert.False(session.HasVerifiedEcuResponse);
    }

    [Fact]
    public async Task SendUdsRequestAsync_ResultFromAnotherPrimitiveCannotVerifyEcu()
    {
        var api = new FakePduApi();
        api.Events.Enqueue(new PduEvent(0x1300, FakePduApi.CopHandle + 1, 0, 0, 0,
            [0x62, 0xF1, 0x90, 0x41], 1));
        await using var session = new Vas6154PduSession(api);
        Assert.True((await session.OpenAsync()).Success);

        var result = await session.SendUdsRequestAsync(0x7E0, [0x22, 0xF1, 0x90]);

        Assert.False(result.Success);
        Assert.False(session.HasVerifiedEcuResponse);
        Assert.Single(api.Sent);
    }

    [Fact]
    public async Task OpenAsync_TemplateWithoutResponseParameterFailsBeforeConnect()
    {
        var api = new FakePduApi();
        api.Template.RemoveAt(1);
        await using var session = new Vas6154PduSession(api);

        var result = await session.OpenAsync();

        Assert.False(result.Success);
        Assert.Contains("URID-mallen saknar", result.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("SetUniqueResponse", api.Calls);
        Assert.DoesNotContain("Connect", api.Calls);
        Assert.Equal(new[] { "DestroyComLogicalLink", "ModuleDisconnect", "Destruct" }, api.Calls.TakeLast(3));
    }

    [Theory]
    [InlineData(0x19, 0x31)]
    [InlineData(0x22, 0x78)]
    public async Task SendUdsRequestAsync_RejectsUnrelatedNegativeOrUnfinishedPendingResponse(int service, int nrc)
    {
        var api = new FakePduApi { NextResponse = [0x7F, (byte)service, (byte)nrc] };
        await using var session = new Vas6154PduSession(api);
        Assert.True((await session.OpenAsync()).Success);

        var result = await session.SendUdsRequestAsync(0x7E0, [0x22, 0xF1, 0x90]);

        Assert.False(result.Success);
        Assert.Empty(result.Data);
        Assert.False(session.HasVerifiedEcuResponse);
    }

    [Fact]
    public async Task SendUdsRequestAsync_NativePollingErrorIsReportedAndFailedCancelClosesLink()
    {
        var api = new FakePduApi { EmitTimeout = true, EmptyEventResult = 0x11, CancelResult = 0x60 };
        var trace = new List<string>();
        await using var session = new Vas6154PduSession(api, trace.Add);
        Assert.True((await session.OpenAsync()).Success);

        var result = await session.SendUdsRequestAsync(0x7E0, [0x22, 0xF1, 0x90]);

        Assert.False(result.Success);
        Assert.Contains("PDUGetEventItem misslyckades (0x00000011)", result.Message, StringComparison.Ordinal);
        Assert.Contains("PDUCancelComPrimitive=0x00000060", trace);
        Assert.False(session.IsOpen);
        Assert.Equal(new[] { "CancelComPrimitive", "Disconnect", "DestroyComLogicalLink", "ModuleDisconnect", "Destruct" },
            api.Calls.TakeLast(5));
    }

    [Theory]
    [InlineData(0x2001u, 0x103u, 0x133u, 0x8012u)]
    [InlineData(0xFFFFFFFFu, 0x104u, 0x131u, 0x8013u)]
    public async Task SendObdRequestAsync_NativeErrorFollowedByTerminalStatusPreservesErrorWithoutCancel(
        uint errorCop, uint errorCode, uint extra, uint terminalStatus)
    {
        var api = new FakePduApi { EmitTimeout = true, CancelResult = 0x60 };
        api.Events.Enqueue(new(0x1302, errorCop, 0, errorCode, extra, []));
        api.Events.Enqueue(new(0x1300, FakePduApi.CopHandle, 0, 0, 0, [0x41, 0x00, 0x80, 0, 0, 0], 1));
        api.Events.Enqueue(new(0x1301, FakePduApi.CopHandle, terminalStatus, 0, 0, []));
        await using var session = new Vas6154PduSession(api);
        Assert.True((await session.OpenAsync()).Success);

        var result = await session.SendObdRequestAsync(new ObdIIRequest(0x01, 0x00));

        Assert.False(result.Success);
        Assert.Contains($"0x{errorCode:X8}, extra 0x{extra:X8}", result.Message, StringComparison.Ordinal);
        Assert.Empty(api.Cancelled);
        Assert.Empty(api.Events);
        Assert.False(session.HasVerifiedEcuResponse);
    }

    [Fact]
    public async Task SendObdRequestAsync_NativeErrorWithoutTerminalStatusTimesOutAndCancels()
    {
        var api = new FakePduApi { EmitTimeout = true };
        api.Events.Enqueue(new(0x1302, FakePduApi.CopHandle, 0, 0x103, 0x133, []));
        await using var session = new Vas6154PduSession(api);
        Assert.True((await session.OpenAsync()).Success);

        var result = await session.SendObdRequestAsync(new ObdIIRequest(0x01, 0x00), TimeSpan.FromMilliseconds(150));

        Assert.False(result.Success);
        Assert.Contains("Tidsgräns", result.Message, StringComparison.Ordinal);
        Assert.Contains("0x00000103, extra 0x00000133", result.Message, StringComparison.Ordinal);
        Assert.Equal(FakePduApi.CopHandle, Assert.Single(api.Cancelled));
    }

    [Fact]
    public async Task SendUdsRequestAsync_CancellationDuringTerminalEventDoesNotCancelFinishedPrimitive()
    {
        using var cts = new CancellationTokenSource();
        var api = new FakePduApi { NextResponse = [0x62, 0xF1, 0x90, 0x41] };
        api.OnEventRead = item =>
        {
            if (item.Status == 0x8012)
            {
                cts.Cancel();
            }
        };
        await using var session = new Vas6154PduSession(api);
        Assert.True((await session.OpenAsync()).Success);

        var result = await session.SendUdsRequestAsync(0x7E0, [0x22, 0xF1, 0x90], cancellationToken: cts.Token);

        Assert.False(result.Success);
        Assert.Contains("avbröts", result.Message, StringComparison.Ordinal);
        Assert.Empty(api.Cancelled);
        Assert.False(session.HasVerifiedEcuResponse);
    }

    [Fact]
    public async Task SendUdsRequestAsync_TimeoutWhileWaitingForSessionDoesNotStartAnotherPrimitive()
    {
        using var cts = new CancellationTokenSource();
        var api = new FakePduApi { EmitTimeout = true };
        await using var session = new Vas6154PduSession(api);
        Assert.True((await session.OpenAsync()).Success);
        var first = session.SendUdsRequestAsync(0x7E0, [0x22, 0xF1, 0x90], cancellationToken: cts.Token);

        var second = await session.SendUdsRequestAsync(0x7E0, [0x22, 0xF1, 0x90], TimeSpan.FromMilliseconds(25));
        cts.Cancel();
        await first;

        Assert.False(second.Success);
        Assert.Contains("före sändning", second.Message, StringComparison.Ordinal);
        Assert.Single(api.Sent);
        Assert.Equal(FakePduApi.CopHandle, Assert.Single(api.Cancelled));
    }

    [Fact]
    public async Task SendUdsRequestAsync_CancellationAfterStartCancelsTheStartedPrimitive()
    {
        using var cts = new CancellationTokenSource();
        var api = new FakePduApi { EmitTimeout = true, OnStartSendReceive = cts.Cancel };
        await using var session = new Vas6154PduSession(api);
        Assert.True((await session.OpenAsync()).Success);

        var result = await session.SendUdsRequestAsync(0x7E0, [0x22, 0xF1, 0x90], cancellationToken: cts.Token);

        Assert.False(result.Success);
        Assert.Contains("avbröts", result.Message, StringComparison.Ordinal);
        Assert.Equal(FakePduApi.CopHandle, Assert.Single(api.Cancelled));
        Assert.False(session.HasVerifiedEcuResponse);
        Assert.False(session.IsOpen);
    }

    [Theory]
    [InlineData(0u, 0x8013u)]
    [InlineData(0x60u, 0x8012u)]
    public async Task SendObdRequestAsync_ReusesLinkOnlyAfterMatchingTerminalEvent(uint cancelStatus, uint terminalStatus)
    {
        using var cts = new CancellationTokenSource();
        var api = new FakePduApi
        {
            EmitTimeout = true,
            CancelResult = cancelStatus,
            OnStartSendReceive = cts.Cancel,
        };
        api.OnCancel = cop =>
        {
            api.Events.Enqueue(new(0x1301, cop + 1, 0x8013, 0, 0, []));
            api.Events.Enqueue(new(0x1300, cop, 0, 0, 0, [0x43, 0], 1));
            api.Events.Enqueue(new(0x1301, cop, terminalStatus, 0, 0, []));
        };
        await using var session = new Vas6154PduSession(api);
        Assert.True((await session.OpenAsync()).Success);

        var cancelled = await session.SendObdRequestAsync(new ObdIIRequest(0x03), cancellationToken: cts.Token);

        Assert.Equal(DiagnosticReadFailure.Cancelled, cancelled.Failure);
        Assert.False(session.HasVerifiedEcuResponse);
        Assert.True(session.IsOpen);
        Assert.Empty(api.Events);
        Assert.Equal(FakePduApi.CopHandle, Assert.Single(api.Cancelled));

        api.NextResponse = [0x43, 0x01, 0x03, 0x00];
        api.EmitTimeout = false;
        api.OnStartSendReceive = null;
        var next = await session.SendObdRequestAsync(new ObdIIRequest(0x03));

        Assert.True(next.Success, next.Message);
        Assert.Equal(new byte[] { 0x03, 0x00 }, next.Response!.Data);
        Assert.Single(api.Calls, call => call == "Connect");
        Assert.DoesNotContain("Disconnect", api.Calls);
    }

    [Fact]
    public async Task SendObdRequestAsync_CancelSuccessWithoutMatchingTerminalEventRetiresLink()
    {
        var api = new FakePduApi { EmitTimeout = true };
        api.OnCancel = cop =>
        {
            api.Events.Enqueue(new(0x1301, cop + 1, 0x8013, 0, 0, []));
            api.Events.Enqueue(new(0x1300, cop, 0, 0, 0, [0x43, 0], 1));
        };
        await using var session = new Vas6154PduSession(api);
        Assert.True((await session.OpenAsync()).Success);

        var result = await session.SendObdRequestAsync(new ObdIIRequest(0x03), TimeSpan.FromMilliseconds(35));

        Assert.Equal(DiagnosticReadFailure.Timeout, result.Failure);
        Assert.False(session.IsOpen);
        Assert.False(session.HasVerifiedEcuResponse);
        Assert.Equal(new[] { "Disconnect", "DestroyComLogicalLink", "ModuleDisconnect", "Destruct" },
            api.Calls.TakeLast(4));
        Assert.False((await session.SendObdRequestAsync(new ObdIIRequest(0x03))).Success);
        Assert.Single(api.Sent);
    }

    [Fact]
    public async Task OpenAsync_AfterFailedTeardownRequiresFreshSessionAndPreservesError()
    {
        var api = new FakePduApi { EmitTimeout = true, CancelResult = 0x71, DisconnectResult = 0x50 };
        await using var session = new Vas6154PduSession(api);
        Assert.True((await session.OpenAsync()).Success);
        var result = await session.SendObdRequestAsync(new ObdIIRequest(0x03), TimeSpan.FromMilliseconds(35));

        Assert.Equal(DiagnosticReadFailure.Timeout, result.Failure);
        Assert.False(session.IsOpen);
        var closed = await session.CloseAsync();
        Assert.False(closed.Success);
        Assert.Contains("0x00000050", closed.Message, StringComparison.Ordinal);
        Assert.False((await session.OpenAsync()).Success);
        Assert.Single(api.Calls, call => call == "Construct");
        Assert.Contains("Destruct", api.Calls);
    }

    [Fact]
    public async Task SendObdRequestAsync_StartExceptionRetiresLinkWithUnknownPrimitiveState()
    {
        var api = new FakePduApi { OnStartSendReceive = () => throw new InvalidOperationException("test native start") };
        await using var session = new Vas6154PduSession(api);
        Assert.True((await session.OpenAsync()).Success);

        var result = await session.SendObdRequestAsync(new ObdIIRequest(0x03));

        Assert.Equal(DiagnosticReadFailure.TransportError, result.Failure);
        Assert.Contains("test native start", result.Message, StringComparison.Ordinal);
        Assert.False(session.IsOpen);
        Assert.Empty(api.Cancelled);
        Assert.Contains("Destruct", api.Calls);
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
    public async Task CloseAsync_DisconnectErrorStillDestroysLinkModuleAndApi()
    {
        var api = new FakePduApi { DisconnectResult = 0x11 };
        await using var session = new Vas6154PduSession(api);
        Assert.True((await session.OpenAsync()).Success);

        var result = await session.CloseAsync();

        Assert.False(result.Success);
        Assert.Contains("PDUDisconnect misslyckades (0x00000011)", result.Message, StringComparison.Ordinal);
        Assert.False(session.IsOpen);
        Assert.Equal(new[] { "Disconnect", "DestroyComLogicalLink", "ModuleDisconnect", "Destruct" },
            api.Calls.TakeLast(4));
    }

    [Fact]
    public async Task ReadBatteryMillivolts_IsAlwaysNull()
    {
        var api = new FakePduApi();
        await using var session = new Vas6154PduSession(api);

        Assert.Null(await session.ReadBatteryMillivoltsAsync());
    }
}
