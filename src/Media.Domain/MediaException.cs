namespace Media.Domain;

public enum MediaErrorKind
{
    /// <summary>The input is not acceptable (HTTP 400).</summary>
    Invalid,

    /// <summary>The upload is bigger than allowed (HTTP 413).</summary>
    TooLarge,

    /// <summary>The caller may not have this file (HTTP 403).</summary>
    Forbidden,

    /// <summary>There is no such file, or the caller may not know it exists (HTTP 404).</summary>
    NotFound,

    /// <summary>The request clashes with the file's state, for example deleting a file that is still in use (HTTP 409).</summary>
    Conflict,
}

/// <summary>
/// A violated media rule. Like the other bounded contexts it carries a stable code (for example
/// "media.type.unsupported") plus parameters, and the host turns that into a localised message.
/// <see cref="Exception.Message"/> is English and meant for developers and logs.
/// </summary>
public sealed class MediaException(
    string code,
    string message,
    MediaErrorKind kind = MediaErrorKind.Invalid,
    IReadOnlyDictionary<string, object?>? parameters = null) : Exception(message)
{
    public string Code { get; } = code;

    public MediaErrorKind Kind { get; } = kind;

    public IReadOnlyDictionary<string, object?> Parameters { get; } =
        parameters ?? new Dictionary<string, object?>();
}
