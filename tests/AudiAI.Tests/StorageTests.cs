using AudiAI.Storage;
using AudiAI.Storage.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AudiAI.Tests;

public sealed class StorageTests
{
    private static (SqliteConnection Connection, AudiAiDbContext Context) CreateDatabase()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var options = new DbContextOptionsBuilder<AudiAiDbContext>()
            .UseSqlite(connection)
            .Options;

        return (connection, new AudiAiDbContext(options));
    }

    [Fact]
    public void Migrations_ApplyToAnEmptyDatabase()
    {
        var (connection, context) = CreateDatabase();
        using (connection)
        using (context)
        {
            context.Database.Migrate();

            var applied = context.Database.GetAppliedMigrations().ToList();
            Assert.NotEmpty(applied);
        }
    }

    [Fact]
    public void Vehicle_CanBeSavedAndReadBack()
    {
        var (connection, context) = CreateDatabase();
        using (connection)
        using (context)
        {
            context.Database.Migrate();

            context.Vehicles.Add(new VehicleEntity
            {
                Manufacturer = "Audi",
                Model = "A3 8P",
                ModelYear = 2007,
                Engine = "1.6 MPI",
                EngineCode = "BGU",
                FuelType = "Bensin",
                Transmission = "Manuell"
            });

            context.SaveChanges();

            var stored = Assert.Single(context.Vehicles);
            Assert.Equal("BGU", stored.EngineCode);
        }
    }

    [Fact]
    public void Session_WithDtcAndMeasurement_IsPersisted()
    {
        var (connection, context) = CreateDatabase();
        using (connection)
        using (context)
        {
            context.Database.Migrate();

            var vehicle = new VehicleEntity
            {
                Manufacturer = "Audi",
                Model = "A3 8P",
                ModelYear = 2007,
                Engine = "1.6 MPI",
                EngineCode = "BGU",
                FuelType = "Bensin",
                Transmission = "Manuell"
            };
            context.Vehicles.Add(vehicle);
            context.SaveChanges();

            var session = new DiagnosticSessionEntity
            {
                VehicleId = vehicle.Id,
                InterfaceId = "j2534:Test",
                Dtcs = [new DtcEntity { Code = "P0300", Status = "Stored" }],
                Measurements = [new MeasurementEntity { SensorKey = "engine.rpm", Value = 850, Unit = "rpm" }]
            };
            context.Sessions.Add(session);
            context.SaveChanges();

            var stored = context.Sessions
                .Include(s => s.Dtcs)
                .Include(s => s.Measurements)
                .Single();

            Assert.Single(stored.Dtcs);
            Assert.Equal("P0300", stored.Dtcs[0].Code);
            Assert.Single(stored.Measurements);
        }
    }
}
