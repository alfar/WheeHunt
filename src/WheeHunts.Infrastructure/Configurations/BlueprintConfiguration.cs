using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Hunts;

namespace WheeHunts.Infrastructure.Configurations;

/// <summary>
/// Hunts and blueprints share one table (<c>plans</c>, one row per plan, told apart by <c>Kind</c>): they have the same
/// content, and a hunt only adds entry points.
/// </summary>
internal sealed class PlanConfiguration : IEntityTypeConfiguration<Plan>
{
    public void Configure(EntityTypeBuilder<Plan> builder)
    {
        builder.ToTable("plans");
        builder.HasDiscriminator<string>("Kind")
            .HasValue<Hunt>("hunt")
            .HasValue<Blueprint>("blueprint");
        builder.Property("Kind").HasMaxLength(20);

        // Ids are generated in the domain (GUID v7). ValueGeneratedNever makes EF treat a new child with
        // a pre-set key as Added instead of Modified when it is discovered through the aggregate.
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedNever();

        builder.Property(b => b.OwnerId).IsRequired();
        builder.Property(b => b.Title).HasMaxLength(Plan.MaxTitleLength).IsRequired();
        builder.Property(b => b.Description).HasMaxLength(Plan.MaxDescriptionLength);
        builder.Property(b => b.Language).HasMaxLength(Plan.MaxLanguageLength);
        builder.Property(b => b.CreatedAt).IsRequired();
        builder.Property(b => b.UpdatedAt).IsRequired();
        builder.HasIndex(b => b.OwnerId);

        // Characters and rules are validated documents. jsonb keeps them queryable and compact; the
        // parsed views (Characters, Rules) are computed from the JSON and are not columns.
        builder.Property(b => b.CharactersJson).HasColumnType("jsonb").IsRequired();
        builder.Property(b => b.RulesJson).HasColumnType("jsonb").IsRequired();
        builder.Property(b => b.ItemsJson).HasColumnType("jsonb").IsRequired();
        builder.Ignore(b => b.Items);
        builder.Ignore(b => b.Characters);
        builder.Ignore(b => b.Rules);

        builder.OwnsOne(b => b.Lineage, lineage =>
        {
            lineage.Property(l => l.SourceBlueprintId).HasColumnName("lineage_source_blueprint_id");
            lineage.Property(l => l.SourceAuthorId).HasColumnName("lineage_source_author_id");
            lineage.Property(l => l.License).HasColumnName("lineage_license").HasMaxLength(100);
        });

        builder.HasMany(b => b.Scenes)
            .WithOne()
            .HasForeignKey("PlanId")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(b => b.Connections)
            .WithOne()
            .HasForeignKey("PlanId")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(b => b.Scenes).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(b => b.Connections).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>
/// What only a blueprint has (the columns are empty for a hunt): whether it is public, and its details as plain columns
/// (so discovery can filter on them) plus one row per material in <c>blueprint_materials</c>.
/// </summary>
internal sealed class BlueprintTypeConfiguration : IEntityTypeConfiguration<Blueprint>
{
    public void Configure(EntityTypeBuilder<Blueprint> builder)
    {
        builder.Property(b => b.IsPublic);
        builder.Property(b => b.AgeMin);
        builder.Property(b => b.AgeMax);
        builder.Property(b => b.PrepMinutes);
        builder.Property(b => b.Reusable);
        builder.Property(b => b.Yields).HasMaxLength(BlueprintDetails.MaxYieldsLength);
        builder.Ignore(b => b.Details);

        // Owned, so the rows are always loaded with the blueprint and go with it. They are replaced as a set.
        builder.OwnsMany(b => b.Materials, materials =>
        {
            materials.ToTable("blueprint_materials");
            materials.WithOwner().HasForeignKey("BlueprintId");
            materials.HasKey(m => m.Id);
            materials.Property(m => m.Id).ValueGeneratedNever();
            materials.Property<Guid>("BlueprintId");
            materials.Property(m => m.MaterialId).HasMaxLength(64).IsRequired();
            materials.Property(m => m.Kind).HasConversion<string>().HasMaxLength(20).IsRequired();
            materials.Property(m => m.Quantity).IsRequired();
            materials.Property(m => m.Optional).IsRequired();
            materials.HasIndex(m => m.MaterialId);
        });
        builder.Navigation(b => b.Materials).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class SceneConfiguration : IEntityTypeConfiguration<Scene>
{
    public void Configure(EntityTypeBuilder<Scene> builder)
    {
        builder.ToTable("scenes");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        // The owning key is declared required. Left to convention it is nullable, and removing a Scene from the
        // Blueprint's collection would then only null the key and leave an orphaned row instead of deleting it.
        builder.Property<Guid>("PlanId");
        builder.Property(s => s.Title).HasMaxLength(Scene.MaxTitleLength).IsRequired();
        builder.Property(s => s.Description).HasMaxLength(Scene.MaxDescriptionLength);
        builder.Property(s => s.Place).HasMaxLength(Scene.MaxPlaceLength);

        builder.Property(s => s.BlocksJson).HasColumnType("jsonb").IsRequired();
        builder.Ignore(s => s.Blocks);

        builder.Property(s => s.SetupBlocksJson).HasColumnType("jsonb").IsRequired();
        builder.Ignore(s => s.SetupBlocks);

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
        builder.Property<Guid>("PlanId"); // required, for the same reason as on scenes
        builder.Property(c => c.Enforced).IsRequired();
        builder.Property(c => c.UnlockWhenJson).HasColumnType("jsonb"); // null: nothing unlocks it but being connected
        builder.Ignore(c => c.UnlockWhen);

        // NoAction (checked at the end of the statement) so deleting a whole blueprint can cascade to
        // both tables without the connection -> scene reference blocking the scene deletes.
        builder.HasOne<Scene>().WithMany().HasForeignKey(c => c.FromSceneId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Scene>().WithMany().HasForeignKey(c => c.ToSceneId).OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex("PlanId", nameof(Connection.FromSceneId), nameof(Connection.ToSceneId)).IsUnique();
    }
}
