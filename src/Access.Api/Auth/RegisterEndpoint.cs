using Access.Api.Users.Dto;
using Access.Domain;
using Access.Domain.Users;
using Access.Domain.Users.ValueObjects;
using Access.Infrastructure;
using Access.Infrastructure.Queries;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Access.Api.Auth;

internal class RegisterEndpoint
{
    public record RegisterRequest(string Email, string DisplayName, string Password);

    /// <summary>Open to anyone: creates the account and signs the new user in.</summary>
    internal static async Task<IResult> Handle(
        RegisterRequest request,
        HttpContext httpContext,
        IAccessUnitOfWork unitOfWork,
        IUserQueries userQueries,
        IPasswordHasher<User> passwordHasher,
        CancellationToken cancellationToken
    )
    {
        var email = Email.Create(request.Email);
        PasswordPolicy.Validate(request.Password);

        var user = User.Register(email, request.DisplayName, passwordHasher.HashPassword(null!, request.Password));

        // Saying "already registered" lets someone probe which addresses have accounts. We accept that for
        // sign-up (the person needs to be told) and limit it with rate limiting.
        if (await userQueries.GetByEmailAsync(email, cancellationToken) is not null)
        {
            throw EmailTaken();
        }

        unitOfWork.GetRepository<User, UserId>().Add(user);
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // If two sign-ups with the same address raced past the check above, the unique index caught it.
            // Anything else that went wrong with the save is not ours to hide.
            if (await userQueries.GetByEmailAsync(email, cancellationToken) is not null)
            {
                throw EmailTaken();
            }

            throw;
        }

        await SignIn.For(httpContext, user);
        return Results.Created("/api/auth/me", UserDto.From(user));
    }

    private static AccessException EmailTaken() =>
        new("access.email.taken", "An account with that email address already exists.", AccessErrorKind.Conflict);
}
