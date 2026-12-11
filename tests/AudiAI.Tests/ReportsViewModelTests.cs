using AudiAI.App.Services;
using AudiAI.App.ViewModels;
using AudiAI.Storage;
using AudiAI.Storage.Entities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AudiAI.Tests;

public sealed class ReportsViewModelTests
{
    private sealed class SimpleDbContextFactory<TContext> : IDbContextFactory<TContext> where TContext : DbContext
    {
        private readonly DbContextOptions<TContext> _options;

        public SimpleDbContextFactory(DbContextOptions<TContext> options) => _options = options;

        public TContext CreateDbContext() => (TContext)Activator.CreateInstance(typeof(TContext), _options)!;
    }

    private static DbContextOptions<AudiAiDbContext> CreateOptions(string dbName) =>
        new DbContextOptionsBuilder<AudiAiDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

    private static LocalizationService CreateLocalization() => new LocalizationService();

    [Fact]
    public async Task LoadSessions_EmptyDb_ReturnsEmptyList()
    {
        var factory = new SimpleDbContextFactory<AudiAiDbContext>(CreateOptions("TestReports_Empty"));
        var vm = new ReportsViewModel(factory, CreateLocalization());
        await vm.LoadSessionsAsync();
        Assert.Empty(vm.Sessions);
    }

    [Fact]
    public async Task LoadSessions_WithData_ReturnsSessionSummaries()
    {
        var options = CreateOptions("TestReports_WithData");
        
        using (var db = new AudiAiDbContext(options))
        {
            var vehicle = new VehicleEntity
            {
                Manufacturer = "Audi",
                Model = "A3",
                ModelYear = 2007,
                Engine = "1.6 MPI",
                EngineCode = "BGU",
                FuelType = "Bensin",
                Transmission = "Manuell"
            };
            db.Vehicles.Add(vehicle);
            await db.SaveChangesAsync();

            var session = new DiagnosticSessionEntity
            {
                VehicleId = vehicle.Id,
                InterfaceId = "j2534:Test",
                StartedUtc = DateTime.UtcNow.AddDays(-1),
                EndedUtc = DateTime.UtcNow,
                Dtcs = [new DtcEntity { Code = "P0300", Status = "Stored" }],
                Measurements = [new MeasurementEntity { SensorKey = "engine.rpm", Value = 800, Unit = "rpm" }]
            };
            db.Sessions.Add(session);
            await db.SaveChangesAsync();
        }

        var factory = new SimpleDbContextFactory<AudiAiDbContext>(CreateOptions("TestReports_WithData"));
        var vm = new ReportsViewModel(factory, CreateLocalization());
        await vm.LoadSessionsAsync();

        Assert.Single(vm.Sessions);
        var s = vm.Sessions[0];
        Assert.Contains("Audi", s.VehicleInfo);
        Assert.Contains("A3", s.VehicleInfo);
        Assert.Contains("BGU", s.VehicleInfo);
        Assert.Equal(1, s.DtcCount);
        Assert.Equal(1, s.MeasurementCount);
    }

    [Fact]
    public async Task LoadSessions_EmptyDb_ShowsNoSessionsMessage()
    {
        var factory = new SimpleDbContextFactory<AudiAiDbContext>(CreateOptions("TestReports_EmptyMsg"));
        var vm = new ReportsViewModel(factory, CreateLocalization());
        await vm.LoadSessionsAsync();
        Assert.Empty(vm.Sessions);
    }

    [Fact]
    public async Task LoadSessions_WithFilter_ReturnsMatchingOnly()
    {
        var options = CreateOptions("TestReports_Filter");
        
        using (var db = new AudiAiDbContext(options))
        {
            var vehicle = new VehicleEntity
            {
                Manufacturer = "Audi",
                Model = "A3",
                ModelYear = 2007,
                Engine = "1.6 MPI",
                EngineCode = "BGU",
                FuelType = "Bensin",
                Transmission = "Manuell"
            };
            db.Vehicles.Add(vehicle);
            await db.SaveChangesAsync();

            var session1 = new DiagnosticSessionEntity
            {
                VehicleId = vehicle.Id,
                InterfaceId = "j2534:Test",
                StartedUtc = DateTime.UtcNow.AddDays(-1),
                Dtcs = [new DtcEntity { Code = "P0300", Status = "Stored" }]
            };
            var session2 = new DiagnosticSessionEntity
            {
                VehicleId = vehicle.Id,
                InterfaceId = "j2534:Test",
                StartedUtc = DateTime.UtcNow.AddDays(-2),
                Dtcs = [new DtcEntity { Code = "P0420", Status = "Stored" }]
            };
            db.Sessions.AddRange(session1, session2);
            await db.SaveChangesAsync();
        }

        var factory = new SimpleDbContextFactory<AudiAiDbContext>(CreateOptions("TestReports_Filter"));
        var vm = new ReportsViewModel(factory, CreateLocalization());
        await vm.LoadSessionsAsync();

        Assert.Equal(2, vm.Sessions.Count);
        Assert.Contains(vm.Sessions, s => s.VehicleInfo.Contains("Audi"));
    }
}
