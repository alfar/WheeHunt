using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace WheeHunts.Api.Auth;

/// <summary>
/// TEMPORARY, development-only sign-in: in the Development environment a request is treated as coming from
/// the author whose GUID is in the X-Dev-Author header. In every other environment this handler never
/// authenticates anyone, so all author endpoints answer 401 until real author accounts exist.
/// Replace this with real authentication (design document, phase 1) before any deployment.
/// </summary>
public sealed class DevAuthorHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IHostEnvironment environment) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public new const string Scheme = "DevAuthor";
    public const string HeaderName = "X-Dev-Author";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!environment.IsDevelopment()
            || !Request.Headers.TryGetValue(HeaderName, out var header)
            || !Guid.TryParse(header.ToString(), out var authorId)
            || authorId == Guid.Empty)
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, authorId.ToString())], Scheme);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}

public static class ClaimsPrincipalExtensions
{
    /// <summary>The signed-in author's id. Only call this on endpoints that require authorization.</summary>
    public static Guid GetAuthorId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)
                   ?? throw new InvalidOperationException("No author id claim on an authorized request."));
}
