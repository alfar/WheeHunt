using Access.Api.Users.Dto;
using Access.Domain;
using Access.Domain.Users;
using Access.Domain.Users.ValueObjects;
using Access.Infrastructure.Queries;
using Microsoft.AspNetCore.Identity;

namespace Access.Api.Auth;

internal class LoginEndpoint
{
    public record LoginRequest(string Email, string Password);

    // Checked against when the email is unknown, so an unknown email costs the same time as a wrong
    // password and response timing does not reveal which addresses have an account.
    private static string? _decoyHash;

    internal static async Task<IResult> Handle(
        LoginRequest request,
        HttpContext httpContext,
        IUserQueries userQueries,
        IPasswordHasher<User> passwordHasher,
        CancellationToken cancellationToken
    )
    {
        // Refuse absurdly long input before spending time hashing it.
        if (PasswordPolicy.IsTooLong(request.Password))
        {
            return Results.Unauthorized();
        }

        User? user = null;
        try
        {
            user = await userQueries.GetByEmailAsync(Email.Create(request.Email), cancellationToken);
        }
        catch (AccessException)
        {
            // An unusable email address is just another failed login.
        }

        var hash = user?.PasswordHash ?? (_decoyHash ??= passwordHasher.HashPassword(null!, "decoy-password"));
        var result = passwordHasher.VerifyHashedPassword(user!, hash, request.Password ?? string.Empty);

        if (user is null || result == PasswordVerificationResult.Failed)
        {
            return Results.Unauthorized();
        }

        await SignIn.For(httpContext, user);
        return Results.Ok(UserDto.From(user));
    }
}
