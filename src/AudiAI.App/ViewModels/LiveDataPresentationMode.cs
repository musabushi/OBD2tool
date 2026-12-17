namespace AudiAI.App.ViewModels;

/// <summary>
/// Presentation mode for the Live Data page.
/// </summary>
public enum LiveDataPresentationMode
{
    /// <summary>Virtualized DataGrid with Sensor, Value, Unit, Status columns.</summary>
    Table,

    /// <summary>WrapPanel of sensor cards (default).</summary>
    Cards,

    /// <summary>Three gauges: RPM, Coolant, Voltage.</summary>
    Instruments,

    /// <summary>Telemetry chart with multi-axis and sensor search.</summary>
    Graph
}