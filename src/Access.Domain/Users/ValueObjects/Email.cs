namespace Access.Domain.Users.ValueObjects;

/// <summary>
/// A normalised (trimmed, lower-case) email address. The check is deliberately modest: one "@", something
/// on both sides, a dot in the domain, no spaces. Whether the address really exists can only be proved by
/// sending mail to it.
/// </summary>
public sealed record Email
{
    public const int MaxLength = 256;

    public string Value { get; }

    private Email(string value) => Value = value;

    public static Email Create(string? value)
    {
        var normalised = value?.Trim().ToLowerInvariant();

        if (string.IsNullOrEmpty(normalised))
        {
            throw Invalid();
        }

        if (normalised.Length > MaxLength)
        {
            throw new AccessException(
                "access.email.too-long",
                $"An email address must be at most {MaxLength} characters.",
                parameters: new Dictionary<string, object?> { ["max"] = MaxLength });
        }

        var at = normalised.IndexOf('@');
        if (normalised.Any(char.IsWhiteSpace) || at <= 0 || at != normalised.LastIndexOf('@') || at == normalised.Length - 1)
        {
            throw Invalid();
        }

        var domain = normalised[(at + 1)..];
        if (!domain.Contains('.') || domain.StartsWith('.') || domain.EndsWith('.') || domain.Contains(".."))
        {
            throw Invalid();
        }

        return new Email(normalised);
    }

    public override string ToString() => Value;

    private static AccessException Invalid() => new("access.email.invalid", "The email address is not valid.");
}
