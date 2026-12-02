namespace Media.Domain.Services;

/// <summary>
/// Implemented by the host, which knows which contexts store an asset id (block content in Blueprints, setup
/// blocks, the copy of the content a running Session plays). Media calls it before deleting anything, so Media
/// never needs to know what a Scene or a Session is, and there is no reference count to keep in step.
/// </summary>
public interface IMediaReferences
{
    /// <summary>Returns those of <paramref name="candidates"/> that something still refers to.</summary>
    Task<IReadOnlySet<Guid>> FindReferencedAsync(
        IReadOnlyCollection<Guid> candidates, CancellationToken cancellationToken = default);
}
