namespace Access.Domain;

public enum AccessErrorKind
{
    /// <summary>The input is not acceptable (HTTP 400).</summary>
    Invalid,

    /// <summary>The request clashes with existing data, for example an email that is already registered (HTTP 409).</summary>
    Conflict,
}

/// <summary>
/// A violated access rule. Like the other bounded context, it carries a stable code
/// (for example "access.email.invalid") plus parameters, and the host turns that into a localised message.
/// <see cref="Exception.Message"/> is English and meant for developers and logs.
/// </summary>
public sealed class AccessException(
    string code,
    string message,
    AccessErrorKind kind = AccessErrorKind.Invalid,
    IReadOnlyDictionary<string, object?>? parameters = null) : Exception(message)
{
    public string Code { get; } = code;

    public AccessErrorKind Kind { get; } = kind;

    public IReadOnlyDictionary<string, object?> Parameters { get; } =
        parameters ?? new Dictionary<string, object?>();
}
