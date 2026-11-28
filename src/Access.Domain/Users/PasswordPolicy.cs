namespace Access.Domain.Users;

/// <summary>
/// Length is what matters for a password, so that is all we require (no "one digit and one symbol" rules,
/// which push people to predictable passwords). The upper bound stops absurdly long input from being hashed.
/// </summary>
public static class PasswordPolicy
{
    public const int MinLength = 10;
    public const int MaxLength = 128;

    public static bool IsTooLong(string? password) => password is { Length: > MaxLength };

    /// <summary>Throws an <see cref="AccessException"/> when the password is not acceptable for a new account.</summary>
    public static void Validate(string? password)
    {
        if (password is null || password.Length < MinLength)
        {
            throw new AccessException(
                "access.password.too-short",
                $"A password must be at least {MinLength} characters.",
                parameters: new Dictionary<string, object?> { ["min"] = MinLength });
        }

        if (IsTooLong(password))
        {
            throw new AccessException(
                "access.password.too-long",
                $"A password must be at most {MaxLength} characters.",
                parameters: new Dictionary<string, object?> { ["max"] = MaxLength });
        }
    }
}
