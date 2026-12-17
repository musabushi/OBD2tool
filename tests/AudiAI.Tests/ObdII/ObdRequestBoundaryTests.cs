using AudiAI.Communication.ObdII;
using AudiAI.Core.Abstractions;
using AudiAI.Core.ObdII;
using Xunit;

namespace AudiAI.Tests.ObdII;

public sealed class ObdRequestBoundaryTests
{
    private static ObdIIRequest Mode01(byte pid) => new(ObdIIMode.ShowCurrentData, pid);

    [Fact]
    public async Task IndividualPid_DiscoversSupportFirstAndReusesIt()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[Mode01(0x00)] = Bitmap(0x00, [0x00, 0x10, 0x00, 0x00]);
        client.Responses[Mode01(0x0C)] = new ObdIIResponse(0x41, 0x0C, [0x0B, 0x2B])
        {
            ResponderCanId = 0x7E8
        };
        var boundary = new ObdRequestBoundary(client);

        Assert.True((await boundary.SendRequestAsync(Mode01(0x0C))).Success);
        Assert.True((await boundary.SendRequestAsync(Mode01(0x0C))).Success);

        Assert.Equal([Mode01(0x00), Mode01(0x0C), Mode01(0x0C)], client.Sent);
    }

    [Fact]
    public async Task LaterBitmapBlocks_AreOnlyRequestedWhenThePreviousBlockAdvertisesThem()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[Mode01(0x00)] = Bitmap(0x00, [0x00, 0x00, 0x00, 0x01]);
        client.Responses[Mode01(0x20)] = Bitmap(0x20, [0x00, 0x00, 0x00, 0x01]);
        client.Responses[Mode01(0x40)] = Bitmap(0x40, [0x40, 0x00, 0x00, 0x00]);
        client.Responses[Mode01(0x42)] = new ObdIIResponse(0x41, 0x42, [0x31, 0x38])
        {
            ResponderCanId = 0x7E8
        };
        var boundary = new ObdRequestBoundary(client);

        var result = await boundary.SendRequestAsync(Mode01(0x42));

        Assert.True(result.Success, result.Message);
        Assert.Equal([Mode01(0x00), Mode01(0x20), Mode01(0x40), Mode01(0x42)], client.Sent);
    }

    [Fact]
    public async Task UnadvertisedNextBlock_IsRejectedLocallyAfterPid00()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[Mode01(0x00)] = Bitmap(0x00, [0x00, 0x10, 0x00, 0x00]);
        var boundary = new ObdRequestBoundary(client);

        var result = await boundary.SendRequestAsync(Mode01(0x20));

        Assert.False(result.Success);
        Assert.Equal(DiagnosticReadFailure.Unsupported, result.Failure);
        Assert.Equal([Mode01(0x00)], client.Sent);
    }

    [Fact]
    public async Task UnsupportedIndividualPid_IsRejectedLocally()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[Mode01(0x00)] = Bitmap(0x00, [0x00, 0x10, 0x00, 0x00]);
        var boundary = new ObdRequestBoundary(client);

        var result = await boundary.SendRequestAsync(Mode01(0x0D));

        Assert.False(result.Success);
        Assert.Equal(DiagnosticReadFailure.Unsupported, result.Failure);
        Assert.Equal([Mode01(0x00)], client.Sent);
    }

    [Theory]
    [InlineData(0x40, 0x00, 4)]  // wrong response mode
    [InlineData(0x41, 0x20, 4)]  // wrong PID echo
    [InlineData(0x41, 0x00, 3)]  // short bitmap
    public async Task MalformedSupportResponse_FailsClosed(byte mode, byte pid, int dataLength)
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[Mode01(0x00)] = new ObdIIResponse(mode, pid, new byte[dataLength])
        {
            ResponderCanId = 0x7E8
        };
        var boundary = new ObdRequestBoundary(client);

        var result = await boundary.SendRequestAsync(Mode01(0x0C));

        Assert.False(result.Success);
        Assert.Equal(DiagnosticReadFailure.InvalidResponse, result.Failure);
        Assert.Equal([Mode01(0x00)], client.Sent);
    }

    [Fact]
    public async Task IndividualResponseFromAnotherResponder_IsRejected()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[Mode01(0x00)] = Bitmap(0x00, [0x00, 0x10, 0x00, 0x00]);
        client.Responses[Mode01(0x0C)] = new ObdIIResponse(0x41, 0x0C, [0x0B, 0x2B])
        {
            ResponderCanId = 0x7E9
        };
        var boundary = new ObdRequestBoundary(client);

        var result = await boundary.SendRequestAsync(Mode01(0x0C));

        Assert.False(result.Success);
        Assert.Equal(DiagnosticReadFailure.InvalidResponse, result.Failure);
        Assert.Equal([Mode01(0x00), Mode01(0x0C)], client.Sent);
    }

    [Fact]
    public async Task ResponderChange_InvalidatesCachedPidSupport()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[Mode01(0x00)] = Bitmap(0x00, [0x00, 0x10, 0x00, 0x00]);
        client.Responses[Mode01(0x0C)] = new ObdIIResponse(0x41, 0x0C, [0x0B, 0x2B])
        {
            ResponderCanId = 0x7E8
        };
        var boundary = new ObdRequestBoundary(client);

        Assert.True((await boundary.SendRequestAsync(Mode01(0x0C))).Success);
        Assert.Equal([Mode01(0x00), Mode01(0x0C)], client.Sent);

        // A response from another responder is rejected and discards the old responder's cache.
        client.Responses[Mode01(0x0C)] = new ObdIIResponse(0x41, 0x0C, [0x0B, 0x2B])
        {
            ResponderCanId = 0x7E9
        };
        var mismatch = await boundary.SendRequestAsync(Mode01(0x0C));
        Assert.False(mismatch.Success);
        Assert.Equal([Mode01(0x00), Mode01(0x0C), Mode01(0x0C)], client.Sent);

        // The new responder does not advertise PID 0x0C, so support must be re-discovered
        // and the individual PID request must not be sent using the old cache.
        client.Responses[Mode01(0x00)] = new ObdIIResponse(0x41, 0x00, [0x00, 0x00, 0x00, 0x00])
        {
            ResponderCanId = 0x7E9
        };
        var afterChange = await boundary.SendRequestAsync(Mode01(0x0C));
        Assert.False(afterChange.Success);
        Assert.Equal(
            [Mode01(0x00), Mode01(0x0C), Mode01(0x0C), Mode01(0x00)],
            client.Sent);
    }

    [Fact]
    public async Task SessionChange_ClearsVerifiedSupport()
    {
        var client = new FakeClient { IsOpen = true, SessionId = Guid.NewGuid() };
        client.Responses[Mode01(0x00)] = Bitmap(0x00, [0x00, 0x10, 0x00, 0x00]);
        client.Responses[Mode01(0x0C)] = new ObdIIResponse(0x41, 0x0C, [0x0B, 0x2B])
        {
            ResponderCanId = 0x7E8
        };
        var boundary = new ObdRequestBoundary(client);
        Assert.True((await boundary.SendRequestAsync(Mode01(0x0C))).Success);

        client.SessionId = Guid.NewGuid();
        client.Responses[Mode01(0x00)] = Bitmap(0x00, [0x00, 0x00, 0x00, 0x00]);
        var result = await boundary.SendRequestAsync(Mode01(0x0C));

        Assert.False(result.Success);
        Assert.Equal(DiagnosticReadFailure.Unsupported, result.Failure);
        Assert.Equal([Mode01(0x00), Mode01(0x0C), Mode01(0x00)], client.Sent);
    }

    [Fact]
    public async Task CloseAndReopen_ClearsVerifiedSupport()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[Mode01(0x00)] = Bitmap(0x00, [0x00, 0x10, 0x00, 0x00]);
        client.Responses[Mode01(0x0C)] = new ObdIIResponse(0x41, 0x0C, [0x0B, 0x2B])
        {
            ResponderCanId = 0x7E8
        };
        var boundary = new ObdRequestBoundary(client);
        var result1 = await boundary.SendRequestAsync(Mode01(0x0C));
        Assert.True(result1.Success, $"First request failed: {result1.Message}");

        await boundary.CloseAsync();
        await boundary.OpenAsync();
        var result2 = await boundary.SendRequestAsync(Mode01(0x0C));
        Assert.True(result2.Success, $"Second request failed: {result2.Message}");

        Assert.Equal([Mode01(0x00), Mode01(0x0C), Mode01(0x00), Mode01(0x0C)], client.Sent);
    }

    private static ObdIIResponse Bitmap(byte pid, byte[] data) => new(0x41, pid, data)
    {
        ResponderCanId = 0x7E8
    };

    private sealed class FakeClient : IOBDIIClient, IObdSessionContext
    {
        public Dictionary<ObdIIRequest, ObdIIResponse> Responses { get; } = [];
        public List<ObdIIRequest> Sent { get; } = [];
        public bool IsOpen { get; set; }
        public Guid? SessionId { get; set; }

        public Task OpenAsync(CancellationToken cancellationToken = default)
        {
            IsOpen = true;
            return Task.CompletedTask;
        }

        public Task CloseAsync(CancellationToken cancellationToken = default)
        {
            IsOpen = false;
            return Task.CompletedTask;
        }

        public Task<ObdIIResult> SendRequestAsync(ObdIIRequest request, TimeSpan? timeout = null,
            CancellationToken cancellationToken = default)
        {
            Sent.Add(request);
            return Task.FromResult(Responses.TryGetValue(request, out var response)
                ? ObdIIResult.Ok(response)
                : ObdIIResult.Failed("No simulated response."));
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
