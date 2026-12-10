using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.Linq;
using AudiAI.Core.Models;
using AudiAI.Vehicle;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AudiAI.App.Services;

/// <summary>
/// Håller reda på alla kända VAG-fordonprofiler och vilken som är vald.
/// </summary>
public sealed partial class VehicleProfileRegistry : ObservableObject
{
    private VehicleProfileRegistry()
    {
        Profiles = [];
        SelectedProfile = null!;
    }

    public ObservableCollection<VehicleProfile> Profiles { get; }

    [ObservableProperty]
    private VehicleProfile _selectedProfile;

    public static VehicleProfileRegistry CreateDefault()
    {
        var registry = new VehicleProfileRegistry();

        registry.Profiles.Add(AudiA3_8P_Bgu.Create());
        registry.Profiles.Add(VwGolf1K_Apf.Create());
        registry.Profiles.Add(AudiA4B6_Avl.Create());
        registry.Profiles.Add(SeatLeon1M_Ayz.Create());
        registry.Profiles.Add(SkodaOctavia1U_Aee.Create());

        registry.SelectedProfile = registry.Profiles[0]; // A3 8P BGU som default

        return registry;
    }

    public void SelectProfile(string profileKey)
    {
        var match = Profiles.FirstOrDefault(p => p.EngineCode?.Equals(profileKey, StringComparison.OrdinalIgnoreCase) == true
            || p.EngineCode?.Equals(profileKey.Split('-')[^1], StringComparison.OrdinalIgnoreCase) == true
            || (p.Manufacturer + "-" + p.Model + "-" + p.ModelYear + "-" + p.EngineCode).Equals(profileKey, StringComparison.OrdinalIgnoreCase));

        if (match is not null)
        {
            SelectedProfile = match;
        }
    }
}