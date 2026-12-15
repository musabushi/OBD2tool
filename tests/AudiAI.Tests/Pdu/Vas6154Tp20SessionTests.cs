using AudiAI.Communication.Pdu;
using AudiAI.Communication.Sessions;
using AudiAI.Core.Abstractions;
using AudiAI.Core.ObdII;
using Xunit;

namespace AudiAI.Tests.Pdu;

public sealed class Vas6154Tp20SessionTests
{
    private static PduEvent Reply(uint cop, uint urid, params byte[] data) =>
        new(PduConstants.ItemTypeResult, cop, 0, 0, 0, data, urid);

    private static PduEvent Terminal(uint cop, uint status = PduConstants.CoPStatusFinished) =>
        new(PduConstants.ItemTypeStatus, cop, status, 0, 0, []);

    [Fact]
    public async Task OpensChannelSeparatelyFromReadAndClosesInReverseOrder()
    {
        var api = VwTp20IdentificationTests.Profile();
        api.NextResponse = KwpIdentificationParserTests.QualifiedPayload();
        await using var session = new Vas6154Tp20Session(api);

        Assert.True((await session.OpenAsync()).Success);
        Assert.True(session.IsOpen);
        Assert.False(session.IsSimulated);
        Assert.Empty(api.Sent);
        Assert.False((await session.SendObdRequestAsync(new(0x04))).Success);
        Assert.False((await session.SendUdsRequestAsync(0x7E0, [0x22, 0xF1, 0x90])).Success);
        Assert.Empty(api.Sent);

        var result = await session.ReadIdentificationAsync();
        Assert.True(result.Success);
        Assert.Equal(PduConstants.Vas6154ModuleTypeId, Assert.Single(api.Modules).ModuleTypeId);
        Assert.Equal(FakePduApi.ResourceId, result.Evidence!.ResourceId);
        Assert.Equal(FakePduApi.CopHandle, result.Evidence.CopHandle);
        Assert.Equal(1u, result.Evidence.Urid);
        Assert.Equal((byte)1, result.Evidence.LogicalAddress);
        Assert.Equal(new byte[] { 0x1A, 0x9B }, Assert.Single(api.Sent));
        Assert.Equal(DiagnosticReadFailure.Unsupported, (await session.ReadIdentificationAsync()).Failure);
        Assert.Single(api.Sent);

        Assert.True((await session.CloseAsync()).Success);
        Assert.False(session.IsOpen);
        Assert.Equal(new[] { "Disconnect", "DestroyComLogicalLink", "ModuleDisconnect", "Destruct" },
            api.Calls.TakeLast(4));
        Assert.True((await session.CloseAsync()).Success);
        Assert.Equal(1, api.Calls.Count(call => call == "Destruct"));
    }

    [Fact]
    public async Task IgnoresLateEventsAndAcceptsPendingOnlyWithCorrelatedFinalReply()
    {
        var api = VwTp20IdentificationTests.Profile();
        api.OnStartSendReceive = () =>
        {
            api.Events.Enqueue(Reply(FakePduApi.CopHandle + 9, 1, 0x5A, 0x9B, 0x01));
            api.Events.Enqueue(Terminal(FakePduApi.CopHandle + 9));
            api.Events.Enqueue(Reply(FakePduApi.CopHandle, 1, 0x7F, 0x1A, 0x78));
            api.Events.Enqueue(Reply(FakePduApi.CopHandle, 1, KwpIdentificationParserTests.QualifiedPayload()));
        };
        await using var session = new Vas6154Tp20Session(api);
        Assert.True((await session.OpenAsync()).Success);
        var result = await session.ReadIdentificationAsync();
        Assert.True(result.Success);
        Assert.Single(api.Sent);
        Assert.Empty(api.Cancelled);
    }

    [Fact]
    public async Task WrongPrimitiveAloneIsNotAnIdentification()
    {
        var api = VwTp20IdentificationTests.Profile();
        api.OnStartSendReceive = () => api.Events.Enqueue(Reply(FakePduApi.CopHandle + 1, 1,
            KwpIdentificationParserTests.QualifiedPayload()));
        await using var session = new Vas6154Tp20Session(api);
        Assert.True((await session.OpenAsync()).Success);
        Assert.Equal(DiagnosticReadFailure.NoResponse, (await session.ReadIdentificationAsync()).Failure);
        Assert.False(session.IsOpen);
    }

    [Theory]
    [InlineData("5A9B41", 2, DiagnosticReadFailure.InvalidResponse)]
    [InlineData("5A9B41", 1, DiagnosticReadFailure.InvalidResponse)]
    [InlineData("619B41", 1, DiagnosticReadFailure.InvalidResponse)]
    [InlineData("5A9041", 1, DiagnosticReadFailure.InvalidResponse)]
    [InlineData("7F1A31", 1, DiagnosticReadFailure.NegativeResponse)]
    [InlineData("7F1A78", 1, DiagnosticReadFailure.NoResponse)]
    public async Task DistinguishesRejectedPayloads(string reply, int urid, DiagnosticReadFailure expected)
    {
        var api = VwTp20IdentificationTests.Profile();
        api.NextResponse = Convert.FromHexString(reply);
        api.ResponseIdentifierOverride = (uint)urid;
        await using var session = new Vas6154Tp20Session(api);
        Assert.True((await session.OpenAsync()).Success);
        var result = await session.ReadIdentificationAsync();

        Assert.Equal(expected, result.Failure);
        Assert.Null(result.Identification);
        Assert.Empty(api.Cancelled);
        if (expected == DiagnosticReadFailure.NegativeResponse)
        {
            Assert.Equal((byte)0x31, result.NegativeResponseCode);
        }
    }

    [Fact]
    public async Task DuplicateCorrelatedResultIsRejected()
    {
        var api = VwTp20IdentificationTests.Profile();
        api.NextResponse = KwpIdentificationParserTests.QualifiedPayload();
        api.OnStartSendReceive = () => api.Events.Enqueue(Reply(FakePduApi.CopHandle, 1, api.NextResponse!));
        await using var session = new Vas6154Tp20Session(api);
        Assert.True((await session.OpenAsync()).Success);
        Assert.Equal(DiagnosticReadFailure.InvalidResponse, (await session.ReadIdentificationAsync()).Failure);
        Assert.False(session.IsOpen);
    }

    [Theory]
    [InlineData(false, 0u)]
    [InlineData(true, 0u)]
    [InlineData(true, PduConstants.ErrInvalidHandle)]
    [InlineData(false, 0x00000063u)]
    public async Task TimeoutCancelsOnlyItsPrimitiveAndRetiresTheLink(bool terminal, uint cancelCode)
    {
        var api = VwTp20IdentificationTests.Profile();
        api.EmitTimeout = true;
        api.CancelResult = cancelCode;
        if (terminal)
        {
            api.OnCancel = cop => api.Events.Enqueue(Terminal(cop, PduConstants.CoPStatusCancelled));
        }
        var trace = new List<string>();
        await using var session = new Vas6154Tp20Session(api, trace.Add, readTimeout: TimeSpan.FromMilliseconds(120));

        Assert.True((await session.OpenAsync()).Success);
        Assert.Equal(DiagnosticReadFailure.Timeout, (await session.ReadIdentificationAsync()).Failure);
        Assert.Equal(FakePduApi.CopHandle, Assert.Single(api.Cancelled));
        Assert.Contains(trace, line => line.Contains($"PDUCancelComPrimitive=0x{cancelCode:X8}", StringComparison.Ordinal));
        Assert.Equal(terminal, trace.Any(line => line.Contains("terminalstatus=0x00008013", StringComparison.Ordinal)));
        Assert.False(session.IsOpen);
        Assert.Equal(DiagnosticReadFailure.Unsupported, (await session.ReadIdentificationAsync()).Failure);
        Assert.Single(api.Sent);
    }

    [Fact]
    public async Task ManagedCancellationWaitsForAnInFlightNativeCallBeforeTeardown()
    {
        using var releaseNative = new ManualResetEventSlim();
        var api = VwTp20IdentificationTests.Profile();
        var enteredNative = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancellation = new CancellationTokenSource();
        api.OnStartSendReceive = () =>
        {
            enteredNative.SetResult();
            Assert.True(releaseNative.Wait(TimeSpan.FromSeconds(5)));
        };
        await using var session = new Vas6154Tp20Session(api);
        Assert.True((await session.OpenAsync()).Success);
        var read = session.ReadIdentificationAsync(cancellation.Token);
        try
        {
            await enteredNative.Task.WaitAsync(TimeSpan.FromSeconds(5));
            cancellation.Cancel();
            Assert.False(read.IsCompleted);
            Assert.DoesNotContain("Disconnect", api.Calls);
        }
        finally
        {
            releaseNative.Set();
        }

        Assert.Equal(DiagnosticReadFailure.Cancelled, (await read).Failure);
        Assert.Single(api.Cancelled);
        Assert.Contains("Destruct", api.Calls);
        Assert.False(session.IsOpen);
    }

    [Fact]
    public async Task FailurePreservesNativeErrorAndCleanupStillReleasesLaterResources()
    {
        var api = VwTp20IdentificationTests.Profile();
        api.StartSendReceiveFails = true;
        api.DisconnectResult = 0x60;
        await using var session = new Vas6154Tp20Session(api);
        Assert.True((await session.OpenAsync()).Success);
        var result = await session.ReadIdentificationAsync();

        Assert.Equal(0xC0DE_0002u, result.NativeCode);
        Assert.Contains("0x00000060", result.Message);
        Assert.Contains("Destruct", api.Calls);
        Assert.False((await session.CloseAsync()).Success);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingOrAmbiguousRuntimeResourcesBlockChannelStart(bool ambiguous)
    {
        var api = VwTp20IdentificationTests.Profile();
        api.Resources = OperationResult<IReadOnlyList<uint>>.Ok(ambiguous ? [13, 14] : []);
        await using var session = new Vas6154Tp20Session(api);

        Assert.False((await session.OpenAsync()).Success);
        Assert.DoesNotContain("StartChannel", api.Calls);
        Assert.Empty(api.Sent);
        Assert.Contains("ModuleDisconnect", api.Calls);
        Assert.Contains("Destruct", api.Calls);
    }

    [Fact]
    public async Task CancelledChannelStartNeverSendsKwp()
    {
        var api = VwTp20IdentificationTests.Profile();
        api.StartChannelStatus = PduConstants.CoPStatusCancelled;
        await using var session = new Vas6154Tp20Session(api);

        Assert.False((await session.OpenAsync()).Success);
        Assert.Empty(api.Sent);
        Assert.Empty(api.Cancelled);
        Assert.Contains("Destruct", api.Calls);
    }
}
