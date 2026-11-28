using Access.Domain.Users.ValueObjects;

namespace Access.Domain.Users;

public sealed class User
{
    public const int MaxDisplayNameLength = 100;

    public required UserId Id { get; init; }
    public required Email Email { get; init; }

    /// <summary>The name other people see (for example next to a blueprint). The email address is never shown.</summary>
    public required string DisplayName { get; init; }
    public string PasswordHash { get; private set; }
    public bool IsPlatformAdmin { get; private set; }

    private User() { PasswordHash = default!; }

    public static User Register(Email email, string? displayName, string passwordHash)
    {
        var name = displayName?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            throw new AccessException("access.displayName.required", "A display name is required.");
        }

        if (name.Length > MaxDisplayNameLength)
        {
            throw new AccessException(
                "access.displayName.too-long",
                $"A display name must be at most {MaxDisplayNameLength} characters.",
                parameters: new Dictionary<string, object?> { ["max"] = MaxDisplayNameLength });
        }

        return new User
        {
            Id = UserId.From(Guid.CreateVersion7()),
            Email = email,
            DisplayName = name,
            PasswordHash = passwordHash,
            IsPlatformAdmin = false
        };
    }

    public void ChangePassword(string newPasswordHash)
    {
        PasswordHash = newPasswordHash;
    }

    public void GrantPlatformAdmin()
    {
        IsPlatformAdmin = true;
    }

    public void RevokePlatformAdmin()
    {
        IsPlatformAdmin = false;
    }
}
