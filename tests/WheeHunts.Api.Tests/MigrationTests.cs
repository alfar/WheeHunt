using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Testcontainers.PostgreSql;
using WheeHunts.Infrastructure;

namespace WheeHunts.Api.Tests;

/// <summary>
/// The migrations are checked against a real, empty database (needs Docker). There is no old-shape case: the hunt-first
/// change replaced the whole migration set, and no data was converted (nothing had been released). Add an old-shape case
/// here the day a migration has to change data that exists.
/// </summary>
public sealed class MigrationTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17").Build();

    public async ValueTask InitializeAsync() => await _postgres.StartAsync();

    public async ValueTask DisposeAsync() => await _postgres.DisposeAsync();

    private WheeHuntsDbContext NewContext() =>
        new(new DbContextOptionsBuilder<WheeHuntsDbContext>().UseNpgsql(_postgres.GetConnectionString()).Options);

    private static async Task<T> Scalar<T>(WheeHuntsDbContext db, string sql) =>
        await db.Database.SqlQueryRaw<T>(sql).SingleAsync(TestContext.Current.CancellationToken);

    [Fact]
    public async Task The_migrations_build_the_database_the_model_describes()
    {
        await using var db = NewContext();

        await db.GetService<IMigrator>().MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);

        // Nothing is left over: the model and the migrations agree.
        Assert.False(db.Database.HasPendingModelChanges(), "The model has changes that no migration creates.");

        // Hunts and blueprints share one table, and the children hang off it.
        Assert.Equal(1, await Scalar<int>(db, """SELECT COUNT(*)::int AS "Value" FROM information_schema.tables WHERE table_name = 'plans'"""));
        Assert.Equal(0, await Scalar<int>(db, """SELECT COUNT(*)::int AS "Value" FROM information_schema.tables WHERE table_name IN ('blueprints','hunts')"""));

        // The owning keys are required, or removing a child would leave an orphan row.
        Assert.Equal(0, await Scalar<int>(db, """
            SELECT COUNT(*)::int AS "Value" FROM information_schema.columns
            WHERE table_name IN ('scenes','connections','entry_points','session_devices')
              AND column_name IN ('PlanId','HuntId','SessionId') AND is_nullable = 'YES'
            """));
    }

    [Fact]
    public async Task A_hunts_start_token_is_unique()
    {
        await using var db = NewContext();
        await db.GetService<IMigrator>().MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(1, await Scalar<int>(db, """
            SELECT COUNT(*)::int AS "Value" FROM pg_indexes
            WHERE tablename = 'plans' AND indexdef LIKE 'CREATE UNIQUE INDEX%' AND indexdef LIKE '%("StartToken")%'
            """));
    }
}
