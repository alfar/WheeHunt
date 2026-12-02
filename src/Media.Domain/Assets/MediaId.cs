namespace Media.Domain.Assets;

/// <summary>
/// The id of a stored file. Other bounded contexts keep this as a plain <see cref="Guid"/> next to their own
/// data and never a URL; the URL is resolved when a response is built (see <c>IMediaService.GetUrlAsync</c>).
/// </summary>
public record MediaId(Guid Value)
{
    public static MediaId From(Guid value) => new(value);

    public static MediaId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString("D");
}
