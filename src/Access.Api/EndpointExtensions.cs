using System.Threading.RateLimiting;
using Access.Api.Auth;
using Access.Api.JsonConverters;
using Access.Domain.Users;
using Access.Infrastructure;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;

namespace Access.Api;

/// <summary>
/// Mounts the Access bounded context (author accounts and sign-in) into a host application.
/// The only thing other contexts may rely on is the claim contract: a signed-in request carries the
/// user's id as <see cref="System.Security.Claims.ClaimTypes.NameIdentifier"/>, a GUID.
/// </summary>
public static class EndpointExtensions
{
    internal const string AuthRateLimitPolicy = "access-auth";

    /// <summary>
    /// Registers services. The host must also call <c>app.UseRateLimiter()</c>, <c>app.UseAuthentication()</c>
    /// and <c>app.UseAuthorization()</c>, and <see cref="MapAccessEndpoints"/>.
    /// </summary>
    /// <param name="connectionString">Resolved lazily, when the database is first used.</param>
    /// <param name="requireSecureCookie">True everywhere except plain-http local development.</param>
    public static IServiceCollection AddAccess(
        this IServiceCollection services, Func<IServiceProvider, string> connectionString, bool requireSecureCookie)
    {
        services.AddAccessRepository(connectionString);
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();

        services
            .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = "WheeHunts.Auth";
                options.Cookie.HttpOnly = true;
                // Lax: the browser does not send the cookie on cross-site POSTs, which is our CSRF defence
                // (the API only accepts JSON bodies, which a plain cross-site form cannot produce).
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = requireSecureCookie ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
                options.ExpireTimeSpan = TimeSpan.FromDays(14);
                options.SlidingExpiration = true;

                // An API answers 401/403, it does not redirect to a login page.
                options.Events.OnRedirectToLogin = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                options.Events.OnRedirectToAccessDenied = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };
            });
        services.AddAuthorizationBuilder();

        // Slows password guessing and mass sign-up: a fixed number of attempts per minute per client address.
        // Deliberately not a per-account lockout, which would let anyone lock a victim out. Behind a reverse
        // proxy the host must configure forwarded headers, or every client shares one address.
        services.AddRateLimiter(_ => { });
        services.AddOptions<RateLimiterOptions>().Configure<IConfiguration>((limiter, configuration) =>
        {
            var permits = configuration.GetValue("Access:Auth:PermitsPerMinute", 10);
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(AuthRateLimitPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permits,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    }));
        });

        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.Converters.Add(new UserIdJsonConverter());
            options.SerializerOptions.Converters.Add(new EmailJsonConverter());
        });

        return services;
    }

    public static IEndpointRouteBuilder MapAccessEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/api").MapAuthEndpoints();
        return app;
    }
}
