using System.Text;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Vehicle.Vag;
using Xunit;

namespace AudiAI.Tests.ObdII;

public sealed class VagMeasuringBlockLabelCorrelationTests
{
    private readonly VagMeasuringBlockDecoder _decoder = new();
    private readonly string _tempDir;

    public VagMeasuringBlockLabelCorrelationTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "audiai-vaglabels-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void LabelCorrelation_Group001_Field1_EngineSpeed_MatchesFormula1()
    {
        // Write a label file with group 001, field 1 = Engine Speed (G28)
        var labelContent = """
            001,0,General
            001,1,Engine Speed,(G28),Range: 0...6500 RPM
            """;
        File.WriteAllText(Path.Combine(_tempDir, "XX-TEST.lbl"), labelContent, Encoding.Latin1);

        var library = new VagLabelLibrary(_tempDir);
        var labelFile = library.LoadChassis("XX").Single();
        var group = labelFile.Groups.Single(g => g.Number == 1);
        var field = group.Fields.Single(f => f.Index == 1);

        Assert.Equal("Engine Speed", field.Title);
        Assert.Equal("G28", field.Component);

        // Decode a cell with formula 1 (RPM) - should match label field 1
        var cell = _decoder.TryDecodeCell(1, 50, 200); // 2000 rpm
        Assert.NotNull(cell);
        Assert.True(cell!.IsSupported);
        Assert.Equal("2000 rpm", cell.DecodedText);
        Assert.Equal("rpm", cell.Unit);
    }

    [Fact]
    public void LabelCorrelation_Group001_Field2_CoolantTemp_MatchesFormula5()
    {
        var labelContent = """
            001,0,General
            001,2,Coolant,Temperature (G62),Range: -48.0...+143.0 C
            """;
        File.WriteAllText(Path.Combine(_tempDir, "XX-TEST.lbl"), labelContent, Encoding.Latin1);

        var library = new VagLabelLibrary(_tempDir);
        var labelFile = library.LoadChassis("XX").Single();
        var group = labelFile.Groups.Single(g => g.Number == 1);
        var field = group.Fields.Single(f => f.Index == 2);

        Assert.Equal("Coolant Temperature", field.Title);
        Assert.Equal("G62", field.Component);

        // Formula 5 = Coolant temperature
        var cell = _decoder.TryDecodeCell(5, 10, 150); // 50.0 °C
        Assert.NotNull(cell);
        Assert.True(cell!.IsSupported);
        Assert.Equal("50.0 °C", cell.DecodedText);
        Assert.Equal("°C", cell.Unit);
    }

    [Fact]
    public void LabelCorrelation_Group001_Field3_LambdaControl_MatchesFormula23()
    {
        var labelContent = """
            001,0,General
            001,3,Lambda Control,Bank 1,Range: -25.0...+25.0 %
            """;
        File.WriteAllText(Path.Combine(_tempDir, "XX-TEST.lbl"), labelContent, Encoding.Latin1);

        var library = new VagLabelLibrary(_tempDir);
        var labelFile = library.LoadChassis("XX").Single();
        var group = labelFile.Groups.Single(g => g.Number == 1);
        var field = group.Fields.Single(f => f.Index == 3);

        Assert.Equal("Lambda Control Bank 1", field.Title);
        Assert.Null(field.Component);

        // Formula 23 = Percentage (B/256 * A)
        var cell = _decoder.TryDecodeCell(23, 100, 128); // 50.0 %
        Assert.NotNull(cell);
        Assert.True(cell!.IsSupported);
        Assert.Equal("50.0 %", cell.DecodedText);
        Assert.Equal("%", cell.Unit);
    }

    [Fact]
    public void LabelCorrelation_Group001_Field4_BasicSetting_NoFormulaMapping()
    {
        var labelContent = """
            001,0,General
            001,4,Basic Setting,Requirements,xxxxxxx1 = Coolant above 80 C
            """;
        File.WriteAllText(Path.Combine(_tempDir, "XX-TEST.lbl"), labelContent, Encoding.Latin1);

        var library = new VagLabelLibrary(_tempDir);
        var labelFile = library.LoadChassis("XX").Single();
        var group = labelFile.Groups.Single(g => g.Number == 1);
        var field = group.Fields.Single(f => f.Index == 4);

        Assert.Equal("Basic Setting Requirements", field.Title);
        Assert.Null(field.Component);
        Assert.Contains("Coolant above 80", field.RangeText ?? string.Empty);

        // Field 4 is descriptive text - no specific formula mapping expected
        // The decoder doesn't map label fields to formulas; they're separate metadata
    }

    [Fact]
    public void LabelCorrelation_MultipleGroups_DifferentFields()
    {
        var labelContent = """
            001,0,General
            001,1,Engine Speed,(G28),Range: 0...6500 RPM
            001,2,Coolant,Temperature (G62),Range: -48.0...+143.0 C
            002,0,Idle
            002,1,Engine Speed,(G28),Range: 0...6500 RPM
            002,2,Engine Load,,Range: 0.0...100.0 %
            """;
        File.WriteAllText(Path.Combine(_tempDir, "XX-TEST.lbl"), labelContent, Encoding.Latin1);

        var library = new VagLabelLibrary(_tempDir);
        var labelFile = library.LoadChassis("XX").Single();

        Assert.Equal(2, labelFile.Groups.Count);

        var group1 = labelFile.Groups.Single(g => g.Number == 1);
        Assert.Equal(2, group1.Fields.Count);

        var group2 = labelFile.Groups.Single(g => g.Number == 2);
        Assert.Equal(2, group2.Fields.Count);
    }

    [Fact]
    public void LabelCorrelation_UnknownFormula_NoLabelMapping()
    {
        // Unknown formula (250) should decode as unsupported
        var cell = _decoder.TryDecodeCell(250, 1, 2);

        Assert.NotNull(cell);
        Assert.False(cell!.IsSupported);
        Assert.Equal("(250 1 2)", cell.DecodedText);
        Assert.Empty(cell.Unit);
        Assert.Null(cell.NumericValue);

        // No label can describe an unknown formula - labels are descriptive metadata only
    }

    [Fact]
    public void LabelCorrelation_TextualFormula_NoNumericValue()
    {
        // Formula 10 = Cold/Warm status (textual)
        var cell = _decoder.TryDecodeCell(10, 0, 0);

        Assert.NotNull(cell);
        Assert.True(cell!.IsSupported);
        Assert.Equal("Cold", cell.DecodedText);
        Assert.Empty(cell.Unit);
        Assert.Equal(0, cell.NumericValue); // 0 for Cold, 1 for Warm

        var cellWarm = _decoder.TryDecodeCell(10, 0, 1);
        Assert.Equal("Warm", cellWarm!.DecodedText);
        Assert.Equal(1, cellWarm.NumericValue);
    }

    [Fact]
    public void LabelCorrelation_BinaryFormula_NoNumericValue()
    {
        // Formula 16 = Binary representation
        var cell = _decoder.TryDecodeCell(16, 0x01, 0x02);

        Assert.NotNull(cell);
        Assert.True(cell!.IsSupported);
        Assert.Equal("00000001 00000010", cell.DecodedText);
        Assert.Empty(cell.Unit);
        Assert.Null(cell.NumericValue);
    }

    [Fact]
    public void LabelCorrelation_ASCIIFormula_NoNumericValue()
    {
        // Formula 17 = ASCII characters
        var cell = _decoder.TryDecodeCell(17, 0x41, 0x42); // 'A', 'B'

        Assert.NotNull(cell);
        Assert.True(cell!.IsSupported);
        Assert.Equal("\"AB\"", cell.DecodedText);
        Assert.Empty(cell.Unit);
        Assert.Null(cell.NumericValue);
    }

    [Fact]
    public void LabelCorrelation_DateFormula_NoNumericValue()
    {
        // Formula 127 = Date
        var cell = _decoder.TryDecodeCell(127, 0xAD, 0x9A);

        Assert.NotNull(cell);
        Assert.True(cell!.IsSupported);
        Assert.Equal("2026.11.21", cell.DecodedText);
        Assert.Empty(cell.Unit);
        Assert.Null(cell.NumericValue);
    }

    [Fact]
    public void GroupRead_CorrelatesWithLabelFields()
    {
        var labelContent = """
            001,0,General
            001,1,Engine Speed,(G28),Range: 0...6500 RPM
            001,2,Coolant,Temperature (G62),Range: -48.0...+143.0 C
            001,3,Lambda Control,Bank 1,Range: -25.0...+25.0 %
            001,4,Intake Manifold Pressure,,Range: 0...2550 mbar
            """;
        File.WriteAllText(Path.Combine(_tempDir, "XX-TEST.lbl"), labelContent, Encoding.Latin1);

        var library = new VagLabelLibrary(_tempDir);
        var labelFile = library.LoadChassis("XX").Single();
        var group = labelFile.Groups.Single(g => g.Number == 1);

        // Simulate group 1 response with 4 cells matching the label fields
        var response = new byte[]
        {
            0x01, // echo
            0x01, 0x32, 0xC8, // Formula 1: 2000 rpm (field 1)
            0x05, 0x0A, 0x96, // Formula 5: 50.0 °C (field 2)
            0x17, 0x64, 0x80, // Formula 23: 50.0 % (field 3)
            0x14, 0x00, 0xFA, // Formula 20: ~0 % (field 4 - no exact match, but shows pressure)
            0x25, 0x00, 0x00, // padding
            0x25, 0x00, 0x00,
            0x25, 0x00, 0x00,
            0x25, 0x00, 0x00,
        };

        var result = _decoder.DecodeGroupRead(response, 0x01);

        Assert.True(result.IsValid);
        Assert.Equal(4, result.RealCellCount);

        // Correlate decoded cells with label fields by position
        for (int i = 0; i < Math.Min(group.Fields.Count, result.Cells.Length); i++)
        {
            var labelField = group.Fields[i];
            var decodedCell = result.Cells[i];

            // Position matches (field index = cell position + 1)
            Assert.Equal(i + 1, labelField.Index);

            // Both have data (label has descriptive text, decoder has value)
            Assert.False(string.IsNullOrEmpty(labelField.Title));
            Assert.False(string.IsNullOrEmpty(decodedCell.DecodedText));
        }
    }

    [Fact]
    public void GroupRead_FieldCountMismatch_HandledGracefully()
    {
        // Label has 4 fields, but response only has 2 cells
        var labelContent = """
            003,0,Test
            003,1,Field One,,Range: 0...100
            003,2,Field Two,,Range: 0...100
            003,3,Field Three,,Range: 0...100
            003,4,Field Four,,Range: 0...100
            """;
        File.WriteAllText(Path.Combine(_tempDir, "XX-TEST.lbl"), labelContent, Encoding.Latin1);

        var library = new VagLabelLibrary(_tempDir);
        var labelFile = library.LoadChassis("XX").Single();
        var group = labelFile.Groups.Single(g => g.Number == 3);

        // Response with only 2 cells
        var response = new byte[]
        {
            0x03, // echo
            0x01, 0x00, 0x00, // Formula 1
            0x05, 0x00, 0x00, // Formula 5
            0x25, 0x00, 0x00,
            0x25, 0x00, 0x00,
            0x25, 0x00, 0x00,
            0x25, 0x00, 0x00,
            0x25, 0x00, 0x00,
            0x25, 0x00, 0x00,
        };

        var result = _decoder.DecodeGroupRead(response, 0x03);

        Assert.True(result.IsValid);
        Assert.Equal(2, result.RealCellCount);
        Assert.Equal(4, group.Fields.Count); // Label still has 4 fields

        // Decoder returns fewer cells than label fields - this is valid
        // (ECU may not populate all fields)
    }

    [Fact]
    public void AmbiguousEcuMatching_PrefersExactIndexOverPrefix()
    {
        // This tests the VagLabelLibrary resolution, not the decoder directly
        // but demonstrates the label correlation ambiguity handling
        File.WriteAllText(Path.Combine(_tempDir, "8P-09.lbl"), """
            REDIRECT,8P0-907-279-23-B.LBL,8P0-907-279
            REDIRECT,8P0-907-279-23-H.LBL,8P0-907-279-C
            """, Encoding.Latin1);
        File.WriteAllText(Path.Combine(_tempDir, "8P0-907-279-23-B.lbl"), """
            001,0,Basis
            001,1,Spannung,(G1),Range: 0...15 V
            """, Encoding.Latin1);
        File.WriteAllText(Path.Combine(_tempDir, "8P0-907-279-23-H.lbl"), """
            001,0,Highend
            001,1,Spannung,(G1),Range: 0...15 V
            """, Encoding.Latin1);

        var library = new VagLabelLibrary(_tempDir);
        var resolved = library.ResolveByPartNumber("8P0 907 279 C");

        Assert.NotNull(resolved);
        Assert.Equal("8P0-907-279-23-H", resolved!.Id);
        Assert.Equal("Highend", resolved.Groups[0].Name);
    }

    [Fact]
    public void MissingLabelDefinition_ReturnsNullFromLibrary()
    {
        var library = new VagLabelLibrary(_tempDir);

        var resolved = library.ResolveByPartNumber("XYZ 000 000");

        Assert.Null(resolved);
    }

    ~VagMeasuringBlockLabelCorrelationTests()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}