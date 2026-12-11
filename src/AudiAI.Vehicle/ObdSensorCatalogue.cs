using AudiAI.Core.Models;
using AudiAI.Core.ObdII;

namespace AudiAI.Vehicle;

/// <summary>
/// Read-only sensor definitions for the A3 8P 1.6 MPI BGU.
/// Every entry is a definition with <see cref="SensorSupportState.Unknown"/>; support is only
/// established by reading the vehicle's OBD-II support bitmap in a later phase.
/// </summary>
public static class ObdSensorCatalogue
{
    private const string Mode01Source = "OBD-II Mode 01 (stöd ej verifierat)";

    public static IReadOnlyList<SensorDefinition> Create() =>
    [
        new()
        {
            Key = "engine.rpm",
            DisplayName = "Motorvarvtal",
            Unit = "rpm",
            Source = Mode01Source + ", PID 0x0C",
            ObdPid = 0x0C,
            Scale = 0.25d,
            Minimum = 0d,
            Maximum = 8000d
        },
        new()
        {
            Key = "engine.coolant.temperature",
            DisplayName = "Kylvätsketemperatur",
            Unit = "°C",
            Source = Mode01Source + ", PID 0x05",
            ObdPid = 0x05,
            Scale = 1d,
            Offset = -40d,
            Minimum = -40d,
            Maximum = 215d
        },
        new()
        {
            Key = "engine.intake.air.temperature",
            DisplayName = "Insugslufttemperatur",
            Unit = "°C",
            Source = Mode01Source + ", PID 0x0F",
            ObdPid = 0x0F,
            Scale = 1d,
            Offset = -40d,
            Minimum = -40d,
            Maximum = 215d
        },
        new()
        {
            Key = "fuel.trim.short.bank1",
            DisplayName = "Korttidsbränsletrim, bank 1",
            Unit = "%",
            Source = Mode01Source + ", PID 0x06",
            ObdPid = 0x06,
            Scale = 100d / 128d,
            Offset = -100d,
            Minimum = -100d,
            Maximum = 99.2d
        },
        new()
        {
            Key = "fuel.trim.long.bank1",
            DisplayName = "Långtidsbränsletrim, bank 1",
            Unit = "%",
            Source = Mode01Source + ", PID 0x08",
            ObdPid = 0x08,
            Scale = 100d / 128d,
            Offset = -100d,
            Minimum = -100d,
            Maximum = 99.2d
        },
        new()
        {
            Key = "engine.manifold.pressure",
            DisplayName = "Insugstryck (MAP)",
            Unit = "kPa",
            Source = Mode01Source + ", PID 0x0B",
            ObdPid = 0x0B,
            Scale = 1d,
            Minimum = 0d,
            Maximum = 255d
        },
        new()
        {
            Key = "engine.maf",
            DisplayName = "Luftmassa (MAF)",
            Unit = "g/s",
            Source = Mode01Source + ", PID 0x10",
            ObdPid = 0x10,
            Scale = 0.01d,
            Minimum = 0d,
            Maximum = 655.35d
        },
        new()
        {
            Key = "engine.throttle.position",
            DisplayName = "Gasspjällsläge",
            Unit = "%",
            Source = Mode01Source + ", PID 0x11",
            ObdPid = 0x11,
            Scale = 100d / 255d,
            Minimum = 0d,
            Maximum = 100d
        },
        new()
        {
            Key = "vehicle.speed",
            DisplayName = "Fordonshastighet",
            Unit = "km/h",
            Source = Mode01Source + ", PID 0x0D",
            ObdPid = 0x0D,
            Scale = 1d,
            Minimum = 0d,
            Maximum = 255d
        },
        new()
        {
            Key = "engine.timing.advance",
            DisplayName = "Tändförställning",
            Unit = "°",
            Source = Mode01Source + ", PID 0x0E",
            ObdPid = 0x0E,
            Scale = 0.5d,
            Offset = -64d,
            Minimum = -64d,
            Maximum = 63.5d
        },
        new()
        {
            Key = "o2.bank1.sensor1.voltage",
            DisplayName = "Lambdasond bank 1, sensor 1 (spänning)",
            Unit = "V",
            Source = Mode01Source + ", PID 0x14",
            ObdPid = 0x14,
            Decode = ObdPidDecode.O2SensorVoltage,
            Minimum = 0d,
            Maximum = 1.275d
        },
        new()
        {
            Key = "o2.bank1.sensor2.voltage",
            DisplayName = "Lambdasond bank 1, sensor 2 (spänning)",
            Unit = "V",
            Source = Mode01Source + ", PID 0x15",
            ObdPid = 0x15,
            Decode = ObdPidDecode.O2SensorVoltage,
            Minimum = 0d,
            Maximum = 1.275d
        },
        new()
        {
            Key = "lambda.bank1",
            DisplayName = "Lambda, bank 1",
            Unit = "λ",
            Source = Mode01Source + ", PID 0x44",
            ObdPid = 0x44,
            Scale = 2d / 65536d,
            Minimum = 0d,
            Maximum = 1.999d
        },
        new()
        {
            Key = "electrical.control.module.voltage",
            DisplayName = "Styrdonsspänning",
            Unit = "V",
            Source = Mode01Source + ", PID 0x42",
            ObdPid = 0x42,
            Scale = 0.001d,
            Minimum = 0d,
            Maximum = 65.535d
        },
        new()
        {
            Key = "misfire.total",
            DisplayName = "Misständningar, totalt",
            Unit = "antal",
            Source = "OBD-II Mode 06 – inte ett Mode 01-PID (kräver fas 4)",
            ObdPid = null,
            Scale = 1d,
            Minimum = 0d
        },
        new()
        {
            Key = "engine.lambda.commanded.bank1",
            DisplayName = "Kommenderad lambda, bank 1",
            Unit = "λ",
            Source = Mode01Source + ", PID 0x24",
            ObdPid = 0x24,
            Scale = 2d / 65536d,
            Minimum = 0d,
            Maximum = 1.999d
        },
        new()
        {
            Key = "diagnostics.distance.mil",
            DisplayName = "Sträcka med tänd MIL",
            Unit = "km",
            Source = Mode01Source + ", PID 0x21",
            ObdPid = 0x21,
            Scale = 1d,
            Minimum = 0d,
            Maximum = 65535d
        },
        new()
        {
            Key = "engine.fuel.pressure",
            DisplayName = "Bränsletryck (relativt)",
            Unit = "kPa",
            Source = Mode01Source + ", PID 0x26",
            ObdPid = 0x26,
            Decode = ObdPidDecode.FuelPressureRel,
            Minimum = 0d,
            Maximum = 765d
        },
        new()
        {
            Key = "engine.egr.error",
            DisplayName = "EGR-fel",
            Unit = "%",
            Source = Mode01Source + ", PID 0x29",
            ObdPid = 0x29,
            Scale = 100d / 128d,
            Offset = -100d,
            Minimum = -100d,
            Maximum = 99.2d
        },
        new()
        {
            Key = "engine.fuel.level",
            DisplayName = "Bränslenivå",
            Unit = "%",
            Source = Mode01Source + ", PID 0x2F",
            ObdPid = 0x2F,
            Scale = 100d / 255d,
            Minimum = 0d,
            Maximum = 100d
        },
        new()
        {
            Key = "diagnostics.distance.since.codes.cleared",
            DisplayName = "Körd sträcka sedan felkoder rensades",
            Unit = "km",
            Source = Mode01Source + ", PID 0x31",
            ObdPid = 0x31,
            Scale = 1d,
            Minimum = 0d,
            Maximum = 65535d
        },
        new()
        {
            Key = "engine.oil.temperature",
            DisplayName = "Motoroljetemperatur",
            Unit = "°C",
            Source = Mode01Source + ", PID 0x5C",
            ObdPid = 0x5C,
            Scale = 1d,
            Offset = -40d,
            Minimum = -40d,
            Maximum = 215d
        },
        new()
        {
            Key = "engine.load",
            DisplayName = "Beräknad motorbelastning",
            Unit = "%",
            Source = Mode01Source + ", PID 0x04",
            ObdPid = 0x04,
            Scale = 100d / 255d,
            Minimum = 0d,
            Maximum = 100d
        },
        new()
        {
            Key = "fuel.system.status.bank1",
            DisplayName = "Bränslesystemstatus, bank 1",
            Unit = "läge",
            Source = Mode01Source + ", PID 0x03",
            ObdPid = 0x03,
            Decode = ObdPidDecode.LookupByte,
            Minimum = 0d,
            Maximum = 255d
        },
        new()
        {
            Key = "obd.requirements",
            DisplayName = "OBD-krav",
            Unit = "läge",
            Source = Mode01Source + ", PID 0x1C",
            ObdPid = 0x1C,
            Decode = ObdPidDecode.LookupByte,
            Minimum = 0d,
            Maximum = 255d
        },
        new()
        {
            Key = "ambient.air.temperature",
            DisplayName = "Omgivningslufttemperatur",
            Unit = "°C",
            Source = Mode01Source + ", PID 0x46",
            ObdPid = 0x46,
            Scale = 1d,
            Offset = -40d,
            Minimum = -40d,
            Maximum = 215d
        },
        new()
        {
            Key = "fuel.type",
            DisplayName = "Bränsletyp",
            Unit = "typ",
            Source = Mode01Source + ", PID 0x51",
            ObdPid = 0x51,
            Decode = ObdPidDecode.LookupByte,
            Minimum = 0d,
            Maximum = 255d
        }
    ];
}
