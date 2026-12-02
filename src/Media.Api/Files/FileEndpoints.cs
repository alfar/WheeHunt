using Media.Domain.Assets;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Media.Api.Files;

public static class FileEndpoints
{
    public static IEndpointRouteBuilder MapFileEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("Media");

        // Multipart bodies are protected by the framework's antiforgery check by default. Here the defence is the
        // auth cookie's SameSite=Lax setting, which keeps the browser from sending it on a cross-site form post.
        // The limit covers the file plus the multipart framing; the service enforces the exact file limit.
        group.MapPost("/", UploadEndpoint.Handle)
            .RequireAuthorization()
            .RequireRateLimiting(EndpointExtensions.UploadRateLimitPolicy)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MediaPolicy.MaxUploadBytes + 1024 * 1024));

        // Open to anyone: a public file needs nothing, a private one needs the owner's cookie or a valid signature.
        group.MapGet("/{id:guid}/{variant}", GetEndpoint.Handle);

        group.MapDelete("/{id:guid}", DeleteEndpoint.Handle).RequireAuthorization();

        return app;
    }
}
