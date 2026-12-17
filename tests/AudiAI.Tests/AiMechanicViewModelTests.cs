using System.Text;
using AudiAI.App.Services;
using AudiAI.App.ViewModels;
using AudiAI.AI;
using AudiAI.Communication.ObdII;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Vehicle;
using Xunit;

namespace AudiAI.Tests;

public sealed class AiMechanicViewModelTests
{
    private static AiMechanicViewModel Create(
        FakeSnapshotService snapshot, FakeMechanicService mechanic)
    {
        var registry = VehicleProfileRegistry.CreateDefault();
        registry.SelectProfile("audi-a3-8p-2007-bgu");
        return new AiMechanicViewModel(snapshot, mechanic, registry,
            new AiProviderSettings { Provider = AiProviderKind.None });
    }

    [Fact]
    public async Task NoSession_CannotAnalyzeAndSendsNothing()
    {
        var snapshot = new FakeSnapshotService { IsOpen = false };
        var mechanic = new FakeMechanicService();
        var vm = Create(snapshot, mechanic);

        await vm.RefreshStateAsync();
        await vm.AnalyzeAsync();

        Assert.False(vm.CanAnalyze);
        Assert.Equal(0, snapshot.CaptureCalls);
        Assert.Null(mechanic.LastRequest);
        Assert.Contains("Frånkopplad", vm.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Analyze_BuildsRequestFromSnapshot_AndShowsHypotheses()
    {
        var snapshot = new FakeSnapshotService
        {
            IsOpen = true,
            Result = new SnapshotResult(
                ReadingStatus.Live,
                new DiagnosticSnapshot(
                    AudiA3_8P_Bgu.Create(),
                    "WAUZZZ8P37A123456",
                    [new DtcRecord { Code = "P0300" }],
                    [new SensorReading { Key = "engine.rpm", Value = 800, Unit = "rpm" }],
                    DateTimeOffset.UtcNow),
                "1 felkod, 1 livevärde.")
        };
        var mechanic = new FakeMechanicService
        {
            Result = new AiMechanicResult(
                true, "1 hypotes.", "Detalj", [new AiHypothesis
                {
                    Id = "misfire.vacuum-leak",
                    Title = "Tjuvluft",
                    Strength = AiHypothesisStrength.Strong,
                    Reasoning = "Positivt bränsletrim."
                }],
                "lokal regelmotor")
        };
        var vm = Create(snapshot, mechanic);

        await vm.RefreshStateAsync();
        await vm.AnalyzeAsync();

        Assert.NotNull(mechanic.LastRequest);
        Assert.Equal("P0300", Assert.Single(mechanic.LastRequest!.Dtcs).Code);
        Assert.Equal("engine.rpm", Assert.Single(mechanic.LastRequest.LiveData).Key);
        Assert.Single(vm.Hypotheses);
        Assert.Contains("Analys klar", vm.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UseAiPhrasing_IsOffByDefault_AndPassedToRequest()
    {
        var snapshot = new FakeSnapshotService
        {
            IsOpen = true,
            Result = new SnapshotResult(ReadingStatus.Live,
                new DiagnosticSnapshot(AudiA3_8P_Bgu.Create(), null, [], [], DateTimeOffset.UtcNow),
                "0 felkoder.")
        };
        var mechanic = new FakeMechanicService();
        var vm = Create(snapshot, mechanic);

        Assert.False(vm.UseAiPhrasing);
        await vm.RefreshStateAsync();
        vm.UseAiPhrasing = true;
        await vm.AnalyzeAsync();

        Assert.True(mechanic.LastRequest!.UseAiPhrasing);
    }
}
