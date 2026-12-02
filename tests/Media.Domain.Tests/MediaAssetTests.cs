using Media.Domain.Assets;

namespace Media.Domain.Tests;

public class MediaAssetTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private static MediaAsset NewAsset() =>
        MediaAsset.Create(Guid.NewGuid(), MediaVisibility.Private, 1000, "abc", 640, 480, Now);

    [Fact]
    public void A_new_asset_is_unclaimed_from_its_creation_time()
    {
        var asset = NewAsset();

        Assert.False(asset.IsClaimed);
        Assert.Equal(Now, asset.UnclaimedSince);
        Assert.Equal(MediaPolicy.StoredContentType, asset.ContentType);
    }

    [Fact]
    public void An_asset_needs_an_owner()
    {
        Assert.Throws<ArgumentException>(() =>
            MediaAsset.Create(Guid.Empty, MediaVisibility.Private, 1, "abc", 1, 1, Now));
    }

    [Fact]
    public void Claiming_counts_references_and_clears_the_unclaimed_time()
    {
        var asset = NewAsset();

        asset.Claim();
        asset.Claim();

        Assert.True(asset.IsClaimed);
        Assert.Equal(2, asset.ClaimCount);
        Assert.Null(asset.UnclaimedSince);
    }

    [Fact]
    public void The_asset_becomes_unclaimed_only_when_the_last_reference_is_released()
    {
        var asset = NewAsset();
        asset.Claim();
        asset.Claim();

        asset.Release(Now.AddHours(1));
        Assert.True(asset.IsClaimed);
        Assert.Null(asset.UnclaimedSince);

        asset.Release(Now.AddHours(2));
        Assert.False(asset.IsClaimed);
        Assert.Equal(Now.AddHours(2), asset.UnclaimedSince);
    }

    [Fact]
    public void Releasing_without_a_claim_is_a_programming_error()
    {
        Assert.Throws<InvalidOperationException>(() => NewAsset().Release(Now));
    }

    [Fact]
    public void An_unclaimed_asset_is_swept_only_after_the_grace_period()
    {
        var asset = NewAsset();
        var grace = TimeSpan.FromHours(24);

        Assert.False(asset.IsSweepable(Now.AddHours(23), grace));
        Assert.True(asset.IsSweepable(Now.AddHours(24), grace));
    }

    [Fact]
    public void A_claimed_asset_is_never_swept()
    {
        var asset = NewAsset();
        asset.Claim();

        Assert.False(asset.IsSweepable(Now.AddYears(1), TimeSpan.Zero));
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
