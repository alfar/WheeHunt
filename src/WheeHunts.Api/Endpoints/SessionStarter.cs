using Microsoft.EntityFrameworkCore;
using WheeHunts.Domain.Play;
using WheeHunts.Infrastructure;

namespace WheeHunts.Api.Endpoints;

internal static class SessionStarter
{
    private const int JoinCodeAttempts = 5;

    /// <summary>
    /// Saves a new session under a join code nobody else is using. The code is random, so a clash is rare; when the
    /// database refuses one (it is unique) another is tried. <paramref name="create"/> builds the session for a given code.
    /// </summary>
    public static async Task<Session> SaveAsync(WheeHuntsDbContext db, Func<string, Session> create, CancellationToken ct)
    {
        for (var attempt = 0; attempt < JoinCodeAttempts; attempt++)
        {
            var session = create(JoinCodes.Generate());
            db.Sessions.Add(session);
            try
            {
                await db.SaveChangesAsync(ct);
                return session;
            }
            catch (DbUpdateException)
            {
                // Almost certainly the join code collided with an existing one: try another. The session may already hold
                // a phone, so forget everything that was tracked rather than only the session.
                db.ChangeTracker.Clear();
            }
        }

        throw new InvalidOperationException("Could not find a free join code.");
    }
}
