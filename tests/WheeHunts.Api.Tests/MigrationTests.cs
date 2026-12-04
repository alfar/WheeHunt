using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Testcontainers.PostgreSql;
using WheeHunts.Infrastructure;

namespace WheeHunts.Api.Tests;

/// <summary>
/// Migrations change data, so they are tested against a real database that is seeded the way an existing
/// installation looks, not only against an empty one. Needs Docker.
/// </summary>
public sealed class MigrationTests : IAsyncLifetime
{
    private const string BeforePlay = "20261128083121_InitialCreate";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17").Build();

    public async ValueTask InitializeAsync() => await _postgres.StartAsync();

    public async ValueTask DisposeAsync() => await _postgres.DisposeAsync();

    private WheeHuntsDbContext NewContext() =>
        new(new DbContextOptionsBuilder<WheeHuntsDbContext>().UseNpgsql(_postgres.GetConnectionString()).Options);

    private static async Task<T> Scalar<T>(WheeHuntsDbContext db, string sql) =>
        await db.Database.SqlQueryRaw<T>(sql).SingleAsync(TestContext.Current.CancellationToken);

    [Fact]
    public async Task Upgrading_an_existing_database_removes_orphaned_scenes_and_keeps_everything_else()
    {
        await using var db = NewContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(BeforePlay, TestContext.Current.CancellationToken);

        // The old shape: removing a scene used to leave it behind with a NULL blueprint key, and so
        // did the connections that touched it.
        var (blueprint, owner) = (Guid.NewGuid(), Guid.NewGuid());
        var (kept1, kept2, orphan) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var (keptConnection, orphanConnection) = (Guid.NewGuid(), Guid.NewGuid());
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO blueprints ("Id","OwnerId","Title","CreatedAt","UpdatedAt")
              VALUES ({blueprint},{owner},'Old plan', now(), now());
            INSERT INTO scenes ("Id","Title","Medium","BlueprintId") VALUES
              ({kept1},'Kept 1','Virtual',{blueprint}),
              ({kept2},'Kept 2','Virtual',{blueprint}),
              ({orphan},'Orphan','Virtual',NULL);
            INSERT INTO connections ("Id","FromSceneId","ToSceneId","Enforced","BlueprintId") VALUES
              ({keptConnection},{kept1},{kept2},false,{blueprint}),
              ({orphanConnection},{kept1},{orphan},false,NULL);
            """, TestContext.Current.CancellationToken);

        await migrator.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(2, await Scalar<int>(db, """SELECT COUNT(*)::int AS "Value" FROM scenes"""));
        Assert.Equal(0, await Scalar<int>(db, $"""SELECT COUNT(*)::int AS "Value" FROM scenes WHERE "Id" = '{orphan}'"""));
        Assert.Equal(1, await Scalar<int>(db, """SELECT COUNT(*)::int AS "Value" FROM connections"""));
        Assert.Equal(1, await Scalar<int>(db, $"""SELECT COUNT(*)::int AS "Value" FROM connections WHERE "Id" = '{keptConnection}'"""));

        // Existing rows get valid, empty content (an empty string is not valid jsonb).
        Assert.Equal("[]", await Scalar<string>(db, $"""SELECT "BlocksJson"::text AS "Value" FROM scenes WHERE "Id" = '{kept1}'"""));
        Assert.Equal("[]", await Scalar<string>(db, $"""SELECT "SetupBlocksJson"::text AS "Value" FROM scenes WHERE "Id" = '{kept1}'"""));
        Assert.Equal("[]", await Scalar<string>(db, $"""SELECT "CharactersJson"::text AS "Value" FROM blueprints WHERE "Id" = '{blueprint}'"""));
        Assert.Equal("{}", await Scalar<string>(db, $"""SELECT "RulesJson"::text AS "Value" FROM blueprints WHERE "Id" = '{blueprint}'"""));
        Assert.Equal("[]", await Scalar<string>(db, $"""SELECT "ItemsJson"::text AS "Value" FROM blueprints WHERE "Id" = '{blueprint}'"""));

        // The keys are required from now on.
        Assert.Equal(0, await Scalar<int>(db, """
            SELECT COUNT(*)::int AS "Value" FROM information_schema.columns
            WHERE table_name IN ('scenes','connections','entry_points','session_devices')
              AND column_name IN ('BlueprintId','HuntId','SessionId') AND is_nullable = 'YES'
            """));

        // And the upgraded data loads through the model.
        var loaded = await db.Blueprints.Include(b => b.Scenes).Include(b => b.Connections).SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, loaded.Scenes.Count);
        Assert.Empty(loaded.Characters);
        Assert.Empty(loaded.Items);
        Assert.Empty(loaded.Rules.Interactions);
        Assert.All(loaded.Scenes, s => Assert.Empty(s.Blocks));
    }

    [Fact]
    public async Task Upgrading_gives_cards_that_were_already_printed_a_distinct_typeable_code()
    {
        await using var db = NewContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261129001350_SetupBlocks", TestContext.Current.CancellationToken);

        var (blueprint, owner, hunt) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var scenes = Enumerable.Range(0, 5).Select(_ => Guid.NewGuid()).ToList();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO blueprints ("Id","OwnerId","Title","CreatedAt","UpdatedAt") VALUES ({blueprint},{owner},'Old plan', now(), now());
            INSERT INTO hunts ("Id","OwnerId","BlueprintId","Name","CreatedAt","UpdatedAt") VALUES ({hunt},{owner},{blueprint},'Old hunt', now(), now());
            """, TestContext.Current.CancellationToken);
        foreach (var (scene, i) in scenes.Select((s, i) => (s, i)))
        {
            var token = $"token-{i}";
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO scenes ("Id","Title","Medium","BlueprintId") VALUES ({scene},'Scene','Virtual',{blueprint});
                INSERT INTO entry_points ("Id","SceneId","Token","HuntId") VALUES ({Guid.NewGuid()},{scene},{token},{hunt});
                """, TestContext.Current.CancellationToken);
        }

        var connection = Guid.NewGuid();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO connections ("Id","FromSceneId","ToSceneId","Enforced","BlueprintId") VALUES ({connection},{scenes[0]},{scenes[1]},true,{blueprint});
            """, TestContext.Current.CancellationToken);

        await migrator.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);

        // Existing hunts have no photos (an empty string is not valid jsonb), and existing connections no unlock condition.
        Assert.Equal("{}", await Scalar<string>(db, $"""SELECT "SlotsJson"::text AS "Value" FROM hunts WHERE "Id" = '{hunt}'"""));
        Assert.Equal(1, await Scalar<int>(db, $"""SELECT COUNT(*)::int AS "Value" FROM connections WHERE "Id" = '{connection}' AND "UnlockWhenJson" IS NULL AND "Enforced" """));
        var loadedHunt = await db.Hunts.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Empty(loadedHunt.SlotPhotos);
        var loadedConnection = (await db.Blueprints.Include(b => b.Connections).SingleAsync(TestContext.Current.CancellationToken)).Connections.Single();
        Assert.Null(loadedConnection.UnlockWhen);
        Assert.True(loadedConnection.Enforced);

        Assert.Equal(5, await Scalar<int>(db, """SELECT COUNT(DISTINCT "Code")::int AS "Value" FROM entry_points"""));
        Assert.Equal(0, await Scalar<int>(db, """SELECT COUNT(*)::int AS "Value" FROM entry_points WHERE "Code" !~ '^[0-9A-F]{{8}}$'"""));
        Assert.Equal(5, (await db.Set<WheeHunts.Domain.Hunts.EntryPoint>().ToListAsync(TestContext.Current.CancellationToken)).Count);
    }

    [Fact]
    public async Task Upgrading_an_empty_database_works()
    {
        await using var db = NewContext();

        await db.Database.MigrateAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0, await Scalar<int>(db, """SELECT COUNT(*)::int AS "Value" FROM blueprints"""));
        Assert.Empty(await db.Database.GetPendingMigrationsAsync(TestContext.Current.CancellationToken));
    }
}
