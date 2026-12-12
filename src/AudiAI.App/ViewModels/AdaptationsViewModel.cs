using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AudiAI.App.ViewModels;

/// <summary>View model for Adaptations (channel adaptations / basic settings) - placeholder for Phase 8+.</summary>
public sealed partial class AdaptationsViewModel : ObservableObject
{
    public AdaptationsViewModel()
    {
        Ecus =
        [
            new EcuInfo("01 - Motor", "Motorstyrning", true),
            new EcuInfo("02 - Automatväxellåda", "Automatväxellåda", false),
            new EcuInfo("03 - Bromsar", "ABS/ESP", false),
            new EcuInfo("08 - AC/Climatronic", "Klimatanläggning", false),
            new EcuInfo("09 - Centralenhet", "Central elektrisk enhet", false),
            new EcuInfo("15 - Airbag", "Krockkuddar", false),
            new EcuInfo("17 - Instrument", "Kombiinstrument", false),
            new EcuInfo("19 - CAN-gateway", "CAN-gateway", false),
            new EcuInfo("42 - Förardörr", "Förardörr", false),
            new EcuInfo("52 - Passagerardörr", "Passagerardörr", false),
        ];
    }

    public ObservableCollection<EcuInfo> Ecus { get; }

    [ObservableProperty]
    private EcuInfo? selectedEcu;

    partial void OnSelectedEcuChanged(EcuInfo? value)
    {
        if (value is not null)
        {
            LoadChannels(value);
        }
        else
        {
            AvailableChannels.Clear();
        }
    }

    private void LoadChannels(EcuInfo ecu)
    {
        AvailableChannels.Clear();

        // Placeholder channels for demo purposes (read-only)
        if (ecu.Name.StartsWith("01"))
        {
            AvailableChannels.Add(new AdaptationChannel("001", "Tomgångsvarvtal", "800 rpm", "750-900 rpm", false));
            AvailableChannels.Add(new AdaptationChannel("002", "Startspärr", "Aktiv", "Aktiv/Inaktiv", false));
            AvailableChannels.Add(new AdaptationChannel("003", "Start/stopp-funktion", "Aktiv", "Aktiv/Inaktiv", false));
            AvailableChannels.Add(new AdaptationChannel("004", "AC-kompressor", "På vid avfrostning", "På/Av", false));
            AvailableChannels.Add(new AdaptationChannel("005", "Val av drivlina", "Framhjulsdrift", "Fram/Allhjulsdrift", false));
        }
        else
        {
            // Generic channels for other ECUs
            AvailableChannels.Add(new AdaptationChannel("001", "Exempel-kanal 1", "Värde A", "A/B/C", false));
            AvailableChannels.Add(new AdaptationChannel("002", "Exempel-kanal 2", "Värde B", "1/2/3", false));
        }
    }

    public ObservableCollection<AdaptationChannel> AvailableChannels { get; } = [];

    [ObservableProperty]
    private AdaptationChannel? selectedChannel;

    [RelayCommand]
    private async Task ReadAllChannelsAsync()
    {
        // TODO: Implement reading all channels from ECU
        await Task.CompletedTask;
    }

    [RelayCommand]
    private async Task WriteChannelAsync(AdaptationChannel? channel)
    {
        if (channel is null)
        {
            return;
        }
        // Skrivning till ECU är avstängd: denna version är strikt skrivskyddad.
        await Task.CompletedTask;
    }
}

/// <summary>ECU information for adaptations.</summary>
public sealed class EcuInfo
{
    public EcuInfo(string name, string description, bool isAvailable)
    {
        Name = name;
        Description = description;
        IsAvailable = isAvailable;
    }

    public string Name { get; }
    public string Description { get; }
    public bool IsAvailable { get; }
}

/// <summary>An adaptation channel (measuring block / adaptation channel).</summary>
public sealed partial class AdaptationChannel : ObservableObject
{
    public AdaptationChannel(string channel, string description, string currentValue, string range, bool isEditable)
    {
        Channel = channel;
        Description = description;
        CurrentValue = currentValue;
        Range = range;
        IsEditable = isEditable;
    }

    public string Channel { get; }
    public string Description { get; }
    public string CurrentValue { get; set; } = string.Empty;
    public string Range { get; }
    public bool IsEditable { get; }
}
