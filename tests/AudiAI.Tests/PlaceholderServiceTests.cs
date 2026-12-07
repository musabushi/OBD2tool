using AudiAI.AI;
using AudiAI.Core.Abstractions;
using AudiAI.Reporting;
using AudiAI.Vehicle;
using Xunit;

namespace AudiAI.Tests;

public sealed class PlaceholderServiceTests
{
    [Fact]
    public async Task AiMechanic_RefusesToProduceAdviceWithoutAProvider()
    {
        var service = new UnavailableAiMechanicService();

        var result = await service.AnalyzeAsync(new AiMechanicRequest
        {
            Vehicle = AudiA3_8P_Bgu.Create()
        });

        Assert.False(result.Available);
        Assert.DoesNotContain("orsak", result.Summary, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ReportGenerator_ReportsFailureInsteadOfWritingAnEmptyReport()
    {
        var generator = new UnavailableReportGenerator();
        var outputPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".pdf");

        var result = await generator.GenerateAsync(
            new ReportRequest { Title = "Test", Vehicle = AudiA3_8P_Bgu.Create() },
            outputPath);

        Assert.False(result.Success);
        Assert.False(File.Exists(outputPath));
    }

    [Fact]
    public void AiProviderSettings_AreNotConfiguredByDefault()
    {
        var settings = new AiProviderSettings();

        Assert.Equal(AiProviderKind.None, settings.Provider);
        Assert.False(settings.IsConfigured);
        Assert.DoesNotContain("sk-", settings.ApiKeyEnvironmentVariable, StringComparison.Ordinal);
    }
}
