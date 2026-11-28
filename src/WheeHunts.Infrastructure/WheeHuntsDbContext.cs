using Microsoft.EntityFrameworkCore;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Hunts;
using WheeHunts.Domain.Play;

namespace WheeHunts.Infrastructure;

public sealed class WheeHuntsDbContext(DbContextOptions<WheeHuntsDbContext> options) : DbContext(options)
{
    public DbSet<Blueprint> Blueprints => Set<Blueprint>();

    public DbSet<Hunt> Hunts => Set<Hunt>();

    public DbSet<Session> Sessions => Set<Session>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(WheeHuntsDbContext).Assembly);
}
