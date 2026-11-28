namespace WheeHunts.Domain;

/// <summary>
/// A violated domain rule. <see cref="Code"/> is a stable, machine-readable identifier
/// (for example "blueprint.title.required") that the UI maps to a localised message.
/// <see cref="Parameters"/> carries values the message needs (for example <c>max</c>). The
/// <see cref="Exception.Message"/> is English and meant for developers and logs, not for end users.
/// </summary>
public sealed class DomainException(
    string code,
    string message,
    IReadOnlyDictionary<string, object?>? parameters = null) : Exception(message)
{
    public string Code { get; } = code;

    public IReadOnlyDictionary<string, object?> Parameters { get; } =
        parameters ?? new Dictionary<string, object?>();
}
