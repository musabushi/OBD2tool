using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using Xunit;

namespace AudiAI.Tests.ObdII;

/// <summary>
/// DecodeSensorValue must decode every catalogue decode-kind correctly: linear big-endian
/// (raw*scale+offset), O2 sensor voltage (second byte * 0.005), lookup byte (first byte as a
/// code) and relative fuel pressure (first byte * 3 kPa). Malformed data must throw, never
/// produce an invented value.
/// </summary>
public sealed class LivePidDecodeTests
{
    private static SensorDefinition Sensor(int pid, double scale = 1d, double offset = 0d,
        ObdPidDecode decode = ObdPidDecode.Linear) => new()
        {
            Key = $"test.{pid:X2}",
            DisplayName = "Test",
            Unit = "u",
            Source = "test",
            ObdPid = pid,
            Scale = scale,
            Offset = offset,
            Decode = decode
        };

    [Fact]
    public void Linear_TwoByteRpm_DecodesRawTimesScale()
    {
        // PID 0x0C: (256*A + B) / 4 == raw * 0.25
        var value = ObdIIProtocol.DecodeSensorValue(Sensor(0x0C, scale: 0.25d), [0x0B, 0x2B]);
        Assert.Equal(714.75, value, precision: 6);
    }

    [Fact]
    public void Linear_SingleByteWithOffset_Decodes()
    {
        // PID 0x05 coolant: A - 40
        var value = ObdIIProtocol.DecodeSensorValue(Sensor(0x05, scale: 1d, offset: -40d), [0x5A]);
        Assert.Equal(50d, value, precision: 6);
    }

    [Fact]
    public void O2SensorVoltage_UsesSecondByte_AsVolts()
    {
        // PID 0x14: byte A = equivalence ratio, byte B = voltage (B * 0.005 V)
        var value = ObdIIProtocol.DecodeSensorValue(
            Sensor(0x14, decode: ObdPidDecode.O2SensorVoltage), [0x80, 0x64]);
        Assert.Equal(0.5, value, precision: 6);
    }

    [Fact]
    public void O2SensorVoltage_WithOnlyOneByte_Throws()
    {
        Assert.Throws<ObdIIProtocolException>(() =>
            ObdIIProtocol.DecodeSensorValue(Sensor(0x14, decode: ObdPidDecode.O2SensorVoltage), [0x64]));
    }

    [Fact]
    public void LookupByte_ReturnsFirstByteAsCode()
    {
        // PID 0x03 fuel system status: bitfield in byte A
        var value = ObdIIProtocol.DecodeSensorValue(
            Sensor(0x03, decode: ObdPidDecode.LookupByte), [0x02]);
        Assert.Equal(2d, value);
    }

    [Fact]
    public void FuelPressureRel_ReturnsFirstByteTimesThree()
    {
        // PID 0x26: relative fuel pressure = A * 3 kPa
        var value = ObdIIProtocol.DecodeSensorValue(
            Sensor(0x26, decode: ObdPidDecode.FuelPressureRel), [0x1E]);
        Assert.Equal(90d, value, precision: 6);
    }

    [Fact]
    public void EmptyData_Throws()
    {
        Assert.Throws<ObdIIProtocolException>(() =>
            ObdIIProtocol.DecodeSensorValue(Sensor(0x0D), []));
    }

    [Fact]
    public void NullPid_Throws()
    {
        var sensor = Sensor(0x0D) with { ObdPid = null };
        Assert.Throws<ObdIIProtocolException>(() =>
            ObdIIProtocol.DecodeSensorValue(sensor, [0x10]));
    }

    [Fact]
    public void ReadResult_Factories_CarryStatus_AndOnlyLiveHasValue()
    {
        var live = ReadResult<string>.Live("VIN123");
        Assert.Equal(ReadingStatus.Live, live.Status);
        Assert.Equal("VIN123", live.Value);

        var disconnected = ReadResult<string>.Disconnected();
        Assert.Equal(ReadingStatus.Disconnected, disconnected.Status);
        Assert.Null(disconnected.Value);

        var unsupported = ReadResult<string>.Unsupported("negativt svar");
        Assert.Equal(ReadingStatus.Unsupported, unsupported.Status);
        Assert.Null(unsupported.Value);

        var error = ReadResult<string>.Error("timeout");
        Assert.Equal(ReadingStatus.Error, error.Status);
        Assert.Null(error.Value);
    }

    [Fact]
    public void LiveSensorReading_FromSensor_CopiesMetadata_AndDropsValueWhenNotLive()
    {
        var sensor = Sensor(0x0C, scale: 0.25d);
        var reading = LiveSensorReading.FromSensor(sensor, ReadingStatus.Live, 714.75, string.Empty);

        Assert.Equal("test.0C", reading.Key);
        Assert.Equal("Test", reading.DisplayName);
        Assert.Equal("u", reading.Unit);
        Assert.Equal(0x0C, reading.ObdPid);
        Assert.Equal(ReadingStatus.Live, reading.Status);
        Assert.Equal(714.75, reading.Value);

        var stale = LiveSensorReading.FromSensor(sensor, ReadingStatus.Error, 714.75, "timeout");
        Assert.Equal(ReadingStatus.Error, stale.Status);
        Assert.Null(stale.Value); // a non-Live reading never carries a value
    }
}
