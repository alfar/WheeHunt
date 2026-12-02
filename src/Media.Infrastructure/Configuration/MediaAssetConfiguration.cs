using Media.Domain.Assets;
using Media.Infrastructure.ValueConverters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Media.Infrastructure.Configuration;

internal static class MediaAssetConfiguration
{
    public static ModelBuilder AddAssets(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MediaAsset>().ToTable("assets").Configure();
        return modelBuilder;
    }

    public static void Configure(this EntityTypeBuilder<MediaAsset> builder)
    {
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).HasConversion(new MediaIdValueConverter()).ValueGeneratedNever();
        builder.Property(a => a.OwnerId).IsRequired();
        builder.Property(a => a.Visibility).HasConversion<string>().HasMaxLength(16);
        builder.Property(a => a.ContentType).IsRequired().HasMaxLength(64);
        builder.Property(a => a.ContentHash).IsRequired().HasMaxLength(64);

        // The claim count is changed by concurrent requests (two contexts claiming at once, a claim racing the
        // sweep). The Npgsql provider maps a uint row version to PostgreSQL's hidden xmin column (the id of the
        // transaction that last wrote the row), which changes on every update. EF adds it to the UPDATE and DELETE
        // conditions, so the loser updates no row, fails, and retries instead of overwriting.
        builder.Property(a => a.Version).IsRowVersion();

        builder.HasIndex(a => a.OwnerId);
        // The sweep looks for unclaimed assets that have been unclaimed for a while.
        builder.HasIndex(a => a.UnclaimedSince);
    }
}
