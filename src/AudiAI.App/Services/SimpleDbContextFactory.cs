using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace AudiAI.App.Services;

/// <summary>Simple IDbContextFactory implementation for creating DbContext instances.</summary>
public sealed class SimpleDbContextFactory<TContext> : IDbContextFactory<TContext>
    where TContext : DbContext
{
    private readonly DbContextOptions<TContext> _options;

    public SimpleDbContextFactory(DbContextOptions<TContext> options)
    {
        _options = options;
    }

    public TContext CreateDbContext() => (TContext)Activator.CreateInstance(typeof(TContext), _options)!;
}
