using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WheeHunts.Domain.Blueprints;

namespace WheeHunts.Infrastructure.Configurations;

internal sealed class BlueprintConfiguration : IEntityTypeConfiguration<Blueprint>
{
    public void Configure(EntityTypeBuilder<Blueprint> builder)
    {
        builder.ToTable("blueprints");

        // Ids are generated in the domain (GUID v7). ValueGeneratedNever makes EF treat a new child with
        // a pre-set key as Added instead of Modified when it is discovered through the aggregate.
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedNever();

        builder.Property(b => b.OwnerId).IsRequired();
        builder.Property(b => b.Title).HasMaxLength(Blueprint.MaxTitleLength).IsRequired();
        builder.Property(b => b.Description).HasMaxLength(Blueprint.MaxDescriptionLength);
        builder.Property(b => b.Language).HasMaxLength(Blueprint.MaxLanguageLength);
        builder.Property(b => b.CreatedAt).IsRequired();
        builder.Property(b => b.UpdatedAt).IsRequired();
        builder.HasIndex(b => b.OwnerId);

        builder.OwnsOne(b => b.Lineage, lineage =>
        {
            lineage.Property(l => l.SourceBlueprintId).HasColumnName("lineage_source_blueprint_id");
            lineage.Property(l => l.SourceAuthorId).HasColumnName("lineage_source_author_id");
            lineage.Property(l => l.License).HasColumnName("lineage_license").HasMaxLength(100);
        });

        builder.HasMany(b => b.Scenes)
            .WithOne()
            .HasForeignKey("BlueprintId")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(b => b.Connections)
            .WithOne()
            .HasForeignKey("BlueprintId")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(b => b.Scenes).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(b => b.Connections).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class SceneConfiguration : IEntityTypeConfiguration<Scene>
{
    public void Configure(EntityTypeBuilder<Scene> builder)
    {
        builder.ToTable("scenes");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Title).HasMaxLength(Scene.MaxTitleLength).IsRequired();
        builder.Property(s => s.Description).HasMaxLength(Scene.MaxDescriptionLength);
        builder.Property(s => s.Place).HasMaxLength(Scene.MaxPlaceLength);

        // Stored as text so the database stays readable and reordering the enum cannot corrupt data.
        builder.Property(s => s.Medium).HasConversion<string>().HasMaxLength(20).IsRequired();
    }
}

internal sealed class ConnectionConfiguration : IEntityTypeConfiguration<Connection>
{
    public void Configure(EntityTypeBuilder<Connection> builder)
    {
        builder.ToTable("connections");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Enforced).IsRequired();

        // NoAction (checked at the end of the statement) so deleting a whole blueprint can cascade to
        // both tables without the connection -> scene reference blocking the scene deletes.
        builder.HasOne<Scene>().WithMany().HasForeignKey(c => c.FromSceneId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Scene>().WithMany().HasForeignKey(c => c.ToSceneId).OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex("BlueprintId", nameof(Connection.FromSceneId), nameof(Connection.ToSceneId)).IsUnique();
    }
}
