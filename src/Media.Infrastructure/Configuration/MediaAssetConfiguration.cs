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

        builder.HasIndex(a => a.OwnerId);
        // The sweep looks for assets older than the grace period.
        builder.HasIndex(a => a.CreatedAt);
    }
}
