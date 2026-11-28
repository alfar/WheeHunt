namespace WheeHunts.Domain;

/// <summary>How the API should answer a violated rule.</summary>
public enum DomainErrorKind
{
    /// <summary>The input is not acceptable (HTTP 400).</summary>
    Invalid,

    /// <summary>The request clashes with the current state (HTTP 409).</summary>
    Conflict,

    /// <summary>The thing asked for does not exist (HTTP 404).</summary>
    NotFound,
}

/// <summary>
/// A violated domain rule. <see cref="Code"/> is a stable, machine-readable identifier
/// (for example "blueprint.title.required") that the UI maps to a localised message.
/// <see cref="Parameters"/> carries values the message needs (for example <c>max</c>). The
/// <see cref="Exception.Message"/> is English and meant for developers and logs, not for end users.
/// </summary>
public sealed class DomainException(
    string code,
    string message,
    IReadOnlyDictionary<string, object?>? parameters = null,
    DomainErrorKind kind = DomainErrorKind.Invalid) : Exception(message)
{
    public string Code { get; } = code;

    public DomainErrorKind Kind { get; } = kind;

    public IReadOnlyDictionary<string, object?> Parameters { get; } =
        parameters ?? new Dictionary<string, object?>();
}
