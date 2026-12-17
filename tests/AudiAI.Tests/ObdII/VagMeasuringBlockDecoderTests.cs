using System.Globalization;
using AudiAI.Core.ObdII;
using AudiAI.Core.Models;
using Xunit;

namespace AudiAI.Tests.ObdII;

public sealed class VagMeasuringBlockDecoderTests
{
    private readonly VagMeasuringBlockDecoder _decoder = new();
    private readonly CultureInfo _invariant = CultureInfo.InvariantCulture;

    [Fact]
    public void Formula01_Rpm_UnsignedCalculation()
    {
        // 0.2 * A * B; A=50, B=200 => 0.2 * 50 * 200 = 2000 rpm
        var result = _decoder.TryDecodeCell(1, 50, 200);

        Assert.NotNull(result);
        Assert.True(result!.IsSupported);
        Assert.Equal("2000 rpm", result.DecodedText);
        Assert.Equal("rpm", result.Unit);
        Assert.Equal(2000.0, result.NumericValue);
    }

    [Fact]
    public void Formula05_CoolantTemperature_SignedCalculation()
    {
        // A * (B - 100) * 0.1; A=10, B=150 => 10 * 50 * 0.1 = 50 °C
        var result = _decoder.TryDecodeCell(5, 10, 150);

        Assert.NotNull(result);
        Assert.True(result!.IsSupported);
        Assert.Equal("50.0 °C", result.DecodedText);
        Assert.Equal("°C", result.Unit);
        Assert.Equal(50.0, result.NumericValue);
    }

    [Fact]
    public void Formula05_CoolantTemperature_NegativeValue()
    {
        // A * (B - 100) * 0.1; A=10, B=50 => 10 * -50 * 0.1 = -50 °C
        var result = _decoder.TryDecodeCell(5, 10, 50);

        Assert.NotNull(result);
        Assert.True(result!.IsSupported);
        Assert.Equal("-50.0 °C", result.DecodedText);
        Assert.Equal(-50.0, result.NumericValue);
    }

    [Fact]
    public void Formula23_Percentage_BDiv256TimesA()
    {
        // (B / 256.0) * A; A=100, B=128 => (128/256) * 100 = 50%
        var result = _decoder.TryDecodeCell(23, 100, 128);

        Assert.NotNull(result);
        Assert.True(result!.IsSupported);
        Assert.Equal("50.0 %", result.DecodedText);
        Assert.Equal("%", result.Unit);
        Assert.Equal(50.0, result.NumericValue);
    }

    [Fact]
    public void Formula33_Percentage_AZeroEdgeCase()
    {
        // A == 0 ? 100.0 * B : 100.0 * B / A; A=0, B=50 => 100 * 50 = 5000%
        var result = _decoder.TryDecodeCell(33, 0, 50);

        Assert.NotNull(result);
        Assert.True(result!.IsSupported);
        Assert.Equal("5000.0 %", result.DecodedText);
        Assert.Equal(5000.0, result.NumericValue);
    }

    [Fact]
    public void Formula34_CrankAngleNotPower()
    {
        // ((B - 128) * 0.01 * A); A=10, B=143 => (15 * 0.01 * 10) = 1.5 Deg k/w
        var result = _decoder.TryDecodeCell(34, 10, 143);

        Assert.NotNull(result);
        Assert.True(result!.IsSupported);
        Assert.Equal("1.5 Deg k/w", result.DecodedText);
        Assert.Equal("Deg k/w", result.Unit);
        Assert.Equal(1.5, result.NumericValue);
    }

    [Fact]
    public void Formula83_EspBrakePressure_Signed16BitHundredths()
    {
        // S16 * 0.01; A=0x00, B=0x42 => 66 * 0.01 = 0.66 bar
        var result = _decoder.TryDecodeCell(83, 0x00, 0x42);

        Assert.NotNull(result);
        Assert.True(result!.IsSupported);
        Assert.Equal("0.66 bar", result.DecodedText);
        Assert.Equal("bar", result.Unit);
        Assert.Equal(0.66, result.NumericValue);
    }

    [Fact]
    public void Formula83_EspBrakePressure_Negative()
    {
        // S16 * 0.01; A=0xFF, B=0xF6 => -10 * 0.01 = -0.10 bar
        var result = _decoder.TryDecodeCell(83, 0xFF, 0xF6);

        Assert.NotNull(result);
        Assert.True(result!.IsSupported);
        Assert.Equal("-0.10 bar", result.DecodedText);
        Assert.Equal(-0.10, result.NumericValue);
    }

    [Fact]
    public void Formula67_68_69_70_Signed16Bit_KeepSign()
    {
        // These used to be read as unsigned; verify sign is preserved
        Assert.Equal("-2.5 Deg", _decoder.TryDecodeCell(67, 0xFF, 0xFF)!.DecodedText);
        Assert.Equal("-0.1 deg/s", _decoder.TryDecodeCell(68, 0xFF, 0xFF)!.DecodedText);
        Assert.Equal("-0.3 bar", _decoder.TryDecodeCell(69, 0xFF, 0xFF)!.DecodedText);
        Assert.Equal("1.9 m/s²", _decoder.TryDecodeCell(70, 0x00, 0x0A)!.DecodedText);
    }

    [Fact]
    public void Formula116_Rpm_Signed16Bit()
    {
        // S16 rpm; A=0x04, B=0xD2 => 1234 rpm
        var result = _decoder.TryDecodeCell(116, 0x04, 0xD2);

        Assert.NotNull(result);
        Assert.True(result!.IsSupported);
        Assert.Equal("1234 rpm", result.DecodedText);
        Assert.Equal(1234.0, result.NumericValue);
    }

    [Fact]
    public void Formula127_DateDecoding()
    {
        // A=0xAD, B=0x9A => "2026.11.21"
        var result = _decoder.TryDecodeCell(127, 0xAD, 0x9A);

        Assert.NotNull(result);
        Assert.True(result!.IsSupported);
        Assert.Equal("2026.11.21", result.DecodedText);
    }

    [Fact]
    public void Formula16_TextBinaryRepresentation()
    {
        // Binary representation of A and B
        var result = _decoder.TryDecodeCell(16, 0x01, 0x02);

        Assert.NotNull(result);
        Assert.True(result!.IsSupported);
        Assert.Equal("00000001 00000010", result.DecodedText);
    }

    [Fact]
    public void Formula17_TextAsciiCharacters()
    {
        // ASCII characters
        var result = _decoder.TryDecodeCell(17, 0x41, 0x42); // 'A', 'B'

        Assert.NotNull(result);
        Assert.True(result!.IsSupported);
        Assert.Equal("\"AB\"", result.DecodedText);
    }

    [Fact]
    public void Formula10_TextStatus_ColdWarm()
    {
        // B == 0 ? "Cold" : "Warm"
        Assert.Equal("Cold", _decoder.TryDecodeCell(10, 0, 0)!.DecodedText);
        Assert.Equal("Warm", _decoder.TryDecodeCell(10, 0, 1)!.DecodedText);
    }

    [Fact]
    public void Formula29_TextStatus_MapSelection()
    {
        // B < A ? "Map 1" : "Map 2"
        Assert.Equal("Map 1", _decoder.TryDecodeCell(29, 10, 5)!.DecodedText);
        Assert.Equal("Map 2", _decoder.TryDecodeCell(29, 5, 10)!.DecodedText);
    }

    [Fact]
    public void Formula44_TimeFormat_HHMM()
    {
        var result = _decoder.TryDecodeCell(44, 12, 34);

        Assert.NotNull(result);
        Assert.True(result!.IsSupported);
        Assert.Equal("12:34", result.DecodedText);
    }

    [Fact]
    public void Formula163_TimeFormat_HHMM()
    {
        var result = _decoder.TryDecodeCell(163, 18, 45);

        Assert.NotNull(result);
        Assert.True(result!.IsSupported);
        Assert.Equal("18:45", result.DecodedText);
    }

    [Fact]
    public void UnknownFormula_PreservesRawBytes_ReturnsUnsupported()
    {
        // Formula 250 is not in the table
        var result = _decoder.TryDecodeCell(250, 1, 2);

        Assert.NotNull(result);
        Assert.False(result!.IsSupported);
        Assert.Equal("(250 1 2)", result.DecodedText);
        Assert.Equal(250, result.FormulaId);
        Assert.Equal(1, result.RawA);
        Assert.Equal(2, result.RawB);
        Assert.Contains("kw1281test", result.SourceProvenance);
    }

    [Fact]
    public void Formula37_PaddingMarker_ReturnsUnsupported()
    {
        // 0x25 (37) is the documented padding marker but should be preserved as unsupported
        // when decoded directly (trailing removal is done in DecodeGroupRead)
        var result = _decoder.TryDecodeCell(0x25, 0x00, 0x00);

        Assert.NotNull(result);
        Assert.False(result!.IsSupported);
        Assert.Equal("(37 0 0)", result.DecodedText);
    }

    [Fact]
    public void MissingFormulaIds_ReturnUnsupported()
    {
        // Known missing formula IDs from the upstream table: 0, 37, 95, 108, 109, 110, 111, 118, 123, 136, 139, 140, 141, 147, 160
        var missing = new byte[] { 0, 95, 108, 109, 110, 111, 118, 123, 136, 139, 140, 141, 147, 160 };

        foreach (var id in missing)
        {
            var result = _decoder.TryDecodeCell(id, 0x12, 0x34);
            Assert.NotNull(result);
            Assert.False(result!.IsSupported);
            Assert.Contains($"({id}", result.DecodedText);
        }
    }

    [Fact]
    public void GroupRead_ValidResponse_DecodesRealCellsOnly()
    {
        // Response: echo(0x01) + 4 cells + 4 padding cells (0x25 00 00)
        // Cell 1: Formula 1 (RPM) A=50 B=200 => 2000 rpm
        // Cell 2: Formula 5 (Coolant) A=10 B=150 => 50.0 °C
        // Cell 3: Formula 23 (%) A=100 B=128 => 50.0 %
        // Cell 4: Formula 34 (Crank angle) A=10 B=143 => 1.5 Deg k/w
        var response = new byte[]
        {
            0x01, // echo
            0x01, 0x32, 0xC8, // Formula 1: 50, 200
            0x05, 0x0A, 0x96, // Formula 5: 10, 150
            0x17, 0x64, 0x80, // Formula 23: 100, 128
            0x22, 0x0A, 0x8F, // Formula 34: 10, 143
            0x25, 0x00, 0x00, // padding
            0x25, 0x00, 0x00,
            0x25, 0x00, 0x00,
            0x25, 0x00, 0x00,
        };

        var result = _decoder.DecodeGroupRead(response, 0x01);

        Assert.True(result.IsValid);
        Assert.Equal(0x01, result.GroupNumber);
        Assert.Equal(4, result.RealCellCount);
        Assert.Equal("2000 rpm", result.Cells[0].DecodedText);
        Assert.Equal("50.0 °C", result.Cells[1].DecodedText);
        Assert.Equal("50.0 %", result.Cells[2].DecodedText);
        Assert.Equal("1.5 Deg k/w", result.Cells[3].DecodedText);
    }

    [Fact]
    public void GroupRead_InvalidEcho_ReturnsInvalid()
    {
        var response = new byte[]
        {
            0x02, // wrong echo
            0x01, 0x00, 0x00,
        };

        var result = _decoder.DecodeGroupRead(response, 0x01);

        Assert.False(result.IsValid);
        Assert.Contains("echo mismatch", result.ErrorMessage);
    }

    [Fact]
    public void GroupRead_EmptyResponse_ReturnsInvalid()
    {
        var result = _decoder.DecodeGroupRead([], 0x01);

        Assert.False(result.IsValid);
        Assert.Contains("empty", result.ErrorMessage);
    }

    [Fact]
    public void GroupRead_CellLengthNotMultipleOfThree_ReturnsInvalid()
    {
        var response = new byte[]
        {
            0x01, // echo
            0x01, 0x00, // only 2 bytes, not multiple of 3
        };

        var result = _decoder.DecodeGroupRead(response, 0x01);

        Assert.False(result.IsValid);
        Assert.Contains("multiple of 3", result.ErrorMessage);
    }

    [Fact]
    public void GroupRead_OnlyPaddingCells_ReturnsEmptyCells()
    {
        var response = new byte[]
        {
            0x01, // echo
            0x25, 0x00, 0x00,
            0x25, 0x00, 0x00,
        };

        var result = _decoder.DecodeGroupRead(response, 0x01);

        Assert.True(result.IsValid);
        Assert.Equal(0, result.RealCellCount);
    }

    [Fact]
    public void GroupRead_PaddingInMiddle_PreservedAsRealCell()
    {
        // Only TRAILING padding should be trimmed. Padding in the middle is a real cell.
        var response = new byte[]
        {
            0x01,
            0x01, 0x00, 0x00, // real cell
            0x25, 0x00, 0x00, // padding in middle - should be preserved
            0x05, 0x00, 0x00, // real cell
        };

        var result = _decoder.DecodeGroupRead(response, 0x01);

        Assert.True(result.IsValid);
        // Should have 3 cells (the middle padding is not trailing)
        Assert.Equal(3, result.RealCellCount);
        Assert.False(result.Cells[1].IsSupported); // padding cell is unsupported
    }

    [Fact]
    public void GroupRead_PreservesRawResponse()
    {
        var response = new byte[] { 0x01, 0x01, 0x00, 0x00 };
        var result = _decoder.DecodeGroupRead(response, 0x01);

        Assert.Equal(response, result.RawResponse);
    }
}