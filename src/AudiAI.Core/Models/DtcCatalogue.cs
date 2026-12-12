using System.Collections.Generic;

namespace AudiAI.Core.Models;

/// <summary>
/// Swedish lookup for OBD-II DTC codes (P-codes).
/// Covers the most common ~200 P-codes for European vehicles.
/// </summary>
public static class DtcCatalogue
{
    private static readonly Dictionary<string, string> _map = new(StringComparer.OrdinalIgnoreCase)
    {
        // Fuel & Air Metering
        { "P0100", "Luftmassa-/luftflödeskrets (MAF) - fel" },
        { "P0101", "Luftmassa-/luftflödeskrets (MAF) - intervall/prestanda" },
        { "P0102", "Luftmassa-/luftflödeskrets (MAF) - lågt inmatat värde" },
        { "P0103", "Luftmassa-/luftflödeskrets (MAF) - högt inmatat värde" },
        { "P0104", "Luftmassa-/luftflödeskrets (MAF) - intermittent" },
        { "P0110", "Insugslufttemperaturkrets (IAT) - fel" },
        { "P0111", "Insugslufttemperaturkrets (IAT) - intervall/prestanda" },
        { "P0112", "Insugslufttemperaturkrets (IAT) - lågt inmatat värde" },
        { "P0113", "Insugslufttemperaturkrets (IAT) - högt inmatat värde" },
        { "P0115", "Kylvätsketemperaturkrets (ECT) - fel" },
        { "P0116", "Kylvätsketemperaturkrets (ECT) - intervall/prestanda" },
        { "P0117", "Kylvätsketemperaturkrets (ECT) - lågt inmatat värde" },
        { "P0118", "Kylvätsketemperaturkrets (ECT) - högt inmatat värde" },
        { "P0120", "Gasspjällslägekrets (TPS) - fel" },
        { "P0121", "Gasspjällslägekrets (TPS) - intervall/prestanda" },
        { "P0122", "Gasspjällslägekrets (TPS) - lågt inmatat värde" },
        { "P0123", "Gasspjällslägekrets (TPS) - högt inmatat värde" },
        { "P0130", "Lambdasondkrets (bank 1, sensor 1) - fel" },
        { "P0131", "Lambdasondkrets (bank 1, sensor 1) - lågt spänning" },
        { "P0132", "Lambdasondkrets (bank 1, sensor 1) - högt spänning" },
        { "P0133", "Lambdasondkrets (bank 1, sensor 1) - långsam respons" },
        { "P0134", "Lambdasondkrets (bank 1, sensor 1) - ingen aktivitet" },
        { "P0135", "Lambdasonduppvärmning (bank 1, sensor 1) - fel" },
        { "P0136", "Lambdasondkrets (bank 1, sensor 2) - fel" },
        { "P0137", "Lambdasondkrets (bank 1, sensor 2) - lågt spänning" },
        { "P0138", "Lambdasondkrets (bank 1, sensor 2) - högt spänning" },
        { "P0140", "Lambdasondkrets (bank 1, sensor 2) - ingen aktivitet" },
        { "P0141", "Lambdasonduppvärmning (bank 1, sensor 2) - fel" },
        { "P0170", "Bränsletrim (bank 1) - fel" },
        { "P0171", "System för fattig/rik på bank 1" },
        { "P0172", "System för rik på bank 1" },
        { "P0173", "Bränsletrim (bank 2) - fel" },
        { "P0174", "System för fattig/rik på bank 2" },
        { "P0175", "System för rik på bank 2" },

        // Ignition & Misfire
        { "P0300", "Förbränningsfel (misfire) - slumpmässigt upptäckt" },
        { "P0301", "Förbränningsfel cylinder 1 (misfire)" },
        { "P0302", "Förbränningsfel cylinder 2 (misfire)" },
        { "P0303", "Förbränningsfel cylinder 3 (misfire)" },
        { "P0304", "Förbränningsfel cylinder 4 (misfire)" },
        { "P0305", "Förbränningsfel cylinder 5 (misfire)" },
        { "P0306", "Förbränningsfel cylinder 6 (misfire)" },
        { "P0307", "Förbränningsfel cylinder 7 (misfire)" },
        { "P0308", "Förbränningsfel cylinder 8 (misfire)" },
        { "P0310", "Förbränningsfel cylinder 10 (misfire)" },
        { "P0311", "Förbränningsfel cylinder 11 (misfire)" },
        { "P0312", "Förbränningsfel cylinder 12 (misfire)" },
        { "P0320", "Tändförställningskrets - fel" },
        { "P0325", "Knacksensorkrets (bank 1) - fel" },
        { "P0326", "Knacksensorkrets (bank 1) - intervall/prestanda" },
        { "P0327", "Knacksensorkrets (bank 1) - lågt inmatat värde" },
        { "P0328", "Knacksensorkrets (bank 1) - högt inmatat värde" },
        { "P0335", "Kurbelvågssensorkrets (CKP) - fel" },
        { "P0336", "Kurbelvågssensorkrets (CKP) - intervall/prestanda" },
        { "P0340", "Kamvågssensorkrets (CMP) - fel" },
        { "P0341", "Kamvågssensorkrets (CMP) - intervall/prestanda" },

        // Emissions
        { "P0400", "EGR-flöde - fel" },
        { "P0401", "EGR-flöde - otillräckligt" },
        { "P0402", "EGR-flöde - överskridande" },
        { "P0403", "EGR-kontrollkrets - fel" },
        { "P0404", "EGR-kontrollkrets - intervall/prestanda" },
        { "P0405", "EGR-lägekrets - lågt inmatat värde" },
        { "P0406", "EGR-lägekrets - högt inmatat värde" },
        { "P0420", "Katalysator effektivitet under gräns (bank 1)" },
        { "P0421", "Katalysator uppvärmning effektivitet under gräns (bank 1)" },
        { "P0430", "Katalysator effektivitet under gräns (bank 2)" },
        { "P0440", "Avdunstrningsystem (EVAP) - läckage" },
        { "P0441", "Avdunstrningsystem (EVAP) - felaktigt purgeringsflöde" },
        { "P0442", "Avdunstrningsystem (EVAP) - lätt läckage" },
        { "P0443", "EVAP-purgeringsventilkrets - fel" },
        { "P0444", "EVAP-purgeringsventilkrets - öppen" },
        { "P0445", "EVAP-purgeringsventilkrets - kortsluten" },
        { "P0446", "EVAP-ventilkrets - fel" },
        { "P0447", "EVAP-ventilkrets - öppen" },
        { "P0448", "EVAP-ventilkrets - kortsluten" },
        { "P0449", "EVAP-ventilkrets - intermittet" },
        { "P0450", "EVAP-tryckkretssensor - fel" },
        { "P0451", "EVAP-tryckkretssensor - intervall/prestanda" },
        { "P0452", "EVAP-tryckkretssensor - lågt inmatat värde" },
        { "P0453", "EVAP-tryckkretssensor - högt inmatat värde" },
        { "P0455", "Avdunstrningsystem (EVAP) - grovt läckage" },
        { "P0456", "Avdunstrningsystem (EVAP) - mycket litet läckage" },

        // Vehicle Speed & Idle
        { "P0500", "Fordonhastighetssensor (VSS) - fel" },
        { "P0501", "Fordonhastighetssensor (VSS) - intervall/prestanda" },
        { "P0505", "Förflödeskontrollsystem - fel" },
        { "P0506", "Förflödeskontrollsystem - RPM lägre än förväntat" },
        { "P0507", "Förflödeskontrollsystem - RPM högre än förväntat" },
        { "P0510", "Gasspjällslägekrets - fel" },
        { "P0511", "Förflödeskontrollkrets - fel" },

        // Computer & Outputs
        { "P0600", "Seriell kommunikationslänk - fel" },
        { "P0601", "Intern minneskontroll - fel" },
        { "P0602", "Programmeringsfel i kontrollmodul" },
        { "P0603", "KAM-minne (Keep Alive Memory) - fel" },
        { "P0604", "Intern RAM-kontroll - fel" },
        { "P0605", "Intern ROM-kontroll - fel" },
        { "P0606", "Processor/ECU - fel" },
        { "P0607", "Prestanda övervakning - fel" },
        { "P0608", "Styrkrets för köra/Traction - fel" },
        { "P0609", "VSS-utgang - fel" },
        { "P0610", "Alternativt fordon/förargränssnitt - fel" },
        { "P0615", "Startmotorkrets - fel" },
        { "P0616", "Startmotorkrets - lågt spänning" },
        { "P0617", "Startmotorkrets - högt spänning" },

        // Transmission
        { "P0700", "Växellådekontrollsystem - fel" },
        { "P0701", "Växellådekontrollsystem - intervall/prestanda" },
        { "P0705", "Växellägeskretssensor (PRNDL) - fel" },
        { "P0706", "Växellägeskretssensor (PRNDL) - intervall/prestanda" },
        { "P0710", "Växellådetemperatursensor - fel" },
        { "P0715", "Turbinshastighetssensor - fel" },
        { "P0720", "Utgående hastighetssensor - fel" },
        { "P0730", "Felaktig växelöversättning" },
        { "P0731", "Felaktig växelöversättning 1:a växeln" },
        { "P0732", "Felaktig växelöversättning 2:a växeln" },
        { "P0733", "Felaktig växelöversättning 3:e växeln" },
        { "P0734", "Felaktig växelöversättning 4:e växeln" },
        { "P0740", "Låsningskopplingskrets (TCC) - fel" },
        { "P0741", "Låsningskopplingskrets (TCC) - prestanda" },
        { "P0742", "Låsningskopplingskrets (TCC) - fast i läge" },
        { "P0743", "Låsningskopplingskrets (TCC) - elektrisk" },
        { "P0744", "Låsningskopplingskrets (TCC) - intermittent" },
        { "P0750", "Växellådeventil A - fel" },
        { "P0751", "Växellådeventil A - prestanda/fast" },
        { "P0752", "Växellådeventil A - fast öppen" },
        { "P0753", "Växellådeventil A - elektrisk" },
        { "P0755", "Växellådeventil B - fel" },
        { "P0756", "Växellådeventil B - prestanda/fast" },
        { "P0757", "Växellådeventil B - fast öppen" },
        { "P0758", "Växellådeventil B - elektrisk" },

        // Additional common codes
        { "P1101", "MAF-sensor - intervall/prestanda" },
        { "P1102", "MAF-sensor - intermittet" },
        { "P1103", "MAF-sensor - högt inmatat värde" },
        { "P1104", "MAF-sensor - lågt inmatat värde" },
        { "P1105", "MAP-sensor - intervall/prestanda" },
        { "P1106", "MAP-sensor - högt inmatat värde" },
        { "P1107", "MAP-sensor - lågt inmatat värde" },
        { "P1108", "BARO-sensor - intervall/prestanda" },
        { "P1109", "BARO-sensor - högt inmatat värde" },
        { "P1110", "BARO-sensor - lågt inmatat värde" },
        { "P1111", "Intake Air Temperature (IAT) - intervall/prestanda" },
        { "P1112", "IAT-sensor - högt inmatat värde" },
        { "P1113", "IAT-sensor - lågt inmatat värde" },
        { "P1114", "ECT-sensor - intervall/prestanda" },
        { "P1115", "ECT-sensor - högt inmatat värde" },
        { "P1116", "ECT-sensor - lågt inmatat värde" },
        { "P1117", "TTS-sensor - intervall/prestanda" },
        { "P1118", "TTS-sensor - högt inmatat värde" },
        { "P1119", "TTS-sensor - lågt inmatat värde" },
        { "P1120", "TPS-sensor - intervall/prestanda" },
        { "P1121", "TPS-sensor - högt inmatat värde" },
        { "P1122", "TPS-sensor - lågt inmatat värde" },
        { "P1123", "TPS-sensor - intermittet" },
        { "P1124", "TPS-sensor - öppen krets" },
        { "P1125", "TPS-sensor - kortsluten" },
        { "P1126", "TPS-sensor - intermittet" },
        { "P1127", "TPS-sensor - inte kalibrerad" },
        { "P1128", "Långtidsbränsletrim bank 1 - fattig" },
        { "P1129", "Långtidsbränsletrim bank 1 - rik" },
        { "P1130", "Långtidsbränsletrim bank 2 - fattig" },
        { "P1131", "Långtidsbränsletrim bank 2 - rik" },
    };

    /// <summary>
    /// Looks up a Swedish description for a DTC code.
    /// </summary>
    /// <param name="code">DTC code (e.g., "P0171", "p0171"). Case-insensitive.</param>
    /// <returns>Swedish description, or "Okänd felkod" if not found.</    /// </returns>
    public static string Lookup(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return "Okänd felkod";
        }

        var normalized = code.Trim().ToUpperInvariant();
        return _map.TryGetValue(normalized, out var desc) ? desc : "Okänd felkod";
    }
}