using System.Security.Cryptography;
using Media.Domain.Assets;
using Media.Domain.Signing;

namespace Media.Domain.Tests;

public class MediaUrlSignerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 30, 0, TimeSpan.Zero);

    private static byte[] Key() => RandomNumberGenerator.GetBytes(32);

    [Fact]
    public void A_signature_verifies_for_the_same_asset_variant_and_expiry()
    {
        var signer = new MediaUrlSigner([Key()]);
        var id = MediaId.New();

        var (expires, signature) = signer.Sign(id, MediaVariant.Display, Now);

        Assert.True(signer.Verify(id, MediaVariant.Display, expires, signature, Now));
    }

    [Fact]
    public void A_signature_for_one_asset_does_not_open_another()
    {
        var signer = new MediaUrlSigner([Key()]);
        var (expires, signature) = signer.Sign(MediaId.New(), MediaVariant.Display, Now);

        Assert.False(signer.Verify(MediaId.New(), MediaVariant.Display, expires, signature, Now));
    }

    [Fact]
    public void A_signature_for_one_variant_does_not_open_another()
    {
        var signer = new MediaUrlSigner([Key()]);
        var id = MediaId.New();
        var (expires, signature) = signer.Sign(id, MediaVariant.Thumb, Now);

        Assert.False(signer.Verify(id, MediaVariant.Display, expires, signature, Now));
    }

    [Fact]
    public void A_tampered_signature_or_expiry_is_rejected()
    {
        var signer = new MediaUrlSigner([Key()]);
        var id = MediaId.New();
        var (expires, signature) = signer.Sign(id, MediaVariant.Display, Now);

        var flipped = (signature[0] == 'A' ? 'B' : 'A') + signature[1..];
        Assert.False(signer.Verify(id, MediaVariant.Display, expires, flipped, Now));
        Assert.False(signer.Verify(id, MediaVariant.Display, expires + 3600, signature, Now));
        Assert.False(signer.Verify(id, MediaVariant.Display, expires, null, Now));
        Assert.False(signer.Verify(id, MediaVariant.Display, expires, "", Now));
    }

    [Fact]
    public void An_expired_signature_is_rejected()
    {
        var signer = new MediaUrlSigner([Key()]);
        var id = MediaId.New();
        var (expires, signature) = signer.Sign(id, MediaVariant.Display, Now);

        Assert.True(signer.Verify(id, MediaVariant.Display, expires, signature, DateTimeOffset.FromUnixTimeSeconds(expires - 1)));
        Assert.False(signer.Verify(id, MediaVariant.Display, expires, signature, DateTimeOffset.FromUnixTimeSeconds(expires)));
    }

    [Fact]
    public void The_address_is_stable_within_a_window_and_valid_for_one_to_two_windows()
    {
        var signer = new MediaUrlSigner([Key()]);
        var id = MediaId.New();
        var windowStart = new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

        var first = signer.Sign(id, MediaVariant.Display, windowStart);
        var later = signer.Sign(id, MediaVariant.Display, windowStart.AddMinutes(59));
        Assert.Equal(first, later);

        var lifetime = DateTimeOffset.FromUnixTimeSeconds(first.Expires) - windowStart;
        Assert.Equal(TimeSpan.FromHours(2), lifetime);
        var shortest = DateTimeOffset.FromUnixTimeSeconds(first.Expires) - windowStart.AddMinutes(59);
        Assert.True(shortest > TimeSpan.FromHours(1));
    }

    [Fact]
    public void A_signature_from_another_key_is_rejected()
    {
        var id = MediaId.New();
        var (expires, signature) = new MediaUrlSigner([Key()]).Sign(id, MediaVariant.Display, Now);

        Assert.False(new MediaUrlSigner([Key()]).Verify(id, MediaVariant.Display, expires, signature, Now));
    }

    [Fact]
    public void Rotating_the_key_keeps_old_signatures_valid_while_the_old_key_is_listed()
    {
        var oldKey = Key();
        var id = MediaId.New();
        var (expires, signature) = new MediaUrlSigner([oldKey]).Sign(id, MediaVariant.Display, Now);

        var rotated = new MediaUrlSigner([Key(), oldKey]);
        Assert.True(rotated.Verify(id, MediaVariant.Display, expires, signature, Now));

        var (newExpires, newSignature) = rotated.Sign(id, MediaVariant.Display, Now);
        Assert.False(new MediaUrlSigner([oldKey]).Verify(id, MediaVariant.Display, newExpires, newSignature, Now));
        Assert.True(rotated.Verify(id, MediaVariant.Display, newExpires, newSignature, Now));
    }

    [Fact]
    public void Keys_must_be_present_and_long_enough()
    {
        Assert.Throws<ArgumentException>(() => new MediaUrlSigner([]));
        Assert.Throws<ArgumentException>(() => new MediaUrlSigner([new byte[16]]));
    }
}
