using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AudiAI.Storage;

/// <summary>Used by <c>dotnet ef</c> so migrations can be created without starting the WPF app.</summary>
public sealed class AudiAiDbContextFactory : IDesignTimeDbContextFactory<AudiAiDbContext>
{
    public AudiAiDbContext CreateDbContext(string[] args)
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AudiAIDiagnostic");

        Directory.CreateDirectory(directory);
        var databasePath = Path.Combine(directory, "audi-ai-diagnostic.db");

        var options = new DbContextOptionsBuilder<AudiAiDbContext>()
            .UseSqlite($"Data Source={databasePath}")
            .Options;

        return new AudiAiDbContext(options);
    }
}
