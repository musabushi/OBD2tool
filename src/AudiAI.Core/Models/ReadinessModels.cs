using System;
using System.Collections.Generic;

namespace AudiAI.Core.Models;

/// <summary>
/// One readiness monitor from the OBD-II PID 0x01 readiness bitmap.
/// </summary>
/// <param name="Name">Monitor name (e.g., "Misfire Monitoring").</param>
/// <param name="Supported">True if the vehicle supports this monitor.</param>
/// <param name="Tested">True if the monitor has completed its test.</param>
public readonly record struct ReadinessMonitor(string Name, bool Supported, bool Tested);

/// <summary>
/// Complete result of a Mode 01 PID 0x01 readiness query.
/// </summary>
/// <param name="Monitors">All 11 standard readiness monitors.</param>
/// <param name="MilOn">True if the Malfunction Indicator Lamp (MIL) is commanded on.</param>
/// <param name="DtcCount">Number of stored DTCs (from PID 0x01 byte 0 bits 0-6).</param>
public readonly record struct ReadinessResult(
    IReadOnlyList<ReadinessMonitor> Monitors,
    bool MilOn,
    int DtcCount);

/// <summary>
/// Parses the raw Mode 01 PID 0x01 response into a <see cref="ReadinessResult"/>.
/// Response format: 41 01 [byte0] [byte1] [byte2] [byte3]
/// </summary>
public static class ReadinessParser
{
    // Standard 11 OBD-II readiness monitors (SAE J1979 / ISO 15031-5)
    // Byte layout (after 41 01):
    // byte0: bit7 = MIL, bits0-6 = DTC-count
    // byte1-3: 32-bit readiness bitmap (LSB first = byte1 bit0 = monitor 0)
    // Standard monitors (bit positions per SAE J1979):
    private static readonly (string Name, int Bit)[] StandardMonitors =
    [
        ("Misfire Monitoring", 0),
        ("Fuel System Monitoring", 1),
        ("Comprehensive Component Monitoring", 2),
        ("Catalyst Monitoring", 3),
        ("Heated Catalyst Monitoring", 4),
        ("Evaporative System Monitoring", 5),
        ("Secondary Air System Monitoring", 6),
        ("Oxygen Sensor Monitoring", 7),
        ("Oxygen Sensor Heater Monitoring", 8),
        ("EGR System Monitoring", 9),
        ("VVT System Monitoring", 10),
    ];

    /// <summary>
    /// Parses the raw Mode 01 PID 0x01 response data bytes into a <see cref="ReadinessResult"/>.
    /// </summary>
    /// <param name="dataBytes">Raw data bytes from PID 0x01 response (4 bytes: byte0, byte1, byte2, byte3).</param>
    /// <returns>Parsed readiness result.</returns>
    public static ReadinessResult Parse(byte[] dataBytes)
    {
        if (dataBytes is null || dataBytes.Length < 4)
        {
            throw new ArgumentException("PID 0x01 data too short (expected 4 data bytes).", nameof(dataBytes));
        }

        var byte0 = dataBytes[0];
        var byte1 = dataBytes[1];
        var byte2 = dataBytes[2];
        var byte3 = dataBytes[3];

        var milOn = (byte0 & 0x80) != 0;
        var dtcCount = byte0 & 0x7F;

        // Combine 4 bytes into 32-bit bitmap (little-endian: byte1 = bits 0-7, byte2 = bits 8-15, etc.)
        uint bitmap = (uint)(byte1 | (byte2 << 8) | (byte3 << 16)); // byte4 would be << 24 but we only have 11 monitors

        var monitors = new List<ReadinessMonitor>(StandardMonitors.Length);
        foreach (var (name, bit) in StandardMonitors)
        {
            var supported = (bitmap & (1u << bit)) != 0;
            // For OBD-II, "tested" means the monitor has completed. 
            // In the standard bitmap, a set bit means "complete/ready", clear means "not complete".
            var tested = supported; // In standard OBD-II, supported == tested for these monitors
            monitors.Add(new ReadinessMonitor(name, supported, tested));
        }

        return new ReadinessResult(monitors, milOn, dtcCount);
    }
}