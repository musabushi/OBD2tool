using System.Text;
using AudiAI.Core.Bridge;
using AudiAI.Core.ObdII;

namespace AudiAI.Core.ObdII;

/// <summary>OBD-II frame encoding/decoding (ISO 15031-5 / SAE J1979). Transportoberoende.</summary>
public static class ObdIIProtocol
{
    /// <summary>Encodes an <see cref="ObdIIRequest"/> to the raw bytes sent on the wire.</summary>
    public static byte[] Encode(ObdIIRequest request) => request.ToBytes();

    /// <summary>Decodes raw response bytes into an <see cref="ObdIIResponse"/>.</summary>
    public static ObdIIResponse Decode(byte[] data)
    {
        if (data is null || data.Length < 2)
        {
            throw new ObdIIProtocolException("Response too short: expected at least mode and PID bytes.");
        }

        var mode = data[0];
        var pid = data[1];
        var responseData = data.Length > 2 ? data[2..] : Array.Empty<byte>();

        return new ObdIIResponse(mode, pid, responseData);
    }

    /// <summary>Encodes an OBD-II request to a hex string for bridge transport.</summary>
    public static string EncodeHex(ObdIIRequest request) => Convert.ToHexString(Encode(request));

    /// <summary>Decodes a hex string from the bridge into an <see cref="ObdIIResponse"/>.</summary>
    public static ObdIIResponse DecodeHex(string hex) => Decode(Convert.FromHexString(hex));

    /// <summary>Decodes a Mode 01 PID value using scale/offset: value = raw * Scale + Offset.</summary>
    public static double DecodePidValue(byte[] rawData, double scale, double offset)
    {
        if (rawData is null || rawData.Length == 0)
        {
            throw new ObdIIProtocolException("No data bytes to decode.");
        }

        // Big-endian unsigned integer from raw bytes.
        ulong raw = 0;
        for (var i = 0; i < rawData.Length && i < 8; i++)
        {
            raw = (raw << 8) | rawData[i];
        }

        return raw * scale + offset;
    }

    /// <summary>
    /// Decodes a sensor's data bytes according to its <see cref="SensorDefinition.Decode"/> kind.
    /// Linear PIDs use raw * Scale + Offset; the special kinds have a fixed format.
    /// </summary>
    /// <exception cref="ObdIIProtocolException">The sensor has no PID or the data is too short for its decode kind.</exception>
    public static double DecodeSensorValue(AudiAI.Core.Models.SensorDefinition sensor, byte[] data)
    {
        if (sensor is null)
        {
            throw new ObdIIProtocolException("No sensor to decode.");
        }

        if (sensor.ObdPid is null)
        {
            throw new ObdIIProtocolException($"Sensor '{sensor.Key}' has no OBD-II PID.");
        }

        if (data is null || data.Length == 0)
        {
            throw new ObdIIProtocolException($"No data bytes to decode for PID 0x{sensor.ObdPid.Value:X2}.");
        }

        return sensor.Decode switch
        {
            ObdPidDecode.O2SensorVoltage => data.Length < 2
                ? throw new ObdIIProtocolException(
                    $"O2 sensor PID 0x{sensor.ObdPid.Value:X2} requires two data bytes (ER, voltage).")
                // Byte A is the equivalence ratio; byte B is the voltage: V = B * 0.005.
                : data[1] * 0.005d,
            ObdPidDecode.LookupByte => data[0],
            ObdPidDecode.FuelPressureRel => data[0] * 3.0d,
            _ => DecodePidValue(data, sensor.Scale, sensor.Offset)
        };
    }

    /// <summary>Decodes a DTC from two bytes (ISO 15031-5 encoding).</summary>
    /// <remarks>
    /// Byte 0: bits 7-6 = type (00=P, 01=C, 10=B, 11=U), bits 5-4 = digit 1, bits 3-0 = digit 2.
    /// Byte 1: bits 7-4 = digit 3, bits 3-0 = digit 4.
    /// Example: P0300 → bytes [0x03, 0x00].
    /// </remarks>
    public static string DecodeDtc(byte high, byte low)
    {
        var typeChars = new[] { 'P', 'C', 'B', 'U' };
        var typeChar = typeChars[(high >> 6) & 0x03];
        var d1 = (high >> 4) & 0x03;
        var d2 = high & 0x0F;
        var d3 = (low >> 4) & 0x0F;
        var d4 = low & 0x0F;

        return $"{typeChar}{d1:X1}{d2:X1}{d3:X1}{d4:X1}";
    }

    /// <summary>Encodes a VIN string to ASCII bytes for Mode 09 PID 0x02.</summary>
    public static byte[] EncodeVin(string vin) => Encoding.ASCII.GetBytes(vin);

    /// <summary>PID for control module voltage, Mode 01.</summary>
    public const byte ControlModuleVoltagePid = 0x42;

    /// <summary>
    /// Decodes a Mode 01 PID 0x42 (control module voltage) response:
    /// <c>41 42 A B</c> → voltage = ((A * 256) + B) / 1000.0 volts.
    /// </summary>
    /// <exception cref="ObdIIProtocolException">The response is not a valid positive PID 0x42 answer.</exception>
    public static double DecodeControlModuleVoltage(ObdIIResponse response)
    {
        if (response is null)
        {
            throw new ObdIIProtocolException("No response to decode.");
        }

        if (!response.EchoesMode(ObdIIMode.ShowCurrentData) || response.Pid != ControlModuleVoltagePid)
        {
            throw new ObdIIProtocolException(
                $"Not a Mode 01 PID 0x42 response (mode 0x{response.Mode:X2}, PID 0x{response.Pid:X2}).");
        }

        if (response.Data.Count < 2)
        {
            throw new ObdIIProtocolException("Control module voltage requires two data bytes (A, B).");
        }

        var a = response.Data[0];
        var b = response.Data[1];
        return ((a * 256) + b) / 1000.0;
    }
}

/// <summary>Exception thrown by OBD-II protocol encoding/decoding.</summary>
public sealed class ObdIIProtocolException : Exception
{
    public ObdIIProtocolException(string message) : base(message) { }
}
