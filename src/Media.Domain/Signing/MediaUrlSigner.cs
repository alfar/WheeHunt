using System.Security.Cryptography;
using System.Text;
using Media.Domain.Assets;

namespace Media.Domain.Signing;

/// <summary>
/// Signs and verifies the address of a private file. The context that knows who may see a file right now (for
/// example WheeHunts, once the engine reveals a hint photo) asks for a signed address and puts only that in its
/// response. Media checks the signature and knows nothing about Hunts or Sessions.
/// The signature is an HMAC-SHA256 over the asset id, the variant and the expiry, so it opens exactly one file.
/// The expiry is rounded up to a window boundary so the address is stable within the window and the browser can
/// cache it; an address is valid for between one and two windows.
/// </summary>
public sealed class MediaUrlSigner
{
    public const int MinKeyBytes = 32;

    public static readonly TimeSpan Window = TimeSpan.FromHours(1);

    private readonly IReadOnlyList<byte[]> _keys;

    /// <param name="keys">
    /// The first key signs; every key verifies. Rotating means putting the new key first and keeping the old one
    /// for at least two windows.
    /// </param>
    public MediaUrlSigner(IReadOnlyList<byte[]> keys)
    {
        if (keys.Count == 0)
        {
            throw new ArgumentException("At least one signing key is required.", nameof(keys));
        }

        if (keys.Any(k => k.Length < MinKeyBytes))
        {
            throw new ArgumentException($"A signing key must be at least {MinKeyBytes} bytes.", nameof(keys));
        }

        _keys = keys;
    }

    /// <summary>Returns the expiry (Unix seconds) and the signature to put on the address.</summary>
    public (long Expires, string Signature) Sign(MediaId id, string variant, DateTimeOffset now)
    {
        var windowSeconds = (long)Window.TotalSeconds;
        var expires = (now.ToUnixTimeSeconds() / windowSeconds + 2) * windowSeconds;
        return (expires, Compute(_keys[0], id, variant, expires));
    }

    public bool Verify(MediaId id, string variant, long expires, string? signature, DateTimeOffset now)
    {
        if (string.IsNullOrEmpty(signature) || expires <= now.ToUnixTimeSeconds())
        {
            return false;
        }

        var given = Encoding.ASCII.GetBytes(signature);
        foreach (var key in _keys)
        {
            var expected = Encoding.ASCII.GetBytes(Compute(key, id, variant, expires));
            if (CryptographicOperations.FixedTimeEquals(given, expected))
            {
                return true;
            }
        }

        return false;
    }

    private static string Compute(byte[] key, MediaId id, string variant, long expires)
    {
        var payload = Encoding.UTF8.GetBytes($"{id.Value:N}.{variant}.{expires}");
        var hash = HMACSHA256.HashData(key, payload);
        return Convert.ToBase64String(hash).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
