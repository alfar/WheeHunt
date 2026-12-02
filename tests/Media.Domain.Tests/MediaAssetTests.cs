using Media.Domain.Assets;

namespace Media.Domain.Tests;

public class MediaAssetTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private static MediaAsset NewAsset() =>
        MediaAsset.Create(Guid.NewGuid(), MediaVisibility.Private, 1000, "abc", 640, 480, Now);

    [Fact]
    public void A_new_asset_is_stored_as_webp_and_remembers_its_origin()
    {
        var owner = Guid.NewGuid();

        var asset = MediaAsset.Create(owner, MediaVisibility.Public, 1000, "abc", 640, 480, Now);

        Assert.Equal(MediaPolicy.StoredContentType, asset.ContentType);
        Assert.Equal(owner, asset.OwnerId);
        Assert.Equal(MediaVisibility.Public, asset.Visibility);
        Assert.Equal(Now, asset.CreatedAt);
        Assert.NotEqual(Guid.Empty, asset.Id.Value);
    }

    [Fact]
    public void An_asset_needs_an_owner()
    {
        Assert.Throws<ArgumentException>(() =>
            MediaAsset.Create(Guid.Empty, MediaVisibility.Private, 1, "abc", 1, 1, Now));
    }

    [Fact]
    public void Ids_are_unique_version_7_guids()
    {
        var first = MediaId.New();
        var second = MediaId.New();

        Assert.NotEqual(first, second);
        Assert.Equal(7, first.Value.Version);
    }

    [Fact]
    public void An_asset_is_checked_for_references_only_after_the_grace_period()
    {
        var asset = NewAsset();
        var grace = TimeSpan.FromHours(24);

        Assert.False(asset.IsOlderThan(Now.AddHours(23), grace));
        Assert.True(asset.IsOlderThan(Now.AddHours(24), grace));
    }

    [Fact]
    public void Only_the_uploader_owns_the_asset()
    {
        var owner = Guid.NewGuid();
        var asset = MediaAsset.Create(owner, MediaVisibility.Public, 1, "abc", 1, 1, Now);

        Assert.True(asset.IsOwnedBy(owner));
        Assert.False(asset.IsOwnedBy(Guid.NewGuid()));
    }
}
