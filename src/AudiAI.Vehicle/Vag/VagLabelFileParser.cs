using System.Globalization;
using System.Text.RegularExpressions;
using AudiAI.Core.Models;

namespace AudiAI.Vehicle.Vag;

/// <summary>
/// Tolkare för VCDS label-filer (.lbl). Formatet är radbaserat:
/// <code>
/// ; kommentar
/// 001,0,General
/// 001,1,Engine Speed,(G28),Range: 0...6500 RPM\nSpecification (Idle): 620...750 RPM
/// REDIRECT,8P0-907-279-23-H.LBL,8P0-907-279-C
/// </code>
/// Fält 0 är gruppens namn, fält 1–4 är mätfälten. Kolumn 3 och 4 bygger tillsammans
/// rubriken, och en komponentreferens som "(G62)" bryts ut. Rader som börjar med
/// <c>A</c> är adaptationskanaler och hoppas över. Tolkaren är ren och rör inga filer.
/// </summary>
public static partial class VagLabelFileParser
{
    private const int GroupFieldIndex = 0;
    private const int MaxFieldIndex = 4;
    private const int MinGroupNumber = 1;
    private const int MaxGroupNumber = 255;
    private const string RedirectKeyword = "REDIRECT";

    /// <summary>Tolkar innehållet i en label-fil (mätblock och omdirigeringar).</summary>
    public static VagLabelDocument ParseDocument(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new VagLabelDocument([], []);
        }

        var groups = new Dictionary<int, (string Name, Dictionary<int, VagMeasuringBlockField> Fields)>();
        var redirects = new List<VagLabelRedirect>();

        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r').Trim();
            if (line.Length == 0 || line[0] == ';')
            {
                continue;
            }

            if (line.StartsWith(RedirectKeyword, StringComparison.OrdinalIgnoreCase))
            {
                var redirect = ParseRedirect(line);
                if (redirect is not null)
                {
                    redirects.Add(redirect);
                }

                continue;
            }

            // Endast mätblock: "NNN,F,...". Adaptationskanaler ("A999,...") och
            // annan metadata har annan form och hoppas över.
            if (line[0] is < '0' or > '9')
            {
                continue;
            }

            var parts = line.Split(',', 5);
            if (parts.Length < 3)
            {
                continue;
            }

            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var groupNumber)
                || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var fieldIndex))
            {
                continue;
            }

            if (groupNumber is < MinGroupNumber or > MaxGroupNumber)
            {
                continue;
            }

            if (fieldIndex == GroupFieldIndex)
            {
                if (!groups.TryGetValue(groupNumber, out var existing))
                {
                    existing = (string.Empty, new Dictionary<int, VagMeasuringBlockField>());
                }

                groups[groupNumber] = (Clean(parts[2]), existing.Fields);
                continue;
            }

            if (fieldIndex is < 1 or > MaxFieldIndex)
            {
                continue;
            }

            if (!groups.TryGetValue(groupNumber, out var entry))
            {
                entry = (string.Empty, new Dictionary<int, VagMeasuringBlockField>());
                groups[groupNumber] = entry;
            }

            var firstColumn = Clean(parts[2]);
            var secondColumn = parts.Length > 3 ? Clean(parts[3]) : string.Empty;
            var range = parts.Length > 4 ? Clean(parts[4]) : string.Empty;
            var (title, component) = SplitTitleAndComponent(firstColumn, secondColumn);

            entry.Fields[fieldIndex] = new VagMeasuringBlockField
            {
                Index = fieldIndex,
                Title = title,
                Component = component,
                RangeText = range.Length == 0 ? null : range
            };
        }

        var parsedGroups = groups
            .OrderBy(pair => pair.Key)
            .Select(pair => new VagMeasuringBlockGroup
            {
                Number = pair.Key,
                Name = pair.Value.Name.Length == 0 ? $"Grupp {pair.Key:D3}" : pair.Value.Name,
                Fields = pair.Value.Fields
                    .OrderBy(field => field.Key)
                    .Select(field => field.Value)
                    .ToArray()
            })
            .ToArray();

        return new VagLabelDocument(parsedGroups, redirects);
    }

    /// <summary>Tolkar bara mätblocken.</summary>
    public static IReadOnlyList<VagMeasuringBlockGroup> Parse(string? text) =>
        ParseDocument(text).Groups;

    private static VagLabelRedirect? ParseRedirect(string line)
    {
        var parts = line.Split(',', 3);
        if (parts.Length < 3)
        {
            return null;
        }

        var target = parts[1].Trim();
        var partNumber = parts[2];

        var commentIndex = partNumber.IndexOf(';', StringComparison.Ordinal);
        if (commentIndex >= 0)
        {
            partNumber = partNumber[..commentIndex];
        }

        partNumber = partNumber.Trim();
        if (partNumber.Length == 0)
        {
            return null;
        }

        // .lbl kan läsas direkt; .clb är krypterad och kräver VCDS för att avkoda.
        var isReadable = target.EndsWith(".lbl", StringComparison.OrdinalIgnoreCase);
        var isEncrypted = target.EndsWith(".clb", StringComparison.OrdinalIgnoreCase);
        if (!isReadable && !isEncrypted)
        {
            return null;
        }

        var targetId = target[..^4].Trim();
        if (targetId.Length == 0)
        {
            return null;
        }

        return new VagLabelRedirect
        {
            TargetId = targetId,
            PartNumber = partNumber,
            TargetIsReadable = isReadable
        };
    }

    /// <summary>
    /// Bygger rubrik och komponent av de två textkolumnerna. Parenteser i slutet av en
    /// kolumn är en komponentreferens: "Coolant" + "Temperature (G62)" blir
    /// "Coolant Temperature" med komponenten "G62".
    /// </summary>
    private static (string Title, string? Component) SplitTitleAndComponent(string first, string second)
    {
        if (second.Length == 0)
        {
            return SplitSingle(first);
        }

        var match = TrailingParentheses().Match(second);
        if (match.Success)
        {
            var title = Join(first, match.Groups[1].Value);
            return (title, match.Groups[2].Value.Trim());
        }

        if (first.Length == 0)
        {
            return SplitSingle(second);
        }

        return (Join(first, second), null);
    }

    private static (string Title, string? Component) SplitSingle(string value)
    {
        var match = TrailingParentheses().Match(value);
        return match.Success
            ? (match.Groups[1].Value.Trim(), match.Groups[2].Value.Trim())
            : (value, null);
    }

    private static string Join(string first, string second)
    {
        if (first.Length == 0)
        {
            return second.Trim();
        }

        if (second.Length == 0)
        {
            return first;
        }

        return $"{first} {second.Trim()}".Trim();
    }

    [GeneratedRegex(@"^(.*?)\s*\(([^()]+)\)\s*$")]
    private static partial Regex TrailingParentheses();

    /// <summary>Tar bort radbrytningstecken som lagras som literala "\n" och trimmar.</summary>
    private static string Clean(string value) =>
        value.Replace("\\n", Environment.NewLine, StringComparison.Ordinal).Trim();
}

/// <summary>Resultatet av att tolka en label-fil.</summary>
public sealed record VagLabelDocument(
    IReadOnlyList<VagMeasuringBlockGroup> Groups,
    IReadOnlyList<VagLabelRedirect> Redirects);
