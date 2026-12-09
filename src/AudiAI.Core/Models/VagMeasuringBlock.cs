using System.Text.RegularExpressions;

namespace AudiAI.Core.Models;

/// <summary>
/// Ett fält i ett VAG-mätblock (field 1–4). Namn och komponentreferens kommer från
/// en label-fil, t.ex. "Engine Speed" / "G28". <see cref="RangeText"/> är den text
/// som tillverkaren anger som område/specifikation — den är beskrivande, inte en
/// byte-till-värde-formel.
/// </summary>
public sealed record VagMeasuringBlockField
{
    /// <summary>Fältnummer 1–4.</summary>
    public required int Index { get; init; }

    /// <summary>Fältets rubrik, t.ex. "Coolant Temperature".</summary>
    public required string Title { get; init; }

    /// <summary>Komponentreferens om den finns, t.ex. "G28" eller "Terminal 30".</summary>
    public string? Component { get; init; }

    /// <summary>Område/specifikation som text, t.ex. "Range: 0...6500 RPM".</summary>
    public string? RangeText { get; init; }

    /// <summary>Rubrik och komponent sammanslagna för visning.</summary>
    public string DisplayName => string.IsNullOrWhiteSpace(Component)
        ? Title
        : $"{Title} ({Component})";
}

/// <summary>
/// Ett VAG-mätblock (group 001–255). Definierar vilka fyra fält gruppen innehåller.
/// </summary>
public sealed record VagMeasuringBlockGroup
{
    /// <summary>Gruppnummer, 1–255.</summary>
    public required int Number { get; init; }

    /// <summary>Gruppens namn, t.ex. "General".</summary>
    public required string Name { get; init; }

    /// <summary>Fält 1–4 i nummerordning.</summary>
    public required IReadOnlyList<VagMeasuringBlockField> Fields { get; init; }

    /// <summary>Visningsrubrik, t.ex. "001 – General".</summary>
    public string DisplayName => $"{Number:D3} – {Name}";
}

/// <summary>
/// Omdirigering i en VCDS label-fil: en chassifil pekar ut vilken label-fil som gäller
/// för ett visst artikelnummer, t.ex. <c>REDIRECT,8P0-907-279-23-H.LBL,8P0-907-279-C</c>.
/// Artikelnummerfältet kan innehålla flera kommaseparerade värden och jokertecknet
/// <c>?</c>, t.ex. <c>H,T,AA</c> eller <c>02E-300-01?-???</c>.
/// </summary>
public sealed record VagLabelRedirect
{
    /// <summary>Målfilens id utan ändelse, t.ex. "8P0-907-279-23-H".</summary>
    public required string TargetId { get; init; }

    /// <summary>
    /// Artikelnummer som omdirigeringen gäller, ordagrant som i filen. Kan innehålla
    /// kommatecken (flera nummer) och <c>?</c> (en valfri teckenposition).
    /// </summary>
    public required string PartNumber { get; init; }

    /// <summary>
    /// False när målet är en krypterad .clb-fil, som inte kan läsas utan VCDS.
    /// </summary>
    public bool TargetIsReadable { get; init; } = true;

    /// <summary>
    /// True om omdirigeringen gäller det angivna artikelnumret (eller motor-/växellådskoden).
    /// </summary>
    public bool MatchesPartNumber(string? partNumber, string? engineCode = null) =>
        MatchStrength(partNumber, engineCode) > 0;

    /// <summary>
    /// Hur säkert omdirigeringen matchar: 2 = exakt/entydig träff, 1 = bara prefix,
    /// 0 = ingen träff. En exakt indexbokstav vinner alltid över ett artikelprefix.
    /// </summary>
    public int MatchStrength(string? partNumber, string? engineCode = null)
    {
        var normalizedPart = Normalize(partNumber);
        var normalizedEngine = Normalize(engineCode);

        if (normalizedPart.Length == 0 && normalizedEngine.Length == 0)
        {
            return 0;
        }

        var best = 0;

        foreach (var rawToken in PartNumber.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var token = Normalize(rawToken);
            if (token.Length == 0)
            {
                continue;
            }

            if (token.Contains('-', StringComparison.Ordinal))
            {
                if (string.Equals(token, normalizedPart, StringComparison.OrdinalIgnoreCase))
                {
                    return 2;
                }

                if (normalizedEngine.Length > 0
                    && token.EndsWith("-" + normalizedEngine, StringComparison.OrdinalIgnoreCase))
                {
                    return 2;
                }

                if (normalizedPart.Length > 0 && WildcardMatch(token, normalizedPart))
                {
                    // Längre eller lika lång token = specifik; kortare = bara prefix.
                    best = Math.Max(best, token.Length >= normalizedPart.Length ? 2 : 1);
                }
            }
            else if (token.Length <= 4)
            {
                // Kort token = motor-/växellådskod eller indexbokstav.
                if (normalizedEngine.Length > 0 && string.Equals(token, normalizedEngine, StringComparison.OrdinalIgnoreCase))
                {
                    return 2;
                }

                if (normalizedPart.Length > 0 && EndsWithSegment(normalizedPart, token))
                {
                    return 2;
                }
            }
        }

        return best;
    }

    private static bool WildcardMatch(string pattern, string value)
    {
        var regex = "^" + Regex.Escape(pattern).Replace("\\?", ".", StringComparison.Ordinal) + "($|-)";
        return Regex.IsMatch(value, regex, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private static bool EndsWithSegment(string value, string segment) =>
        string.Equals(value, segment, StringComparison.OrdinalIgnoreCase)
        || value.EndsWith("-" + segment, StringComparison.OrdinalIgnoreCase);

    private static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var builder = new System.Text.StringBuilder(value.Length + 4);
        var lastWasSeparator = true;

        foreach (var character in value.Trim().ToUpperInvariant())
        {
            if (char.IsLetterOrDigit(character) || character == '?')
            {
                builder.Append(character);
                lastWasSeparator = false;
            }
            else if (!lastWasSeparator)
            {
                builder.Append('-');
                lastWasSeparator = true;
            }
        }

        return builder.ToString().Trim('-');
    }
}

/// <summary>
/// En label-fil från en lokal VCDS-installation. Innehållet ägs av Ross-Tech och
/// läses endast från användarens egen installation; inget data kopieras in i programmet.
/// </summary>
public sealed record VagLabelFile
{
    /// <summary>Full sökväg till .lbl-filen.</summary>
    public required string Path { get; init; }

    /// <summary>Filnamn utan ändelse, t.ex. "06A-906-033-BGU" eller "8P-09".</summary>
    public required string Id { get; init; }

    /// <summary>Mätblock i filen, sorterade på gruppnummer. Tom för rena redirect-filer.</summary>
    public required IReadOnlyList<VagMeasuringBlockGroup> Groups { get; init; }

    /// <summary>Omdirigeringar till andra label-filer.</summary>
    public IReadOnlyList<VagLabelRedirect> Redirects { get; init; } = [];

    /// <summary>True när filen bara pekar vidare till andra label-filer.</summary>
    public bool IsRedirectOnly => Groups.Count == 0 && Redirects.Count > 0;
}
