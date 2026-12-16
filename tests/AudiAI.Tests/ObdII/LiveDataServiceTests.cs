using AudiAI.Communication.ObdII;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using Xunit;

namespace AudiAI.Tests.ObdII;

/// <summary>
/// LiveDataService must reuse the existing OBD-II client, serialize every read through one gate
/// (never parallel requests), send no traffic without an open session, and classify every
/// outcome honestly: Live / Disconnected / Unsupported (negative ECU answer) / Error
/// (timeout, comms failure, undecodable frame). Values exist only on Live results.
/// </summary>
public sealed class LiveDataServiceTests
{
    private static SensorDefinition Sensor(int pid, double scale = 1d, double offset = 0d,
        ObdPidDecode decode = ObdPidDecode.Linear) => new()
        {
            Key = $"test.{pid:X2}",
            DisplayName = $"Test {pid:X2}",
            Unit = "u",
            Source = "test",
            ObdPid = pid,
            Scale = scale,
            Offset = offset,
            Decode = decode
        };

    private static readonly SensorDefinition Rpm = Sensor(0x0C, scale: 0.25d);
    private static readonly SensorDefinition Coolant = Sensor(0x05, scale: 1d, offset: -40d);
    private static readonly SensorDefinition Speed = Sensor(0x0D);
    private static readonly SensorDefinition O2 = Sensor(0x14, decode: ObdPidDecode.O2SensorVoltage);

    private static ObdIIRequest Mode01(byte pid) => new(ObdIIMode.ShowCurrentData, pid);

    private static ObdIIResponse Support(params byte[] pids)
    {
        var bitmap = new byte[4];
        foreach (var pid in pids)
        {
            var index = pid - 1;
            bitmap[index / 8] |= (byte)(0x80 >> (index % 8));
        }
        return new ObdIIResponse(0x41, 0x00, bitmap);
    }

    [Fact]
    public async Task ReadSensors_WhenNoSession_ReturnsDisconnected_WithoutAnyRequest()
    {
        var client = new FakeClient { IsOpen = false, OpenKeepsClosed = true };
        var service = new LiveDataService(client);

        var readings = await service.ReadSensorsAsync([Rpm, Coolant]);

        Assert.All(readings, r => Assert.Equal(ReadingStatus.Disconnected, r.Status));
        Assert.All(readings, r => Assert.Null(r.Value));
        Assert.Equal(0, client.SendCalls); // no vehicle traffic while disconnected
        Assert.Equal(1, client.OpenCalls); // attach attempted once, never a real connection
    }

    [Fact]
    public async Task ReadSensors_LiveValues_AreDecodedPerSensor()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[Mode01(0x00)] = Support(0x0C, 0x05);
        client.Responses[Mode01(0x0C)] = new ObdIIResponse(0x41, 0x0C, [0x0B, 0x2B]); // 714.75 rpm
        client.Responses[Mode01(0x05)] = new ObdIIResponse(0x41, 0x05, [0x5A]); // 50 °C
        var service = new LiveDataService(client);

        var readings = await service.ReadSensorsAsync([Rpm, Coolant]);

        Assert.Equal(ReadingStatus.Live, readings[0].Status);
        Assert.Equal(714.75, readings[0].Value!.Value, precision: 6);
        Assert.Equal(ReadingStatus.Live, readings[1].Status);
        Assert.Equal(50d, readings[1].Value!.Value, precision: 6);
        Assert.Equal(3, client.SendCalls);
    }

    [Fact]
    public async Task ReadSensors_MixedUnsupported_OnlyThatSensorIsUnsupported()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[Mode01(0x00)] = Support(0x0C, 0x0D);
        client.Responses[Mode01(0x0C)] = new ObdIIResponse(0x41, 0x0C, [0x0B, 0x2B]);
        client.Failures[Mode01(0x0D)] = ObdIIResult.Failed("ECU negative response: mode 0x01, error 0x31.");
        var service = new LiveDataService(client);

        var readings = await service.ReadSensorsAsync([Rpm, Speed]);

        Assert.Equal(ReadingStatus.Live, readings[0].Status);
        Assert.Equal(ReadingStatus.Unsupported, readings[1].Status);
        Assert.Null(readings[1].Value);
        Assert.Equal(3, client.SendCalls); // discovery plus the batch, which continues after a negative answer
    }

    [Fact]
    public async Task ReadSensors_Timeout_ReturnsError()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[Mode01(0x00)] = Support(0x0C);
        client.Failures[Mode01(0x0C)] = ObdIIResult.Failed(
            "OBD-II-förfrågan misslyckades: The bridge did not answer obdRequest within 2 s.");
        var service = new LiveDataService(client);

        var readings = await service.ReadSensorsAsync([Rpm]);

        Assert.Equal(ReadingStatus.Error, readings[0].Status);
        Assert.Null(readings[0].Value);
        Assert.Contains("did not answer", readings[0].Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReadSensors_ClientThrows_ReturnsError()
    {
        var client = new FakeClient { IsOpen = true, ThrowOnSend = true };
        var service = new LiveDataService(client);

        var readings = await service.ReadSensorsAsync([Rpm]);

        Assert.Equal(ReadingStatus.Error, readings[0].Status);
        Assert.Null(readings[0].Value);
    }

    [Fact]
    public async Task ReadSensors_UndecodableFrame_ReturnsError()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[Mode01(0x00)] = Support(0x14);
        client.Responses[Mode01(0x14)] = new ObdIIResponse(0x41, 0x14, [0x64]); // O2 needs two bytes
        var service = new LiveDataService(client);

        var readings = await service.ReadSensorsAsync([O2]);

        Assert.Equal(ReadingStatus.Error, readings[0].Status);
        Assert.Null(readings[0].Value);
    }

    [Fact]
    public async Task ReadSensors_WrongPidEcho_ReturnsError()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[Mode01(0x00)] = Support(0x0C);
        client.Responses[Mode01(0x0C)] = new ObdIIResponse(0x41, 0x0D, [0x32]); // echoes another PID
        var service = new LiveDataService(client);

        var readings = await service.ReadSensorsAsync([Rpm]);

        Assert.Equal(ReadingStatus.Error, readings[0].Status);
        Assert.Null(readings[0].Value);
    }

    [Fact]
    public async Task ReadSensors_NullPidSensor_ReturnsUnsupported_WithoutSending()
    {
        var client = new FakeClient { IsOpen = true };
        var service = new LiveDataService(client);
        var noPid = Sensor(0x00) with { ObdPid = null };

        var readings = await service.ReadSensorsAsync([noPid]);

        Assert.Equal(ReadingStatus.Unsupported, readings[0].Status);
        Assert.Equal(0, client.SendCalls);
    }

    [Fact]
    public async Task ReadSensors_NeverRunsParallelRequests()
    {
        var client = new FakeClient { IsOpen = true, SendDelay = TimeSpan.FromMilliseconds(60) };
        client.Responses[Mode01(0x00)] = Support(0x0C);
        client.Responses[Mode01(0x0C)] = new ObdIIResponse(0x41, 0x0C, [0x0B, 0x2B]);
        var service = new LiveDataService(client);

        var batches = await Task.WhenAll(
            Enumerable.Range(0, 5).Select(_ => service.ReadSensorsAsync([Rpm])));

        Assert.All(batches.SelectMany(b => b), r => Assert.Equal(ReadingStatus.Live, r.Status));
        Assert.Equal(1, client.MaxConcurrentSends); // serialized: never more than one in flight
        Assert.Equal(6, client.SendCalls);
    }

    [Fact]
    public async Task ReadSupportedPids_CollectsOnlyAdvertisedBlocks()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[Mode01(0x00)] = new ObdIIResponse(0x41, 0x00, [0xFF, 0xFF, 0xFF, 0xFF]);
        client.Responses[Mode01(0x20)] = new ObdIIResponse(0x41, 0x20, [0x94, 0x82, 0x80, 0x01]);
        client.Responses[Mode01(0x40)] = new ObdIIResponse(0x41, 0x40, [0x54, 0x00, 0x80, 0x10]);
        var service = new LiveDataService(client);

        var result = await service.ReadSupportedPidsAsync();

        Assert.Equal(ReadingStatus.Live, result.Status);
        var pids = result.Value!;
        Assert.Contains((byte)0x0C, pids);
        Assert.Contains((byte)0x21, pids);
        Assert.Contains((byte)0x26, pids);
        Assert.Contains((byte)0x31, pids);
        Assert.Contains((byte)0x42, pids);
        Assert.Contains((byte)0x51, pids);
        Assert.Contains((byte)0x5C, pids);
        Assert.DoesNotContain((byte)0x61, pids); // 0x40 does not advertise the 0x60 block
        Assert.Equal(3, client.SendCalls); // no unadvertised 0x60 request
    }

    [Fact]
    public async Task ReadSupportedPids_FirstBlockNegative_ReturnsUnsupported()
    {
        var client = new FakeClient { IsOpen = true };
        client.Failures[Mode01(0x00)] = ObdIIResult.Failed("ECU negative response: mode 0x01, error 0x31.");
        var service = new LiveDataService(client);

        var result = await service.ReadSupportedPidsAsync();

        Assert.Equal(ReadingStatus.Unsupported, result.Status);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task ReadSupportedPids_NoSession_ReturnsDisconnected_WithoutTraffic()
    {
        var client = new FakeClient { IsOpen = false, OpenKeepsClosed = true };
        var service = new LiveDataService(client);

        var result = await service.ReadSupportedPidsAsync();

        Assert.Equal(ReadingStatus.Disconnected, result.Status);
        Assert.Equal(0, client.SendCalls);
    }

    [Fact]
    public async Task ReadVin_SkipsCountByte_WhenPresent()
    {
        var client = new FakeClient { IsOpen = true };
        var vinBytes = System.Text.Encoding.ASCII.GetBytes("WAUZZZ8P37A123456"); // 17 chars
        client.Responses[new ObdIIRequest(ObdIIMode.RequestVehicleInformation, 0x00)] =
            new ObdIIResponse(0x49, 0x00, [0x40, 0x00, 0x00, 0x00]); // advertises PID 0x02 (VIN)
        client.Responses[new ObdIIRequest(ObdIIMode.RequestVehicleInformation, 0x02)] =
            new ObdIIResponse(0x49, 0x02, [0x01, .. vinBytes]);
        var service = new LiveDataService(client);

        var result = await service.ReadVinAsync();

        Assert.Equal(ReadingStatus.Live, result.Status);
        Assert.Equal("WAUZZZ8P37A123456", result.Value);
    }

    [Fact]
    public async Task ReadVin_WithoutCountByte_DecodesAllData()
    {
        var client = new FakeClient { IsOpen = true };
        var vinBytes = System.Text.Encoding.ASCII.GetBytes("WAUZZZ8P37A123456");
        client.Responses[new ObdIIRequest(ObdIIMode.RequestVehicleInformation, 0x00)] =
            new ObdIIResponse(0x49, 0x00, [0x40, 0x00, 0x00, 0x00]);
        client.Responses[new ObdIIRequest(ObdIIMode.RequestVehicleInformation, 0x02)] =
            new ObdIIResponse(0x49, 0x02, vinBytes);
        var service = new LiveDataService(client);

        var result = await service.ReadVinAsync();

        Assert.Equal(ReadingStatus.Live, result.Status);
        Assert.Equal("WAUZZZ8P37A123456", result.Value);
    }

    [Fact]
    public async Task ReadVin_NegativeResponse_ReturnsUnsupported()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[new ObdIIRequest(ObdIIMode.RequestVehicleInformation, 0x00)] =
            new ObdIIResponse(0x49, 0x00, [0x40, 0x00, 0x00, 0x00]);
        client.Failures[new ObdIIRequest(ObdIIMode.RequestVehicleInformation, 0x02)] =
            ObdIIResult.Failed("ECU negative response: mode 0x09, error 0x31.");
        var service = new LiveDataService(client);

        var result = await service.ReadVinAsync();

        Assert.Equal(ReadingStatus.Unsupported, result.Status);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task ReadVin_NotAdvertisedInMode09Pid00_ReturnsUnsupported_WithoutVinRequest()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[new ObdIIRequest(ObdIIMode.RequestVehicleInformation, 0x00)] =
            new ObdIIResponse(0x49, 0x00, [0x00, 0x00, 0x00, 0x00]); // advertises nothing
        var service = new LiveDataService(client);

        var result = await service.ReadVinAsync();

        Assert.Equal(ReadingStatus.Unsupported, result.Status);
        Assert.Null(result.Value);
        Assert.Equal(1, client.SendCalls); // only the PID 00 eligibility read went out
    }

    [Fact]
    public async Task ReadVin_ShortMode09Bitmap_ReturnsError_WithoutVinRequest()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[new ObdIIRequest(ObdIIMode.RequestVehicleInformation, 0x00)] =
            new ObdIIResponse(0x49, 0x00, [0x40, 0x00]);
        var service = new LiveDataService(client);

        var result = await service.ReadVinAsync();

        Assert.Equal(ReadingStatus.Error, result.Status);
        Assert.Equal(1, client.SendCalls);
    }

    [Fact]
    public async Task ReadConfirmedDtcs_ParsesCountFramedTwoByteCodes()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[Mode01(0x00)] = Support(0x01);
        client.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x01)] =
            new ObdIIResponse(0x41, 0x01, [0x81, 0x07, 0x65]); // MIL on, 1 confirmed DTC
        client.Responses[new ObdIIRequest(ObdIIMode.ShowConfirmedDTCs, 0x00)] =
            new ObdIIResponse(0x43, 0x00, [0x01, 0x03, 0x00]); // count 1, P0300
        var service = new LiveDataService(client);

        var result = await service.ReadConfirmedDtcsAsync();

        Assert.Equal(ReadingStatus.Live, result.Status);
        var dtc = Assert.Single(result.Value!);
        Assert.Equal("P0300", dtc.Code);
        Assert.Equal(DtcStatus.Stored, dtc.Status);
    }

    [Fact]
    public async Task ReadConfirmedDtcs_RequiresMode01Pid01Qualification_WithoutMode03Traffic()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[Mode01(0x00)] = Support(0x01);
        client.Failures[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x01)] =
            ObdIIResult.NotSupported("NRC 0x12 for service 0x01.");
        var service = new LiveDataService(client);

        var result = await service.ReadConfirmedDtcsAsync();

        Assert.Equal(ReadingStatus.Unsupported, result.Status);
        Assert.Equal(2, client.SendCalls); // support discovery plus PID 01; no Mode 03 request was sent
    }

    [Fact]
    public async Task ReadConfirmedDtcs_EmptyResult_IsLiveEmpty()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[Mode01(0x00)] = Support(0x01);
        client.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x01)] =
            new ObdIIResponse(0x41, 0x01, [0x00, 0x07, 0x65]);
        client.Responses[new ObdIIRequest(ObdIIMode.ShowConfirmedDTCs, 0x00)] =
            new ObdIIResponse(0x43, 0x00, [0x00]);
        var service = new LiveDataService(client);

        var result = await service.ReadConfirmedDtcsAsync();

        Assert.Equal(ReadingStatus.Live, result.Status);
        Assert.Empty(result.Value!);
    }

    [Fact]
    public async Task ReadConfirmedDtcs_MonitorCountMismatch_ReturnsError()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[Mode01(0x00)] = Support(0x01);
        client.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x01)] =
            new ObdIIResponse(0x41, 0x01, [0x83, 0x07, 0x65]); // 3 confirmed DTCs
        client.Responses[new ObdIIRequest(ObdIIMode.ShowConfirmedDTCs, 0x00)] =
            new ObdIIResponse(0x43, 0x00, [0x01, 0x03, 0x00]);
        var service = new LiveDataService(client);

        var result = await service.ReadConfirmedDtcsAsync();

        Assert.Equal(ReadingStatus.Error, result.Status);
    }

    [Fact]
    public async Task ReadConfirmedDtcs_OddLengthPayload_ReturnsError()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[Mode01(0x00)] = Support(0x01);
        client.Responses[new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x01)] =
            new ObdIIResponse(0x41, 0x01, [0x83, 0x07, 0x65]);
        client.Responses[new ObdIIRequest(ObdIIMode.ShowConfirmedDTCs, 0x00)] =
            new ObdIIResponse(0x43, 0x00, [0x03, 0x00, 0x18]); // not count-framed and odd length
        var service = new LiveDataService(client);

        var result = await service.ReadConfirmedDtcsAsync();

        Assert.Equal(ReadingStatus.Error, result.Status);
    }

    [Fact]
    public async Task ReadPendingDtcs_ParsesCountFramedTwoByteCodes()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[new ObdIIRequest(ObdIIMode.ShowPendingDTCs, 0x00)] =
            new ObdIIResponse(0x47, 0x00, [0x01, 0x03, 0x00]); // count 1, P0300
        var service = new LiveDataService(client);

        var result = await service.ReadPendingDtcsAsync();

        Assert.Equal(ReadingStatus.Live, result.Status);
        var dtc = Assert.Single(result.Value!);
        Assert.Equal("P0300", dtc.Code);
        Assert.Equal(DtcStatus.Pending, dtc.Status);
    }

    [Fact]
    public async Task ReadConfirmedDtcs_NoSession_ReturnsDisconnected_WithoutTraffic()
    {
        var client = new FakeClient { IsOpen = false, OpenKeepsClosed = true };
        var service = new LiveDataService(client);

        var result = await service.ReadConfirmedDtcsAsync();

        Assert.Equal(ReadingStatus.Disconnected, result.Status);
        Assert.Equal(0, client.SendCalls);
    }

    [Fact]
    public async Task ReadFreezeFrame_ReturnsDataBytes()
    {
        var client = new FakeClient { IsOpen = true };
        client.Responses[new ObdIIRequest(ObdIIMode.ShowFreezeFrameData, 0x0C)] =
            new ObdIIResponse(0x42, 0x0C, [0x00, 0x0B, 0x2B]);
        var service = new LiveDataService(client);

        var result = await service.ReadFreezeFrameAsync(0x0C);

        Assert.Equal(ReadingStatus.Live, result.Status);
        Assert.Equal(new byte[] { 0x00, 0x0B, 0x2B }, result.Value);
    }

    private sealed class FakeClient : IOBDIIClient
    {
        public Dictionary<ObdIIRequest, ObdIIResponse> Responses { get; } = new();
        public Dictionary<ObdIIRequest, ObdIIResult> Failures { get; } = new();
        public bool IsOpen { get; set; }
        public bool OpenKeepsClosed { get; set; }
        public bool ThrowOnSend { get; set; }
        public TimeSpan SendDelay { get; set; } = TimeSpan.Zero;
        public int OpenCalls { get; private set; }
        public int SendCalls { get; private set; }
        public int MaxConcurrentSends { get; private set; }
        private int _inFlight;

        public Task OpenAsync(CancellationToken cancellationToken = default)
        {
            OpenCalls++;
            if (!OpenKeepsClosed)
            {
                IsOpen = true;
            }

            return Task.CompletedTask;
        }

        public Task CloseAsync(CancellationToken cancellationToken = default)
        {
            IsOpen = false;
            return Task.CompletedTask;
        }

        public async Task<ObdIIResult> SendRequestAsync(
            ObdIIRequest request,
            TimeSpan? timeout = null,
            CancellationToken cancellationToken = default)
        {
            SendCalls++;
            var now = Interlocked.Increment(ref _inFlight);
            MaxConcurrentSends = Math.Max(MaxConcurrentSends, now);
            try
            {
                if (SendDelay > TimeSpan.Zero)
                {
                    await Task.Delay(SendDelay, cancellationToken);
                }

                if (ThrowOnSend)
                {
                    throw new InvalidOperationException("simulated transport failure");
                }

                if (Failures.TryGetValue(request, out var failure))
                {
                    return failure;
                }

                if (Responses.TryGetValue(request, out var response))
                {
                    return ObdIIResult.Ok(response);
                }

                return ObdIIResult.Failed("No simulated response.");
            }
            finally
            {
                Interlocked.Decrement(ref _inFlight);
            }
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
