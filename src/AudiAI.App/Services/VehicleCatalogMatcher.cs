using AudiAI.Core.Models;

namespace AudiAI.App.Services;

internal static class VehicleCatalogMatcher
{
    // Audi's manufacturer submission documents WMI and model positions for these families.
    // https://static.nhtsa.gov/nhtsa/downloads/MfrMail/ORG10540.pdf
    internal static IReadOnlyList<VehicleProfile> FindCandidates(string vin, IEnumerable<VehicleProfile> profiles)
    {
        if (!VehicleIdentificationNumber.IsValid(vin))
        {
            return [];
        }

        var exact = profiles.Where(profile => string.Equals(profile.Vin, vin, StringComparison.Ordinal)).ToArray();
        if (exact.Length != 0)
        {
            return exact;
        }

        var model = (vin[..3], vin[6..8], vin[9]) switch
        {
            ("WAU", "8P", '7') => "A3 8P",
            _ => null
        };
        return model is null ? [] : profiles
            .Where(profile => profile.Vin is null && profile.Manufacturer == "Audi" && profile.Model == model && profile.ModelYear == 2007)
            .ToArray();
    }
}
