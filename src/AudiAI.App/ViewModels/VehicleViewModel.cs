using System.Globalization;
using AudiAI.Core.Models;

namespace AudiAI.App.ViewModels;

public sealed class VehicleViewModel
{
    public VehicleViewModel(VehicleProfile profile)
    {
        Profile = profile;
        Sensors = profile.Sensors.Select(sensor => new SensorRowViewModel(sensor)).ToList();
    }

    public VehicleProfile Profile { get; }

    public IReadOnlyList<SensorRowViewModel> Sensors { get; }

    public string Title => $"{Profile.Manufacturer} {Profile.Model}";

    public string Subtitle => $"{Profile.ModelYear} · {Profile.Engine} ({Profile.EngineCode})";

    public string VinText => string.IsNullOrWhiteSpace(Profile.Vin) ? "Inte läst från fordon" : Profile.Vin;

    public string SensorCountText => $"{Sensors.Count} sensordefinitioner";
}

public sealed class SensorRowViewModel
{
    private static readonly CultureInfo Swedish = CultureInfo.GetCultureInfo("sv-SE");

    public SensorRowViewModel(SensorDefinition definition) => Definition = definition;

    public SensorDefinition Definition { get; }

    public string DisplayName => Definition.DisplayName;

    public string Key => Definition.Key;

    public string Unit => Definition.Unit;

    public string PidText => Definition.ObdPid is { } pid
        ? string.Create(Swedish, $"0x{pid:X2}")
        : "–";

    public string Source => Definition.Source;

    public string SupportText => "Ej verifierat";

    public string RangeText
    {
        get
        {
            if (Definition.Minimum is not { } min || Definition.Maximum is not { } max)
            {
                return "–";
            }

            return string.Create(Swedish, $"{min:0.##} – {max:0.##} {Definition.Unit}");
        }
    }
}
