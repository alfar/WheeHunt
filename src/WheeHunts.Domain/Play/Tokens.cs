using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace WheeHunts.Domain.Play;

/// <summary>
/// The secret that identifies one phone in one Session. It carries no personal data. Only a hash is stored,
/// so a leaked database cannot be used to act as a player.
/// </summary>
public static class DeviceTokens
{
    /// <summary>A new random token (256 bits, URL-safe).</summary>
    public static string Generate() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    /// <summary>SHA-256 is enough here: the token is random, so there is nothing to brute-force.</summary>
    public static string Hash(string token) => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}

/// <summary>
/// The short code a parent reads out for other phones to join a Session. Six characters from an alphabet
/// without look-alikes (no 0/O, 1/I/L), so it is easy to say and type; joining is rate limited.
/// </summary>
public static class JoinCodes
{
    public const int Length = 6;

    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public static string Generate() =>
        string.Create(Length, 0, (span, _) =>
        {
            for (var i = 0; i < span.Length; i++) span[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        });

    /// <summary>Upper-cases and drops spaces and dashes, so "ab3 k9x" and "AB3-K9X" both work.</summary>
    public static string Normalise(string? input) =>
        new((input ?? string.Empty).Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
}
