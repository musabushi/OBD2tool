using System.Text;
using AudiAI.Core.Models;
using AudiAI.Vehicle.Vag;
using Xunit;

namespace AudiAI.Tests.Vag;

public sealed class VagLabelFileParserTests
{
    private const string Sample = """
        ;
        ; VCDS Label File
        ; Copyright (c) Ross-Tech
        ;
        001,0,General
        001,1,Engine Speed,(G28),Range: 0...6500 RPM\nSpecification (Idle): 620...750 RPM
        001,2,Coolant,Temperature (G62),Range: -48.0...+143.0 C
        001,3,Lambda Control,Bank 1,Range: -25.0...+25.0 %
        001,4,Basic Setting,Requirements,xxxxxxx1 = Coolant above 80 C
        ;
        002,0,General
        002,1,Engine Speed,(G28),Range: 0...6500 RPM
        002,2,Engine Load,,Range: 0.0...100.0 %
        ;
        A999,9,Immobilizer Status
        onskar inte denna rad
        """;

    [Fact]
    public void Parse_ReadsGroupsAndTheirFields()
    {
        var groups = VagLabelFileParser.Parse(Sample);

        Assert.Equal(2, groups.Count);
        Assert.Equal(1, groups[0].Number);
        Assert.Equal("General", groups[0].Name);
        Assert.Equal([1, 2, 3, 4], groups[0].Fields.Select(field => field.Index));
        Assert.Equal(2, groups[1].Number);
    }

    [Fact]
    public void Parse_BuildsDisplayNamesAndKeepsComponent()
    {
        var groups = VagLabelFileParser.Parse(Sample);
        var rpm = groups[0].Fields[0];

        Assert.Equal("Engine Speed", rpm.Title);
        Assert.Equal("G28", rpm.Component);
        Assert.Equal("Engine Speed (G28)", rpm.DisplayName);
        Assert.Equal("001 – General", groups[0].DisplayName);
    }

    [Fact]
    public void Parse_ConvertsLiteralBackslashN()
    {
        var groups = VagLabelFileParser.Parse(Sample);

        Assert.Contains(Environment.NewLine, groups[0].Fields[0].RangeText, StringComparison.Ordinal);
        Assert.StartsWith("Range: 0...6500 RPM", groups[0].Fields[0].RangeText, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_MissingComponentBecomesNull()
    {
        var groups = VagLabelFileParser.Parse(Sample);

        Assert.Null(groups[1].Fields[1].Component);
        Assert.Equal("Engine Load", groups[1].Fields[1].DisplayName);
    }

    [Fact]
    public void Parse_SkipsAdaptationChannelsCommentsAndGarbage()
    {
        var groups = VagLabelFileParser.Parse(Sample);

        Assert.DoesNotContain(groups, group => group.Name.Contains("Immobilizer", StringComparison.Ordinal));
        Assert.DoesNotContain(groups, group => group.Name.Contains("onskar", StringComparison.Ordinal));
    }

    [Fact]
    public void Parse_SkipsFieldIndexesOutsideOneToFour()
    {
        var groups = VagLabelFileParser.Parse("005,0,Fem\n005,5,För högt\n005,1,Rätt,(G1),Range: 0...1");

        var group = Assert.Single(groups);
        Assert.Single(group.Fields);
        Assert.Equal(1, group.Fields[0].Index);
    }

    [Fact]
    public void Parse_ReturnsEmptyForNullAndWhitespace()
    {
        Assert.Empty(VagLabelFileParser.Parse(null));
        Assert.Empty(VagLabelFileParser.Parse("   \n\n"));
    }

    [Fact]
    public void Parse_KeepsCommasInsideTheRangeColumn()
    {
        var groups = VagLabelFileParser.Parse("007,1,Läge,,Range: A, B, C");

        Assert.Equal("Range: A, B, C", Assert.Single(groups).Fields[0].RangeText);
    }

    [Fact]
    public void ParseDocument_ReadsRedirectsAndMarksEncryptedTargets()
    {
        const string sample = """
            ; chassifil
            REDIRECT,8P0-907-279-23-H.LBL,8P0-907-279-C   ; Highend
            REDIRECT,8P0-907-279-23-B.LBL,8P0-907-279
            REDIRECT,8P0-907-063.CLB,8P0-907-063
            """;

        var document = VagLabelFileParser.ParseDocument(sample);

        Assert.Empty(document.Groups);
        Assert.Equal(3, document.Redirects.Count);
        Assert.Equal("8P0-907-279-23-H", document.Redirects[0].TargetId);
        Assert.Equal("8P0-907-279-C", document.Redirects[0].PartNumber);
        Assert.True(document.Redirects[0].TargetIsReadable);
        Assert.False(document.Redirects[2].TargetIsReadable);
    }

    [Fact]
    public void Redirect_MatchesPrefixWildcardAndEngineCodeTokens()
    {
        var prefix = new VagLabelRedirect { TargetId = "X", PartNumber = "8P0-907-279" };
        var wildcard = new VagLabelRedirect { TargetId = "X", PartNumber = "02E-300-01?-???" };
        var tokens = new VagLabelRedirect { TargetId = "X", PartNumber = "H,T,AA" };

        Assert.True(prefix.MatchesPartNumber("8P0 907 279 C"));
        Assert.True(wildcard.MatchesPartNumber("02E-300-011-ABC"));
        Assert.False(wildcard.MatchesPartNumber("02E-300-021-ABC"));
        Assert.True(tokens.MatchesPartNumber("037 906 023", "T"));
        Assert.True(tokens.MatchesPartNumber("037-906-023-AA"));
        Assert.False(tokens.MatchesPartNumber("037-906-023", "AB"));
    }
}

public sealed class VagLabelLibraryTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "audiai-vaglabels-" + Guid.NewGuid().ToString("N"));

    public VagLabelLibraryTests() => Directory.CreateDirectory(_directory);

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private void WriteLabel(string id, string content)
    {
        File.WriteAllText(Path.Combine(_directory, id + ".lbl"), content, Encoding.Latin1);
    }

    [Fact]
    public void FindByPartNumber_NormalizesSpacesAndFindsExactEngineCode()
    {
        WriteLabel("06A-906-033-BGU", "001,0,General\n001,1,Engine Speed,(G28),Range: 0...6500 RPM");
        WriteLabel("06A-906-033-APF", "001,0,General");
        var library = new VagLabelLibrary(_directory);

        var found = library.FindByPartNumber("06A 906 033", "bgu");

        Assert.NotNull(found);
        Assert.Equal("06A-906-033-BGU", found!.Id);
    }

    [Fact]
    public void FindByPartNumber_FallsBackToArticleNumberPrefix()
    {
        WriteLabel("1K0-907-115-C", "001,0,General");
        WriteLabel("1K0-907-115-D", "001,0,General");
        var library = new VagLabelLibrary(_directory);

        var found = library.FindByPartNumber("1K0 907 115");

        Assert.NotNull(found);
        Assert.StartsWith("1K0-907-115-", found!.Id, StringComparison.Ordinal);
    }

    [Fact]
    public void FindByPartNumber_ReturnsNullWhenUnknown()
    {
        WriteLabel("8P-01", "001,0,General");
        var library = new VagLabelLibrary(_directory);

        Assert.Null(library.FindByPartNumber("XYZ 000 000"));
        Assert.Null(library.FindByPartNumber(""));
    }

    [Fact]
    public void FindByChassis_ReturnsAllFilesForThePlatform()
    {
        WriteLabel("8P-01", "001,0,General");
        WriteLabel("8P-09", "001,0,General");
        WriteLabel("1K-01", "001,0,General");
        var library = new VagLabelLibrary(_directory);

        var found = library.FindByChassis("8p");

        Assert.Equal(["8P-01", "8P-09"], found.Select(summary => summary.Id));
    }

    [Fact]
    public void Load_ReadsLatin1AndParsesGroups()
    {
        // 0xB0 är gradteck i Windows-1252/Latin-1, inte giltig UTF-8.
        var content = "004,0,General\n004,3,Coolant,Temperature (G62),Range: -40.5...+135.0 \u00B0C";
        File.WriteAllText(Path.Combine(_directory, "8P-01.lbl"), content, Encoding.Latin1);
        var library = new VagLabelLibrary(_directory);

        var file = library.LoadChassis("8P").Single();

        Assert.Equal("8P-01", file.Id);
        Assert.Contains("\u00B0C", file.Groups[0].Fields[0].RangeText, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_CachesTheSameInstance()
    {
        WriteLabel("8P-01", "001,0,General");
        var library = new VagLabelLibrary(_directory);
        var summary = library.FindByChassis("8P").Single();

        Assert.Same(library.Load(summary), library.Load(summary));
    }

    [Fact]
    public void MissingDirectory_IsUnavailableButSafe()
    {
        var missing = Path.Combine(_directory, "finns-inte");
        var library = new VagLabelLibrary(missing);

        Assert.False(library.IsAvailable);
        Assert.Equal(0, library.Count);
        Assert.Empty(library.LabelFiles);
        Assert.Null(library.FindByChassis("8P").FirstOrDefault());
        Assert.Null(library.TryLoadByPartNumber("06A 906 033"));
    }

    [Fact]
    public void Index_IgnoresEncryptedClbFiles()
    {
        WriteLabel("8P-01", "001,0,General");
        File.WriteAllBytes(Path.Combine(_directory, "8P-01.clb"), [0x00, 0x2E, 0xE6, 0x42]);
        var library = new VagLabelLibrary(_directory);

        Assert.Equal(1, library.Count);
        Assert.All(library.LabelFiles, summary => Assert.EndsWith(".lbl", summary.Path, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Resolve_FollowsRedirectChainToMeasuringBlocks()
    {
        WriteLabel("8P-09", "REDIRECT,8P0-907-279-23-H.LBL,8P0-907-279-C");
        WriteLabel("8P0-907-279-23-H", "001,0,Ljus\n001,1,Spänning,(G1),Range: 0...15 V");
        var library = new VagLabelLibrary(_directory);
        var source = library.Load(library.FindByChassis("8P").Single());

        var resolved = library.Resolve(source, "8P0 907 279 C");

        Assert.NotNull(resolved);
        Assert.Equal("8P0-907-279-23-H", resolved!.Id);
        Assert.Single(resolved.Groups);
    }

    [Fact]
    public void Resolve_ReturnsNullWhenTheTargetIsEncrypted()
    {
        WriteLabel("8P-09", "REDIRECT,8P0-907-063.CLB,8P0-907-063");
        var library = new VagLabelLibrary(_directory);
        var source = library.Load(library.FindByChassis("8P").Single());

        Assert.Null(library.Resolve(source, "8P0 907 063"));
    }

    [Fact]
    public void Resolve_StopsOnCycles()
    {
        WriteLabel("8P-09", "REDIRECT,8P-10.LBL,8P");
        WriteLabel("8P-10", "REDIRECT,8P-09.LBL,8P");
        var library = new VagLabelLibrary(_directory);
        var source = library.Load(library.LabelFiles.First(summary => summary.Id == "8P-09"));

        Assert.Null(library.Resolve(source, "8P"));
    }

    [Fact]
    public void ResolveByChassis_FindsTheMatchingRedirectAcrossFiles()
    {
        WriteLabel("8P-09", "REDIRECT,8P0-907-279-23-H.LBL,8P0-907-279-C");
        WriteLabel("8P-10", "REDIRECT,8P0-919-475-A.LBL,8P0-919-475");
        WriteLabel("8P0-907-279-23-H", "001,0,Ljus\n001,1,Spänning,(G1),Range: 0...15 V");
        WriteLabel("8P0-919-475-A", "001,0,Parkering\n001,1,Avstånd,(G2),Range: 0...255 cm");
        var library = new VagLabelLibrary(_directory);

        var resolved = library.ResolveByChassis("8P", "8P0 919 475");

        Assert.NotNull(resolved);
        Assert.Equal("8P0-919-475-A", resolved!.Id);
    }

    [Fact]
    public void Resolve_PrefersExactIndexOverAPrefixRedirect()
    {
        // Verkligt mönster från 8P-09: den generella (Basis) raden står först,
        // men bilen har indexbokstaven C som pekar ut Highend-filen.
        WriteLabel("8P-09", """
            REDIRECT,8P0-907-279-23-B.LBL,8P0-907-279
            REDIRECT,8P0-907-279-23-H.LBL,8P0-907-279-C
            """);
        WriteLabel("8P0-907-279-23-B", "001,0,Basis\n001,1,Spänning,(G1),Range: 0...15 V");
        WriteLabel("8P0-907-279-23-H", "001,0,Highend\n001,1,Spänning,(G1),Range: 0...15 V");
        var library = new VagLabelLibrary(_directory);
        var source = library.Load(library.FindByChassis("8P").Single());

        var resolved = library.Resolve(source, "8P0 907 279 C");

        Assert.NotNull(resolved);
        Assert.Equal("8P0-907-279-23-H", resolved!.Id);
    }

    [Fact]
    public void ResolveByChassis_PrefersTheExactMatchAcrossFiles()
    {
        WriteLabel("8P-09", "REDIRECT,8P0-907-279-23-B.LBL,8P0-907-279");
        WriteLabel("8P-10", "REDIRECT,8P0-907-279-23-H.LBL,8P0-907-279-C");
        WriteLabel("8P0-907-279-23-B", "001,0,Basis\n001,1,Spänning,(G1),Range: 0...15 V");
        WriteLabel("8P0-907-279-23-H", "001,0,Highend\n001,1,Spänning,(G1),Range: 0...15 V");
        var library = new VagLabelLibrary(_directory);

        var resolved = library.ResolveByChassis("8P", "8P0 907 279 C");

        Assert.NotNull(resolved);
        Assert.Equal("8P0-907-279-23-H", resolved!.Id);
    }

    [Fact]
    public void ResolveByChassis_FallsBackToAChassisFileWithGroups()
    {
        WriteLabel("8P-01", "001,0,Allmänt\n001,1,Varvtal,(G28),Range: 0...6500 RPM");
        var library = new VagLabelLibrary(_directory);

        var resolved = library.ResolveByChassis("8P", "XYZ 000 000");

        Assert.NotNull(resolved);
        Assert.Equal("8P-01", resolved!.Id);
    }

    [Fact]
    public void ResolveByPartNumber_FindsRedirectWithoutChassisHint()
    {
        WriteLabel("8P-09", """
            REDIRECT,8P0-907-279-23-B.LBL,8P0-907-279
            REDIRECT,8P0-907-279-23-H.LBL,8P0-907-279-C
            """);
        WriteLabel("8P0-907-279-23-B", "001,0,Basis\n001,1,Spänning,(G1),Range: 0...15 V");
        WriteLabel("8P0-907-279-23-H", "001,0,Highend\n001,1,Spänning,(G1),Range: 0...15 V");
        var library = new VagLabelLibrary(_directory);

        var resolved = library.ResolveByPartNumber("8p0 907 279 c");

        Assert.NotNull(resolved);
        Assert.Equal("8P0-907-279-23-H", resolved!.Id);
    }

    [Fact]
    public void ResolveByPartNumber_PrefersExactIndexAcrossFiles()
    {
        WriteLabel("8P-09", "REDIRECT,8P0-907-279-23-B.LBL,8P0-907-279");
        WriteLabel("8P-10", "REDIRECT,8P0-907-279-23-H.LBL,8P0-907-279-C");
        WriteLabel("8P0-907-279-23-B", "001,0,Basis\n001,1,Spänning,(G1),Range: 0...15 V");
        WriteLabel("8P0-907-279-23-H", "001,0,Highend\n001,1,Spänning,(G1),Range: 0...15 V");
        var library = new VagLabelLibrary(_directory);

        var resolved = library.ResolveByPartNumber("8P0 907 279 C");

        Assert.NotNull(resolved);
        Assert.Equal("8P0-907-279-23-H", resolved!.Id);
    }

    [Fact]
    public void ResolveByPartNumber_MatchesDirectFileWithEngineCode()
    {
        WriteLabel("06A-906-033-BGU", "001,0,General\n001,1,Engine Speed,(G28),Range: 0...6500 RPM");
        var library = new VagLabelLibrary(_directory);

        var resolved = library.ResolveByPartNumber("06A 906 033", "bgu");

        Assert.NotNull(resolved);
        Assert.Equal("06A-906-033-BGU", resolved!.Id);
    }

    [Fact]
    public void ResolveByPartNumber_ReturnsNullWhenNothingMatches()
    {
        WriteLabel("8P-09", "REDIRECT,8P0-907-279-23-B.LBL,8P0-907-279");
        var library = new VagLabelLibrary(_directory);

        Assert.Null(library.ResolveByPartNumber("XYZ 000 000"));
        Assert.Null(library.ResolveByPartNumber(""));
    }
}
