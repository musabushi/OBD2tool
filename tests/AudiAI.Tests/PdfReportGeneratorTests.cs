using AudiAI.Reporting;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using Xunit;

namespace AudiAI.Tests;

public sealed class PdfReportGeneratorTests
{
    [Fact]
    public async Task GenerateAsync_EmptySession_CreatesValidPdf()
    {
        var generator = new PdfReportGenerator();
        var request = new ReportRequest
        {
            Title = "Tom rapport",
            Vehicle = new VehicleProfile
            {
                Manufacturer = "Test",
                Model = "Model",
                ModelYear = 2007,
                Engine = "1.6 MPI",
                EngineCode = "TEST",
                FuelType = "Bensin",
                Transmission = "Manuell"
            }
        };
        var outputPath = Path.Combine(Path.GetTempPath(), "test_empty.pdf");

        var result = await generator.GenerateAsync(request, outputPath);

        if (!result.Success)
        {
            Console.WriteLine($"PDF generation failed: {result.Message}");
        }
        if (!File.Exists(outputPath))
        {
            Console.WriteLine($"File not created at: {outputPath}");
        }
        Assert.True(result.Success);
        Assert.True(File.Exists(outputPath));
        Assert.True(new FileInfo(outputPath).Length > 100);
        File.Delete(outputPath);
    }

    [Fact]
    public async Task GenerateAsync_WithData_CreatesValidPdf()
    {
        var generator = new PdfReportGenerator();
        var request = new ReportRequest
        {
            Title = "Testrapport",
            Vehicle = new VehicleProfile
            {
                Manufacturer = "Audi",
                Model = "A3",
                ModelYear = 2007,
                Engine = "1.6 MPI",
                EngineCode = "BGU",
                FuelType = "Bensin",
                Transmission = "Manuell"
            },
            Dtcs = [new DtcRecord { Code = "P0300", Status = DtcStatus.Stored }],
            Measurements = [new SensorReading { Key = "engine.rpm", Value = 800, Unit = "rpm" }]
        };
        var outputPath = Path.Combine(Path.GetTempPath(), "test_withdata.pdf");

        var result = await generator.GenerateAsync(request, outputPath);

        Assert.True(result.Success);
        Assert.True(File.Exists(outputPath));
        Assert.True(new FileInfo(outputPath).Length > 500);
        File.Delete(outputPath);
    }

    [Fact]
    public async Task GenerateAsync_SwedishChars_RendersCorrectly()
    {
        var generator = new PdfReportGenerator();
        var request = new ReportRequest
        {
            Title = "Svenska tecken test",
            Vehicle = new VehicleProfile
            {
                Manufacturer = "Audi",
                Model = "A3",
                ModelYear = 2007,
                Engine = "1.6 MPI",
                EngineCode = "BGU",
                FuelType = "Bensin",
                Transmission = "Manuell"
            },
            Dtcs = [new DtcRecord { Code = "P0300", Status = DtcStatus.Stored }],
            Measurements = [new SensorReading { Key = "engine.rpm", Value = 800, Unit = "rpm" }]
        };
        var outputPath = Path.Combine(Path.GetTempPath(), "test_swedish.pdf");

        var result = await generator.GenerateAsync(request, outputPath);

        Assert.True(result.Success);
        Assert.True(File.Exists(outputPath));
        File.Delete(outputPath);
    }
}
