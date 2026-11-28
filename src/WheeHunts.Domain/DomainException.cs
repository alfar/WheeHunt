namespace WheeHunts.Domain;

/// <summary>
/// A violated domain rule. <see cref="Code"/> is a stable, machine-readable identifier
/// (for example "blueprint.title.required") that the UI maps to a localised message.
/// </summary>
public sealed class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
