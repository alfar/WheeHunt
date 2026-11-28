using Access.Infrastructure.Abstractions;
using Access.Domain.Users;
using Access.Domain.Users.ValueObjects;
using Access.Infrastructure.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Access.Infrastructure;

public class AccessContext(DbContextOptions<AccessContext> options)
    : DbContext(options),
        IAccessUnitOfWork,
        IRepository<User, UserId>
{
    /// <summary>
    /// The context owns the "access" schema, so it shares a database with the other contexts without
    /// sharing tables or migrations.
    /// </summary>
    public const string Schema = "access";

    public DbSet<User> Users { get; set; }

    public void Add(User aggregate) => Users.Add(aggregate);

    public void Delete(User aggregate) => Users.Remove(aggregate);

    async Task<User?> IRepository<User, UserId>.TryFindAsync(UserId key, CancellationToken cancellationToken) =>
        await Users.FirstOrDefaultAsync(u => u.Id == key, cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.AddUsers();
    }

    public IRepository<TAggregate, TKey> GetRepository<TAggregate, TKey>() =>
        (IRepository<TAggregate, TKey>)this;
}

/// <summary>
/// Used only by `dotnet ef` to create migrations. Generating a migration does not connect to the
/// database, so the fallback connection string carries no credentials. To script or apply migrations
/// against a real database, set WHEEHUNTS_DESIGN_CONNECTION in your own environment.
/// </summary>
internal sealed class AccessContextFactory : IDesignTimeDbContextFactory<AccessContext>
{
    public AccessContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("WHEEHUNTS_DESIGN_CONNECTION")
            ?? "Host=localhost;Database=wheehunts_design";

        var options = new DbContextOptionsBuilder<AccessContext>()
            .UseNpgsql(connectionString, AccessContextOptions.Configure)
            .Options;

        return new AccessContext(options);
    }
}
