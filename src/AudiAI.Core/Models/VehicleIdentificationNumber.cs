namespace AudiAI.Core.Models;

public static class VehicleIdentificationNumber
{
    public static bool IsValid(string? vin) => vin is { Length: 17 }
        && vin.All(character => character is >= '0' and <= '9'
            or >= 'A' and <= 'H' or >= 'J' and <= 'N' or 'P' or >= 'R' and <= 'Z');
}
