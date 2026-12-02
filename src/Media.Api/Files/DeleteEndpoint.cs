using System.Security.Claims;
using Media.Domain.Assets;
using Media.Domain.Services;

namespace Media.Api.Files;

internal static class DeleteEndpoint
{
    /// <summary>
    /// Deletes the signed-in user's own file, only while nothing uses it (the host says what is in use). Someone
    /// else's file looks like a missing one.
    /// </summary>
    internal static async Task<IResult> Handle(
        Guid id, ClaimsPrincipal user, IMediaService media, CancellationToken cancellationToken)
    {
        var ownerId = Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
        await media.DeleteAsync(MediaId.From(id), ownerId, cancellationToken);
        return Results.NoContent();
    }
}
