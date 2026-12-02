using System.Security.Claims;
using Media.Domain;
using Media.Domain.Assets;
using Media.Domain.Services;
using Microsoft.AspNetCore.Mvc;

namespace Media.Api.Files;

internal static class UploadEndpoint
{
    public record UploadResponse(Guid Id, int Width, int Height, string Visibility, string Thumb, string Display);

    /// <summary>
    /// Stores an image for the signed-in user. The new file is unclaimed until the context that uses it claims it,
    /// and is swept away if that never happens. The default visibility is private.
    /// </summary>
    internal static async Task<IResult> Handle(
        IFormFile? file,
        [FromForm] string? visibility,
        ClaimsPrincipal user,
        IMediaService media,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            throw new MediaException("media.file.required", "A file is required.");
        }

        var parsed = visibility switch
        {
            null or "" or "private" => MediaVisibility.Private,
            "public" => MediaVisibility.Public,
            _ => throw new MediaException(
                "media.visibility.invalid", "The visibility must be \"public\" or \"private\"."),
        };

        var ownerId = Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
        await using var content = file.OpenReadStream();
        var asset = await media.UploadAsync(ownerId, content, parsed, cancellationToken);

        // The owner fetches with the auth cookie, so these plain paths work for the uploader. Another viewer of a
        // private file gets a signed address from the context that shows it.
        var response = new UploadResponse(
            asset.Id.Value, asset.Width, asset.Height, asset.Visibility.ToString().ToLowerInvariant(),
            $"/api/media/{asset.Id}/{MediaVariant.Thumb}", $"/api/media/{asset.Id}/{MediaVariant.Display}");
        return Results.Created($"/api/media/{asset.Id}/{MediaVariant.Display}", response);
    }
}
