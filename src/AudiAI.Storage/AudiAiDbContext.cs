using AudiAI.Storage.Entities;
using Microsoft.EntityFrameworkCore;

namespace AudiAI.Storage;

/// <summary>SQLite persistence for vehicles, sessions, fault codes, measurements and analyses.</summary>
public sealed class AudiAiDbContext : DbContext
{
    public AudiAiDbContext(DbContextOptions<AudiAiDbContext> options)
        : base(options)
    {
    }

    public DbSet<VehicleEntity> Vehicles => Set<VehicleEntity>();

    public DbSet<EcuEntity> Ecus => Set<EcuEntity>();

    public DbSet<DiagnosticSessionEntity> Sessions => Set<DiagnosticSessionEntity>();

    public DbSet<DtcEntity> Dtcs => Set<DtcEntity>();

    public DbSet<MeasurementEntity> Measurements => Set<MeasurementEntity>();

    public DbSet<AiAnalysisEntity> AiAnalyses => Set<AiAnalysisEntity>();

    public DbSet<RepairNoteEntity> RepairNotes => Set<RepairNoteEntity>();

    public DbSet<InterfaceEntity> Interfaces => Set<InterfaceEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<VehicleEntity>(entity =>
        {
            entity.Property(x => x.Manufacturer).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Model).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Engine).HasMaxLength(64).IsRequired();
            entity.Property(x => x.EngineCode).HasMaxLength(16).IsRequired();
            entity.Property(x => x.FuelType).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Transmission).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Vin).HasMaxLength(17);
            entity.HasIndex(x => x.Vin).IsUnique();
        });

        modelBuilder.Entity<EcuEntity>(entity =>
        {
            entity.Property(x => x.Name).HasMaxLength(128).IsRequired();
            entity.Property(x => x.Address).HasMaxLength(16);
            entity.Property(x => x.PartNumber).HasMaxLength(64);
            entity.Property(x => x.SoftwareVersion).HasMaxLength(64);
            entity.HasOne<VehicleEntity>()
                .WithMany(v => v.Ecus)
                .HasForeignKey(x => x.VehicleId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DiagnosticSessionEntity>(entity =>
        {
            entity.Property(x => x.InterfaceId).HasMaxLength(128).IsRequired();
            entity.HasOne<VehicleEntity>()
                .WithMany(v => v.Sessions)
                .HasForeignKey(x => x.VehicleId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => x.StartedUtc);
        });

        modelBuilder.Entity<DtcEntity>(entity =>
        {
            entity.Property(x => x.Code).HasMaxLength(16).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(16).IsRequired();
            entity.Property(x => x.EcuName).HasMaxLength(128);
            entity.HasOne<DiagnosticSessionEntity>()
                .WithMany(s => s.Dtcs)
                .HasForeignKey(x => x.SessionId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.SessionId, x.Code });
        });

        modelBuilder.Entity<MeasurementEntity>(entity =>
        {
            entity.Property(x => x.SensorKey).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Unit).HasMaxLength(16).IsRequired();
            entity.HasOne<DiagnosticSessionEntity>()
                .WithMany(s => s.Measurements)
                .HasForeignKey(x => x.SessionId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.SessionId, x.SensorKey, x.RecordedUtc });
        });

        modelBuilder.Entity<AiAnalysisEntity>(entity =>
        {
            entity.Property(x => x.Provider).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Model).HasMaxLength(128).IsRequired();
            entity.HasOne<DiagnosticSessionEntity>()
                .WithMany(s => s.AiAnalyses)
                .HasForeignKey(x => x.SessionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RepairNoteEntity>(entity =>
        {
            entity.Property(x => x.Text).IsRequired();
            entity.HasOne<VehicleEntity>()
                .WithMany(v => v.RepairNotes)
                .HasForeignKey(x => x.VehicleId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<InterfaceEntity>(entity =>
        {
            entity.Property(x => x.DisplayName).HasMaxLength(128).IsRequired();
            entity.Property(x => x.Technology).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Vendor).HasMaxLength(128);
            entity.Property(x => x.LibraryPath).HasMaxLength(512);
            entity.Property(x => x.Bitness).HasMaxLength(16);
            entity.Property(x => x.Availability).HasMaxLength(32);
        });
    }
}
