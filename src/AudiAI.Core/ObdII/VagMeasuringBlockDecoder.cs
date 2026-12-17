using System.Globalization;
using AudiAI.Core.Models;

namespace AudiAI.Core.ObdII;

/// <summary>
/// Invariant culture for consistent decimal formatting across locales.
/// </summary>
internal static class Invariant
{
    public static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
}

/// <summary>
/// Decodes VAG measuring block cells using the verified formula table from kw1281test
/// (MIT License, Copyright © 2021-2026 Greg Menounos, pinned at 1725b4fad9b616c7e8967fe9366d1929b65398ae v1.0.15).
/// This is a standalone offline decoder with no transport dependencies.
/// </summary>
/// <remarks>
/// Third-party notices: see <c>THIRD-PARTY-NOTICES.md</c> in the repository root.
/// </remarks>
public sealed class VagMeasuringBlockDecoder
{
    /// <summary>
    /// Attempts to decode a single measuring block cell.
    /// </summary>
    /// <param name="formulaId">The formula identifier (SensorID in kw1281test, 0-255).</param>
    /// <param name="a">High byte (A).</param>
    /// <param name="b">Low byte (B).</param>
    /// <returns>A decoded measurement, or null if the formula ID is the padding marker (0x25).</returns>
    public VagMeasuredValue? TryDecodeCell(byte formulaId, byte a, byte b)
    {
        // Formula 0x25 (37) is the documented padding marker in kw1281test.
        // It is not a real VAG measuring-block formula, but when it appears
        // in non-trailing positions it should be preserved as unsupported.
        // Trailing padding removal is handled in DecodeGroupRead.

        var decoded = DecodeFormula(formulaId, a, b);
        if (decoded is null)
        {
            // Unknown formula: preserve raw bytes, mark as unsupported.
            return new VagMeasuredValue
            {
                FormulaId = formulaId,
                RawA = a,
                RawB = b,
                IsSupported = false,
                DecodedText = $"({formulaId} {a} {b})",
                Unit = string.Empty,
                SourceProvenance = "kw1281test formula table (MIT, Greg Menounos, commit 1725b4fa)"
            };
        }

        return new VagMeasuredValue
        {
            FormulaId = formulaId,
            RawA = a,
            RawB = b,
            IsSupported = true,
            DecodedText = decoded.Value.Text,
            Unit = decoded.Value.Unit,
            NumericValue = decoded.Value.NumericValue,
            SourceProvenance = "kw1281test formula table (MIT, Greg Menounos, commit 1725b4fa)"
        };
    }

    /// <summary>
    /// Decodes a full measuring block response (group read) from KWP2000 service 0x21.
    /// The response body format: [localIdentifier echo][cell triples...] padded to 8 cells with 0x25 00 00.
    /// </summary>
    /// <param name="responseBody">Raw response bytes from ReadDataByLocalIdentifier (service 0x21).</param>
    /// <param name="expectedGroupNumber">Expected group number (local identifier echo).</param>
    /// <returns>Decoded measuring block with up to 4 real cells (trailing 0x25 padding removed).</returns>
    public VagMeasuringBlockResult DecodeGroupRead(byte[] responseBody, byte expectedGroupNumber)
    {
        if (responseBody is null || responseBody.Length < 1)
        {
            return new VagMeasuringBlockResult
            {
                GroupNumber = expectedGroupNumber,
                RawResponse = responseBody ?? [],
                IsValid = false,
                ErrorMessage = "Response body is empty",
                Cells = []
            };
        }

        // Validate local identifier echo (first byte should match group number)
        if (responseBody[0] != expectedGroupNumber)
        {
            return new VagMeasuringBlockResult
            {
                GroupNumber = expectedGroupNumber,
                RawResponse = responseBody,
                IsValid = false,
                ErrorMessage = $"Local identifier echo mismatch: expected {expectedGroupNumber:X2}, got {responseBody[0]:X2}",
                Cells = []
            };
        }

        // Remaining bytes should be cell triples (3 bytes each: formulaId, A, B)
        var cellBytes = responseBody.Length > 1 ? responseBody[1..] : Array.Empty<byte>();

        if (cellBytes.Length % 3 != 0)
        {
            return new VagMeasuringBlockResult
            {
                GroupNumber = expectedGroupNumber,
                RawResponse = responseBody,
                IsValid = false,
                ErrorMessage = $"Cell payload length {cellBytes.Length} is not a multiple of 3",
                Cells = []
            };
        }

        var cells = new List<VagMeasuredValue>();
        // First pass: collect all cells including potential padding
        var allCells = new List<(byte FormulaId, byte A, byte B)>();
        for (int i = 0; i + 2 < cellBytes.Length; i += 3)
        {
            allCells.Add((cellBytes[i], cellBytes[i + 1], cellBytes[i + 2]));
        }

        // Second pass: remove only TRAILING padding cells (0x25 00 00)
        while (allCells.Count > 0 &&
               allCells[^1].FormulaId == 0x25 &&
               allCells[^1].A == 0x00 &&
               allCells[^1].B == 0x00)
        {
            allCells.RemoveAt(allCells.Count - 1);
        }

        // Decode remaining cells
        foreach (var (formulaId, a, b) in allCells)
        {
            var decoded = TryDecodeCell(formulaId, a, b);
            if (decoded is not null)
            {
                cells.Add(decoded);
            }
        }

        return new VagMeasuringBlockResult
        {
            GroupNumber = expectedGroupNumber,
            RawResponse = responseBody,
            IsValid = true,
            Cells = cells.ToArray()
        };
    }

    private (string Text, string Unit, double? NumericValue)? DecodeFormula(byte formulaId, byte a, byte b)
    {
        // Ported from kw1281test Blocks/SensorValue.cs switch expression
        // All credit: Greg Menounos (MIT License)
        // Pinned commit: 1725b4fad9b616c7e8967fe9366d1929b65398ae (v1.0.15)

        int u16 = (a << 8) | b;
        int s16 = u16 >= 0x8000 ? u16 - 0x10000 : u16;
        int s8(byte value) => value >= 0x80 ? value - 0x100 : value;

        // Local function for invariant culture formatting
        string Fmt(string format, double value) => value.ToString(format, Invariant.Culture);

        // Format RPM without decimal places when whole number (matches upstream: 0.2 * A * B)
        string FmtRpm(double value) => value == Math.Floor(value) ? value.ToString("F0", Invariant.Culture) : value.ToString("F1", Invariant.Culture);

        return formulaId switch
        {
            1 => ($"{FmtRpm(0.2 * a * b)} rpm", "rpm", 0.2 * a * b),
            2 => ($"{Fmt("F1", a * 0.002 * b)} %", "%", a * 0.002 * b),
            3 => ($"{Fmt("F1", 0.002 * a * b)} Deg", "Deg", 0.002 * a * b),
            4 => ($"{Fmt("F1", Math.Abs(b - 127) * 0.01 * a)} \u00B0{(b > 127 ? "ATDC" : "BTDC")}", "°", Math.Abs(b - 127) * 0.01 * a),
            5 => ($"{Fmt("F1", a * (b - 100) * 0.1)} \u00B0C", "°C", a * (b - 100) * 0.1),
            6 => ($"{Fmt("F1", 0.001 * a * b)} V", "V", 0.001 * a * b),
            7 => ($"{Fmt("F2", 0.01 * a * b)} km/h", "km/h", 0.01 * a * b),
            8 => ($"{Fmt("F1", 0.1 * a * b)}", "", 0.1 * a * b),
            9 => ($"{Fmt("F1", (b - 127) * 0.02 * a)} Deg", "Deg", (b - 127) * 0.02 * a),
            10 => ($"{(b == 0 ? "Cold" : "Warm")}", "", b == 0 ? 0 : 1),
            11 => ($"{Fmt("F1", 0.0001 * a * (b - 128) + 1)}", "", 0.0001 * a * (b - 128) + 1),
            12 => ($"{Fmt("F1", 0.001 * a * b)} \u2126", "\u2126", 0.001 * a * b),
            13 => ($"{Fmt("F1", (b - 127) * 0.001 * a)} mm", "mm", (b - 127) * 0.001 * a),
            14 => ($"{Fmt("F1", 0.005 * a * b)} bar", "bar", 0.005 * a * b),
            15 => ($"{Fmt("F1", 0.01 * a * b)} ms", "ms", 0.01 * a * b),
            16 => ($"{Convert.ToString(a, 2).PadLeft(8, '0')} {Convert.ToString(b, 2).PadLeft(8, '0')}", "", null),
            17 => ($"\"{(char)a}{(char)b}\"", "", null),
            18 => ($"{Fmt("F1", 0.04 * a * b)} mbar", "mbar", 0.04 * a * b),
            19 => ($"{Fmt("F1", a * b * 0.01)} l", "l", a * b * 0.01),
            20 => ($"{Fmt("F1", a * (b - 128) / 128.0)} %", "%", a * (b - 128) / 128.0),
            21 => ($"{Fmt("F1", 0.001 * a * b)} V", "V", 0.001 * a * b),
            22 => ($"{Fmt("F1", 0.001 * a * b)} ms", "ms", 0.01 * a * b),
            23 => ($"{Fmt("F1", b / 256.0 * a)} %", "%", b / 256.0 * a),
            24 => ($"{Fmt("F1", 0.001 * a * b)} A", "A", 0.001 * a * b),
            25 => ($"{Fmt("F1", (b * 1.421) + (a / 182.0))} g/s", "g/s", (b * 1.421) + (a / 182.0)),
            26 => ($"{b - a} C", "C", b - a),
            27 => ($"{Fmt("F1", Math.Abs(b - 128) * 0.01 * a)} \u00B0{(b < 128 ? "ATDC" : "BTDC")}", "°", Math.Abs(b - 128) * 0.01 * a),
            28 => ($"{b - a}", "", b - a),
            29 => ($"{(b < a ? "Map 1" : "Map 2")}", "", null),
            30 => ($"{Fmt("F1", b / 12.0 * a)} Deg k/w", "Deg k/w", b / 12.0 * a),
            31 => ($"{Fmt("F1", b / 2560.0 * a)}", "", b / 2560.0 * a),
            32 => ($"{(b > 128 ? b - 256 : b)}", "", b > 128 ? b - 256 : b),
            33 => ($"{Fmt("F1", a == 0 ? 100.0 * b : 100.0 * b / a)} %", "%", a == 0 ? 100.0 * b : 100.0 * b / a),
            34 => ($"{Fmt("F1", (b - 128) * 0.01 * a)} Deg k/w", "Deg k/w", (b - 128) * 0.01 * a),
            35 => ($"{Fmt("F1", 0.01 * a * b)} l/h", "l/h", 0.01 * a * b),
            36 => ($"{a * 2560 + b * 10} km", "km", a * 2560 + b * 10),
            38 => ($"{Fmt("F1", (b - 128) * 0.001 * a)} Deg k/w", "Deg k/w", (b - 128) * 0.001 * a),
            39 => ($"{Fmt("F1", b / 256.0 * a)} mg/h", "mg/h", b / 256.0 * a),
            40 => ($"{Fmt("F1", b * 0.1 + 25.5 * a - 400)} A", "A", b * 0.1 + 25.5 * a - 400),
            41 => ($"{b + a * 255} Ah", "Ah", b + a * 255),
            42 => ($"{Fmt("F1", b * 0.1 + 25.5 * a - 400)} Kw", "kW", b * 0.1 + 25.5 * a - 400),
            43 => ($"{Fmt("F1", b * 0.1 + 25.5 * a)} V", "V", b * 0.1 + 25.5 * a),
            44 => ($"{a:D2}:{b:D2}", "", null),
            45 => ($"{Fmt("F1", 0.1 * a * b / 100.0)}", "", 0.1 * a * b / 100.0),
            46 => ($"{Fmt("F1", (a * 256 + b - 32768) * 0.00275)} Deg k/w", "Deg k/w", (a * 256 + b - 32768) * 0.00275),
            47 => ($"{Fmt("F0", (b - 128) * a)} ms", "ms", (b - 128) * a),
            48 => ($"{b + a * 255}", "", b + a * 255),
            49 => ($"{Fmt("F1", b / 4.0 * a * 0.1)} mg/h", "mg/h", b / 4.0 * a * 0.1),
            50 => ($"{Fmt("F1", a == 0 ? (b - 128) / 0.01 : (b - 128) / (0.01 * a))} mbar", "mbar", a == 0 ? (b - 128) / 0.01 : (b - 128) / (0.01 * a)),
            51 => ($"{Fmt("F1", ((b - 128) / 255.0) * a)} mg/h", "mg/h", ((b - 128) / 255.0) * a),
            52 => ($"{Fmt("F1", b * 0.02 * a - a)} Nm", "Nm", b * 0.02 * a - a),
            53 => ($"{Fmt("F1", (b - 128) * 1.4222 + 0.006 * a)} g/s", "g/s", (b - 128) * 1.4222 + 0.006 * a),
            54 => ($"{a * 256 + b}", "", a * 256 + b),
            55 => ($"{Fmt("F1", a * b / 200.0)} s", "s", a * b / 200.0),
            56 => ($"{a * 256 + b} WSC", "WSC", a * 256 + b),
            57 => ($"{a * 256 + b + 65536} WSC", "WSC", a * 256 + b + 65536),
            58 => ($"{Fmt("F1", s8(b) * 1.023)} /s", "/s", s8(b) * 1.023),
            59 => ($"{Fmt("F1", (a * 256 + b) / 32768.0)}", "", (a * 256 + b) / 32768.0),
            60 => ($"{Fmt("F1", (a * 256 + b) * 0.01)} sec", "sec", (a * 256 + b) * 0.01),
            61 => ($"{Fmt("F1", a == 0 ? (b - 128) : (b - 128) / (double)a)}", "", a == 0 ? b - 128 : (b - 128) / (double)a),
            62 => ($"{Fmt("F1", 0.256 * a * b)} S", "S", 0.256 * a * b),
            63 => ($"\"{(char)a}{(char)b}\"?", "", null),
            64 => ($"{a + b} \u2126", "\u2126", a + b),
            65 => ($"{Fmt("F1", 0.01 * a * (b - 127))} mm", "mm", 0.01 * a * (b - 127)),
            66 => ($"{Fmt("F1", (a * b) / 511.12)} V", "V", (a * b) / 511.12),
            67 => ($"{Fmt("F1", s16 * 2.5)} Deg", "Deg", s16 * 2.5),
            68 => ($"{Fmt("F1", s16 * 0.1358)} deg/s", "deg/s", s16 * 0.1358),
            69 => ($"{Fmt("F1", s16 * 0.3255)} bar", "bar", s16 * 0.3255),
            70 => ($"{Fmt("F1", s16 * 0.192)} m/s\u00B2", "m/s²", s16 * 0.192),
            71 => ($"{a * b} cm", "cm", a * b),
            72 => ($"{Fmt("F2", (a * 255 + b * (211 - a)) / 4080.0)} V", "V", (a * 255 + b * (211 - a)) / 4080.0),
            73 => ($"{Fmt("F2", a * b * 0.01)} Ohm", "\u2126", a * b * 0.01),
            74 => ($"{Fmt("F1", 0.1 * a * b)} months", "months", 0.1 * a * b),
            75 => ($"{a * 256 + b}", "", a * 256 + b),
            76 => ($"{a * 255 + b} kOhm", "k\u2126", a * 255 + b),
            77 => ($"{Fmt("F2", (255 * a + b * 60) / 4080.0)} V", "V", (255 * a + b * 60) / 4080.0),
            78 => ($"{Fmt("F1", s8(b) * 1.819)} /s", "/s", s8(b) * 1.819),
            79 => ($"{b}", "", b),
            80 => ($"{Fmt("F2", u16 / 100.0)} kOhm", "k\u2126", u16 / 100.0),
            81 => ($"{Fmt("F1", s16 * 0.04375)} Deg", "Deg", s16 * 0.04375),
            82 => ($"{Fmt("F2", s16 * 0.00981)} m/s\u00B2", "m/s²", s16 * 0.00981),
            83 => ($"{Fmt("F2", s16 * 0.01)} bar", "bar", s16 * 0.01),
            84 => ($"{Fmt("F2", s16 * 0.0973)} m/s\u00B2", "m/s²", s16 * 0.0973),
            85 => ($"{Fmt("F2", s16 * 0.002865)} deg/s", "deg/s", s16 * 0.002865),
            86 => ($"{Fmt("F1", a * b * 0.1)} A", "A", a * b * 0.1),
            87 => ($"{Fmt("F1", a * (b - 128) * 0.1)} deg/s", "deg/s", a * (b - 128) * 0.1),
            88 => ($"{Fmt("F2", a * b * 0.01)} kOhm", "k\u2126", a * b * 0.01),
            89 => ($"{a * 256 + b} h", "h", a * 256 + b),
            90 => ($"{Fmt("F1", a * b * 0.1)} kg", "kg", a * b * 0.1),
            91 => ($"{Fmt("F1", a * (b - 128) * 0.1)} Deg", "Deg", a * (b - 128) * 0.1),
            92 => ($"{a * b} km", "km", a * b),
            93 => ($"{Fmt("F2", (b - 128) * a * 0.001)} Nm", "Nm", (b - 128) * a * 0.001),
            94 => ($"{Fmt("F1", a * (b - 128) * 0.1)} Nm", "Nm", a * (b - 128) * 0.1),
            96 => ($"{Fmt("F1", a * b * 0.1)} mbar", "mbar", a * b * 0.1),
            97 => ($"{Fmt("F0", (b - a) * 5)} \u00B0C", "°C", (b - a) * 5),
            98 => ($"{Fmt("F1", a * b * 0.1)} /km", "/km", a * b * 0.1),
            99 => ($"{s16}", "", s16),
            100 => ($"{Fmt("F1", a * b * 0.1)} bar", "bar", a * b * 0.1),
            101 => ($"{Fmt("F3", a * b * 0.001)} l/mm", "l/mm", a * b * 0.001),
            102 => ($"{Fmt("F1", a * b * 0.1)} mm", "mm", a * b * 0.1),
            103 => ($"{Fmt("F2", a + b * 0.05)} V", "V", a + b * 0.05),
            104 => ($"{Fmt("F1", (b - 128) * a * 0.2)} ml", "ml", (b - 128) * a * 0.2),
            105 => ($"{Fmt("F2", (b - 128) * a * 0.01)} m", "m", (b - 128) * a * 0.01),
            106 => ($"{Fmt("F1", (b - 128) * a * 0.1)} km/h", "km/h", (b - 128) * a * 0.1),
            112 => ($"{Fmt("F3", (b - 128) * a * 0.001)} Deg", "Deg", (b - 128) * a * 0.001),
            113 => ($"{Fmt("F2", (b - 128) * a * 0.01)}", "", (b - 128) * a * 0.01),
            114 => ($"{(b - 128) * a} m", "m", (b - 128) * a),
            115 => ($"{s16} W", "W", s16),
            116 => ($"{s16} rpm", "rpm", s16),
            117 => ($"{Fmt("F1", (b - 64) * a * 0.01)} \u00B0C", "°C", (b - 64) * a * 0.01),
            119 => ($"{Fmt("F1", a * b * 0.01)} %", "%", a * b * 0.01),
            120 => ($"{Fmt("F1", a * b * 1.41)} Deg", "Deg", a * b * 1.41),
            121 => ($"{Fmt("F1", (b * 256 + a) * 0.5)}", "", (b * 256 + a) * 0.5),
            122 => ($"{Fmt("F2", (b * 256 + a - 32768) * 0.01)}", "", (b * 256 + a - 32768) * 0.01),
            124 => ($"{Fmt("F1", a * b * 0.1)} mA", "mA", a * b * 0.1),
            125 => ($"{a - b} dB", "dB", a - b),
            126 => ($"{Fmt("F1", a * b * 0.1)}", "", a * b * 0.1),
            127 => ($"{2000 + (b & 0x7F):D4}.{((a & 7) << 1) | (b >> 7):D2}.{a >> 3:D2}", "", null),
            128 => ($"{a * b} rpm", "rpm", a * b),
            129 => ($"{Fmt("F1", a * b / 256.0)} %", "%", a * b / 256.0),
            130 => ($"{Fmt("F2", a * b / 2560.0)} A", "A", a * b / 2560.0),
            131 => ($"{Fmt("F1", a * b * 0.5 - 30)} Deg", "Deg", a * b * 0.5 - 30),
            132 => ($"{Fmt("F1", a * b * 0.5)} Deg", "Deg", a * b * 0.5),
            133 => ($"{Fmt("F2", a * b / 256.0)} V", "V", a * b / 256.0),
            134 => ($"{a * b} km/h", "km/h", a * b),
            135 => ($"{a * b}", "", a * b),
            137 => ($"{Fmt("F2", a * b * 0.01)} ms", "ms", a * b * 0.01),
            138 => ($"{Fmt("F2", a * b * 0.001)} V", "V", a * b * 0.001),
            143 => ($"{Fmt("F1", (b - 128) * a * 0.01)} Deg k/w", "Deg k/w", (b - 128) * a * 0.01),
            144 => ($"{Fmt("F2", a * b * 0.01)} l/h", "l/h", a * b * 0.01),
            145 => ($"{Fmt("F2", a * b * 0.01)}", "", a * b * 0.01),
            146 => ($"{Fmt("F3", 1 + (b - 128) * a * 0.0001)}", "", 1 + (b - 128) * a * 0.0001),
            148 => ($"{Fmt("F1", (b - 128) * a * 0.25)}", "", (b - 128) * a * 0.25),
            149 => ($"{Fmt("F1", (b - 100) * a * 0.1)} \u00B0C", "°C", (b - 100) * a * 0.1),
            150 => ($"{Fmt("F1", (256 * b + a) / 180.0)} g/s", "g/s", (256 * b + a) / 180.0),
            151 => ($"{Fmt("F1", (b - 128) * a * 0.01)} Deg k/w", "Deg k/w", (b - 128) * a * 0.01),
            152 => ($"{Fmt("F1", a * b * 0.025)} mg/h", "mg/h", a * b * 0.025),
            153 => ($"{Fmt("F1", (b - 128) * a / 255.0)} mg/h", "mg/h", (b - 128) * a / 255.0),
            154 => ($"{a * b} Deg", "Deg", a * b),
            155 => ($"{Fmt("F1", a * b * 0.01 - 90)} Deg", "Deg", a * b * 0.01 - 90),
            156 => ($"{u16} cm", "cm", u16),
            157 => ($"{s16} cm", "cm", s16),
            158 => ($"{Fmt("F1", u16 * 0.01)} km/h", "km/h", u16 * 0.01),
            159 => ($"{Fmt("F1", ((b - 127) * 256 + a) * 0.1)} \u00B0C", "°C", ((b - 127) * 256 + a) * 0.1),
            162 => ($"{Fmt("F1", a * b * 0.448)} Deg", "Deg", a * b * 0.448),
            164 => ($"{(b > 100 && b <= 200 ? b - 100 : b)} %", "%", b > 100 && b <= 200 ? b - 100 : b),
            165 => ($"{b * 256 + a - 32768} mA", "mA", b * 256 + a - 32768),
            166 => ($"{Fmt("F1", s16 * 2.5)} deg/s", "deg/s", s16 * 2.5),
            167 => ($"{Fmt("F3", a * b * 0.001)} mOhm", "m\u2126", a * b * 0.001),
            168 => ($"{Fmt("F2", u16 * 0.01)} %", "%", u16 * 0.01),
            169 => ($"{a * b + 200} mV", "mV", a * b + 200),
            170 or 171 => ($"{Fmt("F2", a * b / 2560.0)} g", "g", a * b / 2560.0),
            172 => ($"{a * b} mg/km", "mg/km", a * b),
            173 => ($"{Fmt("F1", a * b * 0.1)} mg/s", "mg/s", a * b * 0.1),
            174 => ($"{Fmt("F2", a * b * 0.01)} km", "km", a * b * 0.01),
            175 => ($"{Fmt("F2", a * b * 0.005)} bar", "bar", a * b * 0.005),
            176 => ($"{Fmt("F1", a * b * 0.1)} ppm", "ppm", a * b * 0.1),
            177 => ($"{(a - 128) * 256 + b} Nm", "Nm", (a - 128) * 256 + b),
            178 => ($"{Fmt("F1", ((a - 128) * 256 + b) * 6.0 / 51)} deg/s", "deg/s", ((a - 128) * 256 + b) * 6.0 / 51),
            179 => ($"{u16 * 10}", "", u16 * 10),
            180 => ($"{Fmt("F1", a * b / 256.0)} kg/h", "kg/h", a * b / 256.0),
            181 => ($"{Fmt("F3", a * b * 0.001)} mg/s", "mg/s", a * b * 0.001),
            107 => ($"{a:X2} {b:X2}", "", null),
            142 => ($"\"{(char)a}{(char)b}\"", "", null),
            161 => ($"{Convert.ToString(a, 2).PadLeft(8, '0')} {Convert.ToString(b, 2).PadLeft(8, '0')}", "", null),
            163 => ($"{a:D2}:{b:D2}", "", null),
            _ => null
        };
    }
}

/// <summary>
/// Result of decoding a single measuring block cell.
/// </summary>
public sealed class VagMeasuredValue
{
    /// <summary>The formula identifier (SensorID) from the ECU.</summary>
    public byte FormulaId { get; init; }

    /// <summary>Raw high byte (A).</summary>
    public byte RawA { get; init; }

    /// <summary>Raw low byte (B).</summary>
    public byte RawB { get; init; }

    /// <summary>True if the formula ID is known and decoded; false for unknown formulas (preserved as raw).</summary>
    public bool IsSupported { get; init; }

    /// <summary>Human-readable decoded text (numeric with unit, or textual/status).</summary>
    public string DecodedText { get; init; } = string.Empty;

    /// <summary>Unit of measurement (e.g., "°C", "rpm", "bar", "%"). Empty for textual/status values.</summary>
    public string Unit { get; init; } = string.Empty;

    /// <summary>Numeric value when applicable; null for textual/status/unsupported formulas.</summary>
    public double? NumericValue { get; init; }

    /// <summary>Source provenance for auditability.</summary>
    public string SourceProvenance { get; init; } = string.Empty;

    public override string ToString() =>
        IsSupported
            ? $"{FormulaId:X2}: {DecodedText}"
            : $"{FormulaId:X2} (unsupported): {DecodedText}";
}

/// <summary>
/// Result of decoding a full KWP2000 measuring block group read (service 0x21).
/// </summary>
public sealed class VagMeasuringBlockResult
{
    /// <summary>Group number that was requested (local identifier).</summary>
    public byte GroupNumber { get; init; }

    /// <summary>Decoded cells (up to 4 real cells; trailing 0x25 padding removed).</summary>
    public VagMeasuredValue[] Cells { get; init; } = [];

    /// <summary>Raw response body from the ECU.</summary>
    public byte[] RawResponse { get; init; } = [];

    /// <summary>True if the response was structurally valid (echo matches, length multiple of 3, etc.).</summary>
    public bool IsValid { get; init; }

    /// <summary>Error message when <see cref="IsValid"/> is false.</summary>
    public string? ErrorMessage { get; init; }

    /// <summary>Number of real cells decoded (excludes trailing padding).</summary>
    public int RealCellCount => Cells.Length;

    public override string ToString() =>
        IsValid
            ? $"Group {GroupNumber:D3}: {RealCellCount} cells [{string.Join(", ", Cells.Select(c => c.ToString()))}]"
            : $"Group {GroupNumber:D3}: INVALID - {ErrorMessage}";
}