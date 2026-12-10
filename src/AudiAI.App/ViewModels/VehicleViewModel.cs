using System.Globalization;
using System.Collections.Generic;
using AudiAI.Core.Models;
using AudiAI.App.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AudiAI.App.ViewModels;

public sealed partial class VehicleViewModel : ObservableObject
{
    private readonly VehicleProfileRegistry _registry;

    public VehicleViewModel(VehicleProfileRegistry registry)
    {
        _registry = registry;
        Sensors = registry.SelectedProfile.Sensors.Select(sensor => new SensorRowViewModel(sensor)).ToList();

        _registry.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(VehicleProfileRegistry.SelectedProfile))
            {
                OnPropertyChanged(nameof(Profile));
                OnPropertyChanged(nameof(Title));
                OnPropertyChanged(nameof(Subtitle));
                OnPropertyChanged(nameof(VinText));
                OnPropertyChanged(nameof(SensorCountText));
                Sensors = registry.SelectedProfile.Sensors.Select(sensor => new SensorRowViewModel(sensor)).ToList();
                OnPropertyChanged(nameof(Sensors));
            }
        };
    }

    public VehicleProfile Profile => _registry.SelectedProfile;

    [ObservableProperty]
    private IReadOnlyList<SensorRowViewModel> _sensors = [];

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
