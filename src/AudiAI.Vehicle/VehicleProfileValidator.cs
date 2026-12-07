using AudiAI.Core.Models;

namespace AudiAI.Vehicle;

/// <summary>
/// Structural validation of a vehicle profile. It checks completeness and internal consistency,
/// not whether the vehicle supports a PID - that can only come from the vehicle itself.
/// </summary>
public static class VehicleProfileValidator
{
    public static IReadOnlyList<string> Validate(VehicleProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        var errors = new List<string>();

        Require(profile.Manufacturer, nameof(profile.Manufacturer), errors);
        Require(profile.Model, nameof(profile.Model), errors);
        Require(profile.Engine, nameof(profile.Engine), errors);
        Require(profile.EngineCode, nameof(profile.EngineCode), errors);
        Require(profile.FuelType, nameof(profile.FuelType), errors);
        Require(profile.Transmission, nameof(profile.Transmission), errors);

        if (profile.ModelYear is < 1950 or > 2100)
        {
            errors.Add($"ModelYear {profile.ModelYear} ligger utanför rimligt intervall 1950-2100.");
        }

        if (profile.Sensors.Count == 0)
        {
            errors.Add("Profilen saknar sensordefinitioner.");
        }

        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var sensor in profile.Sensors)
        {
            if (!seenKeys.Add(sensor.Key))
            {
                errors.Add($"Dubblerad sensornyckel: {sensor.Key}.");
            }

            Require(sensor.Key, "Sensor.Key", errors);
            Require(sensor.DisplayName, $"Sensor[{sensor.Key}].DisplayName", errors);
            Require(sensor.Unit, $"Sensor[{sensor.Key}].Unit", errors);
            Require(sensor.Source, $"Sensor[{sensor.Key}].Source", errors);

            if (sensor.ObdPid is < 0 or > 0xFF)
            {
                errors.Add($"Sensor[{sensor.Key}] har ett OBD-PID utanför 0x00-0xFF.");
            }

            if (sensor.Scale == 0d)
            {
                errors.Add($"Sensor[{sensor.Key}] har skalfaktor 0.");
            }

            if (sensor.Minimum is { } min && sensor.Maximum is { } max && min >= max)
            {
                errors.Add($"Sensor[{sensor.Key}] har Minimum >= Maximum.");
            }
        }

        if (profile.Vin is { Length: > 0 } vin && vin.Length != 17)
        {
            errors.Add("VIN måste vara exakt 17 tecken när det anges.");
        }

        return errors;
    }

    private static void Require(string? value, string field, ICollection<string> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors.Add($"{field} får inte vara tomt.");
        }
    }
}
