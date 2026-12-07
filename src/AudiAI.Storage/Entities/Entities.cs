namespace AudiAI.Storage.Entities;

public sealed class VehicleEntity
{
    public int Id { get; set; }

    public string Manufacturer { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public int ModelYear { get; set; }

    public string Engine { get; set; } = string.Empty;

    public string EngineCode { get; set; } = string.Empty;

    public string FuelType { get; set; } = string.Empty;

    public string Transmission { get; set; } = string.Empty;

    public string? Vin { get; set; }

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    public List<EcuEntity> Ecus { get; set; } = [];

    public List<DiagnosticSessionEntity> Sessions { get; set; } = [];

    public List<RepairNoteEntity> RepairNotes { get; set; } = [];
}

public sealed class EcuEntity
{
    public int Id { get; set; }

    public int VehicleId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Address { get; set; }

    public string? PartNumber { get; set; }

    public string? SoftwareVersion { get; set; }

    public string? RawIdentification { get; set; }

    public DateTime IdentifiedUtc { get; set; } = DateTime.UtcNow;
}

public sealed class DiagnosticSessionEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public int VehicleId { get; set; }

    public string InterfaceId { get; set; } = string.Empty;

    public DateTime StartedUtc { get; set; } = DateTime.UtcNow;

    public DateTime? EndedUtc { get; set; }

    public string? Notes { get; set; }

    public List<DtcEntity> Dtcs { get; set; } = [];

    public List<MeasurementEntity> Measurements { get; set; } = [];

    public List<AiAnalysisEntity> AiAnalyses { get; set; } = [];
}

public sealed class DtcEntity
{
    public int Id { get; set; }

    public Guid SessionId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public string? EcuName { get; set; }

    public DateTime DetectedUtc { get; set; } = DateTime.UtcNow;
}

public sealed class MeasurementEntity
{
    public long Id { get; set; }

    public Guid SessionId { get; set; }

    public string SensorKey { get; set; } = string.Empty;

    public double Value { get; set; }

    public string Unit { get; set; } = string.Empty;

    public DateTime RecordedUtc { get; set; } = DateTime.UtcNow;
}

public sealed class AiAnalysisEntity
{
    public int Id { get; set; }

    public Guid SessionId { get; set; }

    public string Provider { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public string Summary { get; set; } = string.Empty;

    public string? Detail { get; set; }

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}

public sealed class RepairNoteEntity
{
    public int Id { get; set; }

    public int VehicleId { get; set; }

    public Guid? SessionId { get; set; }

    public string Text { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}

public sealed class InterfaceEntity
{
    public int Id { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    public string Technology { get; set; } = string.Empty;

    public string Vendor { get; set; } = string.Empty;

    public string? LibraryPath { get; set; }

    public string Bitness { get; set; } = string.Empty;

    public string Availability { get; set; } = string.Empty;

    public DateTime LastSeenUtc { get; set; } = DateTime.UtcNow;
}
