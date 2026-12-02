using Media.Domain.Assets;
using Media.Infrastructure.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Media.Infrastructure;

public class MediaContext(DbContextOptions<MediaContext> options) : DbContext(options)
{
    /// <summary>
    /// The context owns the "media" schema, so it shares a database with the other contexts without
    /// sharing tables or migrations.
    /// </summary>
    public const string Schema = "media";

    public DbSet<MediaAsset> Assets { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.AddAssets();
    }
}

internal static class MediaContextOptions
{
    /// <summary>Keeps this context's migration history in its own schema, separate from other contexts.</summary>
    public static void Configure(Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure.NpgsqlDbContextOptionsBuilder npgsql) =>
        npgsql.MigrationsHistoryTable("__EFMigrationsHistory", MediaContext.Schema);
}

/// <summary>
/// Used only by `dotnet ef` to create migrations. Generating a migration does not connect to the
/// database, so the fallback connection string carries no credentials. To script or apply migrations
/// against a real database, set WHEEHUNTS_DESIGN_CONNECTION.
/// </summary>
internal sealed class MediaContextFactory : IDesignTimeDbContextFactory<MediaContext>
{
    public MediaContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("WHEEHUNTS_DESIGN_CONNECTION")
            ?? "Host=localhost;Database=wheehunts_design";

        var options = new DbContextOptionsBuilder<MediaContext>()
            .UseNpgsql(connectionString, MediaContextOptions.Configure)
            .Options;

        return new MediaContext(options);
    }
}
