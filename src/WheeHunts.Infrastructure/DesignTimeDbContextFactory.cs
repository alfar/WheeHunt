using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace WheeHunts.Infrastructure;

/// <summary>
/// Used only by `dotnet ef` to create migrations. Generating a migration does not connect to the
/// database, so the fallback connection string carries no credentials. To script or apply migrations
/// against a real database, set WHEEHUNTS_DESIGN_CONNECTION in your own environment.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<WheeHuntsDbContext>
{
    public WheeHuntsDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("WHEEHUNTS_DESIGN_CONNECTION")
            ?? "Host=localhost;Database=wheehunts_design";

        var options = new DbContextOptionsBuilder<WheeHuntsDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new WheeHuntsDbContext(options);
    }
}
