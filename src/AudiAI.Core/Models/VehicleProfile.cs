namespace AudiAI.Core.Models;

/// <summary>
/// Declarative vehicle profile. Values here are specifications, not measurements.
/// </summary>
public sealed record VehicleProfile
{
    public required string Manufacturer { get; init; }

    public required string Model { get; init; }

    /// <summary>Documented platform of the catalogue profile, when available.</summary>
    public string? Platform { get; init; }

    public required int ModelYear { get; init; }

    public required string Engine { get; init; }

    public required string EngineCode { get; init; }

    public required string FuelType { get; init; }

    public required string Transmission { get; init; }

    /// <summary>VIN when known from documents. Never guessed.</summary>
    public string? Vin { get; init; }

    public IReadOnlyList<SensorDefinition> Sensors { get; init; } = Array.Empty<SensorDefinition>();
}
