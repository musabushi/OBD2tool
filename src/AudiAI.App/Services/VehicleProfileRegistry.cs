using System.Collections.ObjectModel;
using AudiAI.Core.Models;
using AudiAI.Vehicle;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AudiAI.App.Services;

public sealed partial class VehicleProfileRegistry : ObservableObject
{
    private readonly ObservableCollection<VehicleProfile> _profiles = [];
    private readonly Dictionary<string, VehicleProfile> _byId = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<VehicleProfile, string> _ids = new(ReferenceEqualityComparer.Instance);

    private VehicleProfileRegistry() => Profiles = new(_profiles);

    public ReadOnlyObservableCollection<VehicleProfile> Profiles { get; }

    [ObservableProperty]
    private VehicleProfile? _selectedProfile;

    public static VehicleProfileRegistry CreateDefault()
    {
        var registry = new VehicleProfileRegistry();
        registry.Register("audi-a3-8p-2007-bgu", AudiA3_8P_Bgu.Create());
        registry.Register("audi-a3-8p-2007-bse", AudiA3_8P_Bse.Create());
        registry.Register("vw-golf-1k-2003-apf", VwGolf1K_Apf.Create());
        registry.Register("audi-a4-b6-2001-avl", AudiA4B6_Avl.Create());
        registry.Register("seat-leon-1m", SeatLeon1M_Ayz.Create());
        registry.Register("skoda-octavia-1u", SkodaOctavia1U_Aee.Create());
        return registry;
    }

    internal void Register(string profileId, VehicleProfile profile)
    {
        if (_ids.ContainsKey(profile))
        {
            throw new ArgumentException("The profile is already registered.", nameof(profile));
        }

        _byId.Add(profileId, profile);
        _ids.Add(profile, profileId);
        _profiles.Add(profile);
    }

    public bool TrySelect(string profileId)
    {
        if (!_byId.TryGetValue(profileId, out var profile))
        {
            return false;
        }

        SelectedProfile = profile;
        return true;
    }

    internal bool TrySelect(VehicleProfile profile) =>
        _ids.TryGetValue(profile, out var profileId) && TrySelect(profileId);

    public void SelectProfile(string profileKey)
    {
        if (TrySelect(profileKey))
        {
            return;
        }

        // Compatibility for callers using historical engine-code aliases.
        var engineCode = profileKey.Split('-')[^1];
        var possible = _profiles.Where(profile =>
            string.Equals(profile.EngineCode, engineCode, StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        if (possible.Length == 1)
        {
            TrySelect(possible[0]);
        }
    }
}
