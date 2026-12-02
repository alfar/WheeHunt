using System.Security.Claims;
using Media.Domain;
using Media.Domain.Assets;
using Media.Domain.Services;
using Media.Domain.Signing;
using Media.Infrastructure.Storage;

namespace Media.Api.Files;

internal static class GetEndpoint
{
    internal static async Task<IResult> Handle(
        Guid id,
        string variant,
        long? exp,
        string? sig,
        HttpContext httpContext,
        IMediaService media,
        IBlobStore blobs,
        MediaUrlSigner signer,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var mediaId = MediaId.From(id);
        if (!MediaVariant.IsKnown(variant))
        {
            throw new MediaException("media.variant.unknown", "There is no such image size.", MediaErrorKind.NotFound);
        }

        var asset = await media.FindAsync(mediaId, cancellationToken)
            ?? throw new MediaException("media.not-found", "The file does not exist.", MediaErrorKind.NotFound);

        var headers = httpContext.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";

        if (asset.Visibility == MediaVisibility.Public)
        {
            // Assets never change, so the address can be cached for as long as anyone likes.
            headers.CacheControl = "public, max-age=31536000, immutable";
        }
        else
        {
            var isOwner =
                httpContext.User.Identity?.IsAuthenticated == true
                && Guid.TryParse(httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
                && asset.IsOwnedBy(userId);
            var isSigned = exp is { } expires && signer.Verify(mediaId, variant, expires, sig, time.GetUtcNow());

            if (!isOwner && !isSigned)
            {
                // The same answer for a missing, wrong, tampered or expired signature.
                throw new MediaException("media.forbidden", "You may not see this file.", MediaErrorKind.Forbidden);
            }

            headers.CacheControl = "private, max-age=3600";
        }

        var stream = await blobs.OpenReadAsync(mediaId, variant, cancellationToken)
            ?? throw new MediaException("media.not-found", "The file does not exist.", MediaErrorKind.NotFound);
        return Results.Stream(stream, MediaPolicy.StoredContentType);
    }
}
