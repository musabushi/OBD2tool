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
    private readonly DiagnosticWorkspace? _workspace;

    public VehicleViewModel(VehicleProfileRegistry registry, LocalizationService? localization = null,
        DiagnosticWorkspace? workspace = null)
    {
        _registry = registry;
        _workspace = workspace;
        if (_workspace is not null)
        {
            _workspace.IdentityChanged += (_, _) =>
            {
                OnPropertyChanged(nameof(VinText));
                OnPropertyChanged(nameof(IdentitySourceText));
            };
        }
        Text = localization ?? new LocalizationService();
        Sensors = BuildRows();

        Text.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName != "Item[]")
            {
                return;
            }

            OnPropertyChanged(nameof(VinText));
            OnPropertyChanged(nameof(SensorCountText));
            OnPropertyChanged(nameof(IdentitySourceText));
            OnPropertyChanged(nameof(ReadOnlyNotice));
            foreach (var sensor in Sensors)
            {
                sensor.RefreshText();
            }
        };

        _registry.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(VehicleProfileRegistry.SelectedProfile))
            {
                OnPropertyChanged(nameof(Profile));
                OnPropertyChanged(nameof(Title));
                OnPropertyChanged(nameof(Subtitle));
                OnPropertyChanged(nameof(VinText));
                OnPropertyChanged(nameof(PlatformText));
                OnPropertyChanged(nameof(IdentitySourceText));
                OnPropertyChanged(nameof(ReadOnlyNotice));
                Sensors = BuildRows();
                OnPropertyChanged(nameof(SensorCountText));
                OnPropertyChanged(nameof(Sensors));
            }
        };
    }

    public LocalizationService Text { get; }

    public VehicleProfile? Profile => _registry.SelectedProfile;

    [ObservableProperty]
    private IReadOnlyList<SensorRowViewModel> _sensors = [];

    public string Title => Profile is not null
        ? $"{Profile.Manufacturer} {Profile.Model}"
        : Text["Vehicle_NoVehicleTitle"];

    public string Subtitle => Profile is not null
        ? $"{Profile.ModelYear} · {Profile.Engine} ({Profile.EngineCode})"
        : Text["Vehicle_NoVehicleMessage"];

    /// <summary>VIN shown only when the profile actually carries one; never invented.</summary>
    public string VinText => (_workspace?.Identity?.Vin ?? Profile?.Vin) is { Length: > 0 } vin
        ? vin
        : Text["Vehicle_VinNotRead"];

    public string SensorCountText => Text.GetString("Vehicle_SensorCount", Sensors.Count);

    /// <summary>The identity comes from the application profile, not from a vehicle read.</summary>
    public string IdentitySourceText => _workspace?.Identity is { } identity
        ? Text.GetString(identity.IsSimulated ? "VehicleSelection_ConfirmedSimulatedVin" : "VehicleSelection_ConfirmedVin", identity.Method)
        : Text[Profile is null ? "Vehicle_IdentitySelect" : "Vehicle_IdentityProfile"];

    public string ReadOnlyNotice => Profile is not null
        ? Text["Vehicle_ReadOnlyNotice"]
        : Text["Vehicle_SelectNotice"];

    public string PlatformText => Profile?.Platform ?? "—";

    private IReadOnlyList<SensorRowViewModel> BuildRows() =>
        Profile?.Sensors.Select(sensor => new SensorRowViewModel(sensor, Text)).ToList() ?? [];
}

public sealed class SensorRowViewModel : ObservableObject
{
    private readonly LocalizationService _text;

    public SensorRowViewModel(SensorDefinition definition, LocalizationService? localization = null)
    {
        Definition = definition;
        _text = localization ?? new LocalizationService();
    }

    private CultureInfo Culture => _text.CurrentCulture;

    public SensorDefinition Definition { get; }

    public string DisplayName => Definition.DisplayName;

    public string Key => Definition.Key;

    public string Unit => Definition.Unit;

    public string PidText => Definition.ObdPid is { } pid
        ? string.Create(Culture, $"0x{pid:X2}")
        : "–";

    public string Source => Definition.Source;

    public string SupportText => _text["Vehicle_SupportUnverified"];

    public string RangeText
    {
        get
        {
            if (Definition.Minimum is not { } min || Definition.Maximum is not { } max)
            {
                return "–";
            }

            return string.Create(Culture, $"{min:0.##} – {max:0.##} {Definition.Unit}");
        }
    }

    /// <summary>Re-raises the localized members after a language switch.</summary>
    public void RefreshText()
    {
        OnPropertyChanged(nameof(SupportText));
        OnPropertyChanged(nameof(RangeText));
        OnPropertyChanged(nameof(PidText));
    }
}
