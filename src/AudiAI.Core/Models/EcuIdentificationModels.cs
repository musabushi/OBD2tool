namespace AudiAI.Core.Models;

/// <summary>
/// Complete ECU identification from UDS 0x22 ReadDataByIdentifier (DIDs F190-F199).
/// Per ISO 14229-1 / ISO 15031-5. All fields are read-only; unsupported DIDs yield empty string.
/// </summary>
/// <param name="Vin">F190: Vehicle Identification Number (VIN).</param>
/// <param name="Manufacturer">F191: Manufacturer name (e.g., "Volkswagen AG").</param>
/// <param name="EcuSwVersion">F192: ECU software version (short).</param>
/// <param name="SystemName">F193: System name (e.g., "Motorelektronik").</param>
/// <param name="SystemSupplier">F194: System supplier (e.g., "Bosch").</param>
/// <param name="EcuHwVersion">F195: ECU hardware version.</param>
/// <param name="EcuSwVersionDetailed">F196: ECU software version (detailed).</param>
/// <param name="EcuSerial">F197: ECU serial number.</param>
/// <param name="EcuSwDate">F198: ECU software date (YYYY-MM-DD).</param>
/// <param name="EcuHwDate">F199: ECU hardware date (YYYY-MM-DD).</param>
public readonly record struct EcuIdentification(
    string Vin,
    string Manufacturer,
    string EcuSwVersion,
    string SystemName,
    string SystemSupplier,
    string EcuHwVersion,
    string EcuSwVersionDetailed,
    string EcuSerial,
    string EcuSwDate,
    string EcuHwDate);