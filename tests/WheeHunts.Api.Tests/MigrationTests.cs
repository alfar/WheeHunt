using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Testcontainers.PostgreSql;
using WheeHunts.Infrastructure;

namespace WheeHunts.Api.Tests;

/// <summary>
/// The migrations are checked against a real, empty database (needs Docker). The hunt-first change replaced the whole
/// migration set without converting data (nothing had been released). <c>BlueprintDetails</c> is the first migration that
/// converts rows, and has an old-shape case below; add one for every later migration that changes data that exists.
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

    /// <summary>
    /// The recipe document of a public blueprint (old shape, one jsonb column) becomes plain columns and one row per material
    /// or tool; a blueprint without one just gets Reusable = false.
    /// </summary>
    [Fact]
    public async Task Recipe_documents_become_columns_and_material_rows()
    {
        await using var db = NewContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261211235250_PublicBlueprints", TestContext.Current.CancellationToken);

        const string recipe = "11111111-1111-1111-1111-111111111111";
        const string plain = "22222222-2222-2222-2222-222222222222";
        // A plain command: ExecuteSqlRaw would read the braces of the JSON as format placeholders.
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using (var insert = connection.CreateCommand())
        {
            insert.CommandText = """
            INSERT INTO plans ("Id", "OwnerId", "Title", "CharactersJson", "ItemsJson", "RulesJson", "CreatedAt", "UpdatedAt", "Kind", "IsPublic", "RecipeJson")
            VALUES ('11111111-1111-1111-1111-111111111111', '33333333-3333-3333-3333-333333333333', 'Recipe', '[]', '[]', '{}', now(), now(), 'blueprint', TRUE,
                    '{"ageMin":8,"ageMax":14,"prepMinutes":25,"materials":[{"id":"paper","quantity":2,"optional":false},{"id":"card-stock","quantity":1,"optional":true}],"tools":["printer"],"yields":"code-word","reusable":true}'::jsonb);
            INSERT INTO plans ("Id", "OwnerId", "Title", "CharactersJson", "ItemsJson", "RulesJson", "CreatedAt", "UpdatedAt", "Kind", "IsPublic")
            VALUES ('22222222-2222-2222-2222-222222222222', '33333333-3333-3333-3333-333333333333', 'Plain', '[]', '[]', '{}', now(), now(), 'blueprint', FALSE);
            """;
            await insert.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }

        await connection.CloseAsync();
        await migrator.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("8-14/25/code-word/true", await Scalar<string>(db, $"""
            SELECT "AgeMin" || '-' || "AgeMax" || '/' || "PrepMinutes" || '/' || "Yields" || '/' || "Reusable"::text AS "Value" FROM plans WHERE "Id" = '{recipe}'
            """));
        Assert.Equal("Material:card-stock:1:true,Material:paper:2:false,Tool:printer:1:false", await Scalar<string>(db, $"""
            SELECT string_agg("Kind" || ':' || "MaterialId" || ':' || "Quantity" || ':' || "Optional"::text, ',' ORDER BY "Kind", "MaterialId") AS "Value"
            FROM blueprint_materials WHERE "BlueprintId" = '{recipe}'
            """));
        Assert.Equal("false", await Scalar<string>(db, $"""SELECT "Reusable"::text AS "Value" FROM plans WHERE "Id" = '{plain}'"""));
        Assert.Equal(0, await Scalar<int>(db, $"""SELECT COUNT(*)::int AS "Value" FROM blueprint_materials WHERE "BlueprintId" = '{plain}'"""));
        Assert.False(db.Database.HasPendingModelChanges());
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
