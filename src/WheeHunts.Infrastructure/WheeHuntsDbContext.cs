using Microsoft.EntityFrameworkCore;
using WheeHunts.Domain.Blueprints;

namespace WheeHunts.Infrastructure;

public sealed class WheeHuntsDbContext(DbContextOptions<WheeHuntsDbContext> options) : DbContext(options)
{
    public DbSet<Blueprint> Blueprints => Set<Blueprint>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(WheeHuntsDbContext).Assembly);
}
