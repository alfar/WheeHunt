using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Hunts;
using WheeHunts.Domain.Play;

namespace WheeHunts.Infrastructure.Configurations;

internal sealed class HuntConfiguration : IEntityTypeConfiguration<Hunt>
{
    public void Configure(EntityTypeBuilder<Hunt> builder)
    {
        builder.ToTable("hunts");
        builder.HasKey(h => h.Id);
        builder.Property(h => h.Id).ValueGeneratedNever();
        builder.Property(h => h.OwnerId).IsRequired();
        builder.Property(h => h.Name).HasMaxLength(Hunt.MaxNameLength).IsRequired();
        builder.Property(h => h.CreatedAt).IsRequired();
        builder.Property(h => h.UpdatedAt).IsRequired();
        builder.HasIndex(h => h.OwnerId);
        builder.Property(h => h.SlotsJson).HasColumnType("jsonb").IsRequired();
        builder.Ignore(h => h.SlotPhotos);

        // A blueprint that has hunts cannot be deleted by accident (the API answers 409 first); a game in
        // progress must never silently lose its definition.
        builder.HasOne<Blueprint>().WithMany().HasForeignKey(h => h.BlueprintId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(h => h.EntryPoints).WithOne().HasForeignKey("HuntId").OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(h => h.EntryPoints).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class EntryPointConfiguration : IEntityTypeConfiguration<EntryPoint>
{
    public void Configure(EntityTypeBuilder<EntryPoint> builder)
    {
        builder.ToTable("entry_points");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property<Guid>("HuntId"); // required, so removing a card from a Hunt deletes it
        builder.Property(e => e.Token).HasMaxLength(64).IsRequired();
        builder.HasIndex(e => e.Token).IsUnique();
        builder.Property(e => e.Code).HasMaxLength(16).IsRequired();
        builder.HasIndex("HuntId", nameof(EntryPoint.Code)).IsUnique(); // unique within a hunt

        // Deleting a Scene also retires its printed card.
        builder.HasOne<Scene>().WithMany().HasForeignKey(e => e.SceneId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class SessionConfiguration : IEntityTypeConfiguration<Session>
{
    public void Configure(EntityTypeBuilder<Session> builder)
    {
        builder.ToTable("sessions");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.OwnerId).IsRequired();
        builder.Property(s => s.JoinCode).HasMaxLength(12).IsRequired();
        builder.HasIndex(s => s.JoinCode).IsUnique();
        builder.HasIndex(s => s.HuntId);
        builder.HasIndex(s => s.OwnerId);

        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(s => s.CreatedAt).IsRequired();

        // Optimistic concurrency: an UPDATE only succeeds if the row still has the version we read, so two
        // phones acting at the same moment cannot overwrite each other.
        builder.Property(s => s.Version).IsConcurrencyToken();

        builder.Property(s => s.SnapshotJson).HasColumnType("jsonb").IsRequired();
        builder.Property(s => s.StateJson).HasColumnType("jsonb").IsRequired();
        builder.Property(s => s.JournalJson).HasColumnType("jsonb").IsRequired();

        builder.HasOne<Hunt>().WithMany().HasForeignKey(s => s.HuntId).OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(s => s.Devices).WithOne().HasForeignKey("SessionId").OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(s => s.Devices).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class DeviceConfiguration : IEntityTypeConfiguration<Device>
{
    public void Configure(EntityTypeBuilder<Device> builder)
    {
        builder.ToTable("session_devices");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property<Guid>("SessionId"); // required

        // Only a hash of the device token is stored; the unique index is what a phone is looked up by.
        builder.Property(d => d.TokenHash).HasMaxLength(64).IsRequired();
        builder.HasIndex(d => d.TokenHash).IsUnique();

        builder.Property(d => d.CharacterId).HasMaxLength(64);
        builder.Property(d => d.JoinedAt).IsRequired();
    }
}
