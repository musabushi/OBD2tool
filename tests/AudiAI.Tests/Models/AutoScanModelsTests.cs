using AudiAI.Core.Models;
using Xunit;

namespace AudiAI.Tests.Models;

public sealed class AutoScanModelsTests
{
    [Fact]
    public void AutoScanEcuStatus_HasExpectedValues()
    {
        Assert.Equal(0, (int)AutoScanEcuStatus.Ok);
        Assert.Equal(1, (int)AutoScanEcuStatus.Fault);
        Assert.Equal(2, (int)AutoScanEcuStatus.NoResponse);
        Assert.Equal(3, (int)AutoScanEcuStatus.Skipped);
    }

    [Fact]
    public void AutoScanEcuResult_CanBeCreated_WithAllFields()
    {
        var result = new AutoScanEcuResult(
            CanId: 0x7E0,
            Name: "01 – Motor",
            Vin: "WAUZZZ8P17A123456",
            DtcCount: 0,
            Status: AutoScanEcuStatus.Ok,
            Note: "");

        Assert.Equal(0x7E0u, result.CanId);
        Assert.Equal("01 – Motor", result.Name);
        Assert.Equal("WAUZZZ8P17A123456", result.Vin);
        Assert.Equal(0, result.DtcCount);
        Assert.Equal(AutoScanEcuStatus.Ok, result.Status);
        Assert.Equal("", result.Note);
    }

    [Fact]
    public void AutoScanResult_CanBeCreated_WithAllFields()
    {
        var ecuResults = new[]
        {
            new AutoScanEcuResult(0x7E0, "01 – Motor", "VIN123", 0, AutoScanEcuStatus.Ok, ""),
            new AutoScanEcuResult(0x7E1, "02 – Växellåda", "", 0, AutoScanEcuStatus.NoResponse, "Timeout"),
        };

        var started = DateTimeOffset.Now;
        var completed = started.AddMinutes(2);
        var reportPath = @"C:\logs\AutoScan_20261212_143000.txt";

        var result = new AutoScanResult(ecuResults, reportPath, started, completed);

        Assert.Equal(2, result.Results.Count);
        Assert.Equal(reportPath, result.ReportPath);
        Assert.Equal(started, result.StartedAt);
        Assert.Equal(completed, result.CompletedAt);
    }
}