using System.Security.Claims;
using Access.Domain.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Access.Api.Auth;

internal static class SignIn
{
    /// <summary>Issues the auth cookie for the user. The claims are what the rest of the application sees.</summary>
    public static Task For(HttpContext httpContext, User user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.Value.ToString()),
            new(ClaimTypes.Email, user.Email.Value),
            new(ClaimTypes.Name, user.DisplayName),
            new(AccessClaimTypes.PlatformAdmin, user.IsPlatformAdmin.ToString()),
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return httpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
    }
}
