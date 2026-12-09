using System.Text;
using AudiAI.Core.Models;

namespace AudiAI.Vehicle.Vag;

/// <summary>En label-fil som finns i den lokala VCDS-installationen.</summary>
public sealed record VagLabelSummary
{
    /// <summary>Filnamn utan ändelse, t.ex. "06A-906-033-BGU" eller "8P-01".</summary>
    public required string Id { get; init; }

    /// <summary>Full sökväg till .lbl-filen.</summary>
    public required string Path { get; init; }
}

/// <summary>
/// Index över VCDS label-filer (.lbl) i en lokal installation. Täcker alla VAG-märken
/// (Audi, Seat, Skoda, Volkswagen, Bentley, Lamborghini) eftersom filerna är
/// märkesoberoende och namngivna efter chassi eller artikelnummer.
/// </summary>
/// <remarks>
/// Inget label-data ingår i programmet och inget skrivs till installationen. Filerna
/// läses skrivskyddat från användarens egen VCDS-installation och cachas i minnet.
/// Endast okrypterade .lbl kan läsas; .clb är krypterade och hoppas över.
/// </remarks>
public sealed class VagLabelLibrary
{
    private static readonly Encoding LabelEncoding = Encoding.Latin1;
    private static readonly StringComparer IdComparer = StringComparer.OrdinalIgnoreCase;

    private readonly Dictionary<string, VagLabelSource> _byId = new(IdComparer);
    private readonly Dictionary<string, VagLabelFile> _cache = new(IdComparer);
    private readonly object _cacheLock = new();

    public VagLabelLibrary(string directory)
    {
        Directory = directory ?? throw new ArgumentNullException(nameof(directory));
        Index();
    }

    /// <summary>Katalogen som indexerades.</summary>
    public string Directory { get; }

    /// <summary>Antal label-filer som hittades.</summary>
    public int Count => _byId.Count;

    /// <summary>True när katalogen fanns och minst en .lbl hittades.</summary>
    public bool IsAvailable => _byId.Count > 0;

    /// <summary>Alla indexerade filer, sorterade på id.</summary>
    public IReadOnlyList<VagLabelSummary> LabelFiles =>
        _byId.Values
            .Select(source => new VagLabelSummary { Id = source.Id, Path = source.Path })
            .OrderBy(summary => summary.Id, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    /// <summary>
    /// Hittar label-filen för ett ECU-artikelnummer, t.ex. "06A 906 033 BGU" eller
    /// "06A-906-033-BGU". Exakt träff prioriteras; annars första fil med samma
    /// artikelnummer-prefix (t.ex. "06A-906-033-*").
    /// </summary>
    public VagLabelSummary? FindByPartNumber(string partNumber, string? engineCode = null)
    {
        var wanted = Normalize(partNumber);
        if (wanted.Length == 0)
        {
            return null;
        }

        if (engineCode is { Length: > 0 })
        {
            var exact = $"{wanted}-{Normalize(engineCode)}";
            if (_byId.TryGetValue(exact, out var exactSource))
            {
                return ToSummary(exactSource);
            }
        }

        if (_byId.TryGetValue(wanted, out var direct))
        {
            return ToSummary(direct);
        }

        var prefix = wanted + "-";
        return _byId.Values
            .Where(source => source.Id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .OrderBy(source => source.Id, StringComparer.OrdinalIgnoreCase)
            .Select(ToSummary)
            .FirstOrDefault();
    }

    /// <summary>Hittar alla label-filer för ett chassi, t.ex. "8P" (Audi A3 8P).</summary>
    public IReadOnlyList<VagLabelSummary> FindByChassis(string chassis)
    {
        var prefix = Normalize(chassis) + "-";
        if (prefix.Length <= 1)
        {
            return [];
        }

        return _byId.Values
            .Where(source => source.Id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .OrderBy(source => source.Id, StringComparer.OrdinalIgnoreCase)
            .Select(ToSummary)
            .ToArray();
    }

    /// <summary>Läser och tolkar en label-fil. Resultatet cachas per sökväg.</summary>
    public VagLabelFile Load(VagLabelSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);

        lock (_cacheLock)
        {
            if (_cache.TryGetValue(summary.Path, out var cached))
            {
                return cached;
            }
        }

        var text = File.ReadAllText(summary.Path, LabelEncoding);
        var document = VagLabelFileParser.ParseDocument(text);
        var file = new VagLabelFile
        {
            Path = summary.Path,
            Id = summary.Id,
            Groups = document.Groups,
            Redirects = document.Redirects
        };

        lock (_cacheLock)
        {
            _cache[summary.Path] = file;
        }

        return file;
    }

    /// <summary>Bekvämlig genväg: hitta och läs i ett steg. Null om inget hittas.</summary>
    public VagLabelFile? TryLoadByPartNumber(string partNumber, string? engineCode = null)
    {
        var summary = FindByPartNumber(partNumber, engineCode);
        return summary is null ? null : Load(summary);
    }

    /// <summary>Bekvämlig genväg: hitta och läs alla filer för ett chassi.</summary>
    public IReadOnlyList<VagLabelFile> LoadChassis(string chassis) =>
        FindByChassis(chassis).Select(Load).ToArray();

    /// <summary>
    /// Följer omdirigeringar tills en fil med mätblock hittas. Returnerar null när
    /// kedjan slutar i en krypterad .clb-fil eller i en okänd fil.
    /// </summary>
    public VagLabelFile? Resolve(VagLabelFile file, string partNumber, string? engineCode = null) =>
        ResolveCore(file, partNumber, engineCode).File;

    /// <summary>
    /// Hittar och följer omdirigeringar med utgångspunkt i ett chassi, t.ex.
    /// <c>ResolveByChassis("8P", "8P0 907 279 C")</c>. En exakt träff vinner över
    /// enbart prefix, även om prefixfilen ligger först i katalogen.
    /// </summary>
    public VagLabelFile? ResolveByChassis(string chassis, string partNumber, string? engineCode = null)
    {
        VagLabelFile? fallback = null;
        VagLabelFile? best = null;
        var bestStrength = 0;

        foreach (var summary in FindByChassis(chassis))
        {
            var file = Load(summary);
            if (!file.IsRedirectOnly)
            {
                // En chassifil kan innehålla egna block, men den är inte nödvändigtvis
                // rätt för det angivna artikelnumret. Används bara om ingen
                // omdirigering matchar.
                fallback ??= file.Groups.Count > 0 ? file : fallback;
                continue;
            }

            var (resolved, strength) = ResolveCore(file, partNumber, engineCode);
            if (resolved is not null && strength > bestStrength)
            {
                bestStrength = strength;
                best = resolved;
                if (strength >= 2)
                {
                    break;
                }
            }
        }

        return best ?? fallback;
    }

    /// <summary>
    /// Hittar mätblock för ett artikelnummer utan att kräva att numret är ett filnamn.
    /// Provar först filnamn, sedan chassit (om angivet) och genomsöker annars alla
    /// omdirigeringar i katalogen. Högsta matchstyrka vinner; lika starka träffar
    /// avgörs av fil-id så resultatet blir stabilt.
    /// </summary>
    public VagLabelFile? ResolveByPartNumber(string? partNumber, string? engineCode = null, string? chassisHint = null)
    {
        if (string.IsNullOrWhiteSpace(partNumber) && string.IsNullOrWhiteSpace(engineCode))
        {
            return null;
        }

        // 1. Direkt filnamn (exakt id, motorkod eller artikelprefix).
        var direct = FindByPartNumber(partNumber ?? string.Empty, engineCode);
        if (direct is not null)
        {
            var resolvedDirect = Resolve(Load(direct), partNumber ?? string.Empty, engineCode);
            if (resolvedDirect is not null)
            {
                return resolvedDirect;
            }
        }

        // 2. Chassit som snabbväg, om användaren angett ett.
        if (!string.IsNullOrWhiteSpace(chassisHint))
        {
            var byChassis = ResolveByChassis(chassisHint, partNumber ?? string.Empty, engineCode);
            if (byChassis is not null)
            {
                return byChassis;
            }
        }

        // 3. Genomsök alla filers omdirigeringar. Högsta matchstyrka vinner;
        //    lika starka träffar avgörs av fil-id för ett stabilt resultat.
        VagLabelFile? best = null;
        var bestStrength = 0;
        foreach (var source in _byId.Values.OrderBy(source => source.Id, StringComparer.OrdinalIgnoreCase))
        {
            var file = Load(ToSummary(source));
            if (!file.IsRedirectOnly)
            {
                continue;
            }

            var strength = 0;
            foreach (var redirect in file.Redirects)
            {
                if (!redirect.TargetIsReadable)
                {
                    continue;
                }

                strength = Math.Max(strength, redirect.MatchStrength(partNumber, engineCode));
            }

            if (strength > bestStrength)
            {
                bestStrength = strength;
                best = file;
                if (strength >= 2)
                {
                    break;
                }
            }
        }

        return best is null ? null : Resolve(best, partNumber ?? string.Empty, engineCode);
    }

    private (VagLabelFile? File, int Strength) ResolveCore(VagLabelFile file, string partNumber, string? engineCode)
    {
        var visited = new HashSet<string>(IdComparer);
        var current = file;
        var effectiveStrength = int.MaxValue;

        while (visited.Add(current.Id))
        {
            if (current.Groups.Count > 0)
            {
                return (current, effectiveStrength == int.MaxValue ? 2 : effectiveStrength);
            }

            VagLabelRedirect? match = null;
            var bestStrength = 0;
            foreach (var redirect in current.Redirects)
            {
                if (!redirect.TargetIsReadable)
                {
                    continue;
                }

                var strength = redirect.MatchStrength(partNumber, engineCode);
                if (strength > bestStrength)
                {
                    bestStrength = strength;
                    match = redirect;
                }
            }

            if (match is null || !_byId.TryGetValue(match.TargetId, out var target))
            {
                return (null, 0);
            }

            effectiveStrength = Math.Min(effectiveStrength, bestStrength);
            current = Load(ToSummary(target));
        }

        return (null, 0);
    }

    private void Index()
    {
        if (!System.IO.Directory.Exists(Directory))
        {
            return;
        }

        foreach (var path in System.IO.Directory.EnumerateFiles(Directory, "*.lbl", SearchOption.TopDirectoryOnly))
        {
            var id = Path.GetFileNameWithoutExtension(path);
            if (id.Length == 0)
            {
                continue;
            }

            _byId[id] = new VagLabelSource { Id = id, Path = path };
        }
    }

    private static VagLabelSummary ToSummary(VagLabelSource source) =>
        new() { Id = source.Id, Path = source.Path };

    private static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length + 4);
        var lastWasSeparator = true;

        foreach (var character in value.Trim().ToUpperInvariant())
        {
            if (char.IsLetterOrDigit(character))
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

    private sealed record VagLabelSource
    {
        public required string Id { get; init; }

        public required string Path { get; init; }
    }
}
