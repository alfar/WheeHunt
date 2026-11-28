using System.Security.Claims;

namespace WheeHunts.Api.Auth;

public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// The signed-in author's id. Accounts live in the Access bounded context; the only thing this context
    /// relies on is that a signed-in request carries the user's GUID as the name identifier claim.
    /// Only call this on endpoints that require authorization.
    /// </summary>
    public static Guid GetAuthorId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)
                   ?? throw new InvalidOperationException("No author id claim on an authorized request."));
}
