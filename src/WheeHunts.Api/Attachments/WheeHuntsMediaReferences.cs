using Media.Domain.Services;
using Microsoft.EntityFrameworkCore;
using WheeHunts.Infrastructure;

namespace WheeHunts.Api.Attachments;

/// <summary>
/// Tells Media which uploaded images are still in use, so its sweep never deletes one that a Scene or a running
/// game needs. An image is "in use" when its id appears as an image reference in:
/// <list type="bullet">
/// <item>a Scene's blocks (<c>BlocksJson</c>) or setup blocks (<c>SetupBlocksJson</c>),</item>
/// <item>a Blueprint's item definitions (<c>ItemsJson</c>, the icons),</item>
/// <item>a Hunt's photos of the picture slots (<c>SlotsJson</c>, private images of the parent), and</item>
/// <item>a Session's snapshot of the content it plays (<c>SnapshotJson</c>), so a game in progress keeps its
/// pictures even after the author changes or removes them in the Blueprint.</item>
/// </list>
/// The ids are found in the stored JSON text. The property names are the ones in
/// <see cref="WheeHunts.Domain.Puzzles.MediaReferences.PropertyNames"/>. When something new stores an image id (a
/// Hunt photo, a Character picture), add its column to the query below, or its images will be swept.
/// </summary>
public sealed class WheeHuntsMediaReferences(WheeHuntsDbContext db) : IMediaReferences
{
    public async Task<IReadOnlySet<Guid>> FindReferencedAsync(
        IReadOnlyCollection<Guid> candidates, CancellationToken cancellationToken = default)
    {
        if (candidates.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var ids = candidates.ToArray();

        // $$""" so that the single braces of the regular expression are literal and {{ids}} is the parameter.
        // The expression only matches the canonical 36-character form, so the cast to uuid cannot fail.
        var found = await db.Database.SqlQuery<Guid>($$"""
            SELECT DISTINCT m[1]::uuid AS "Value"
            FROM (
                SELECT "BlocksJson"::text AS doc FROM scenes
                UNION ALL SELECT "SetupBlocksJson"::text FROM scenes
                UNION ALL SELECT "ItemsJson"::text FROM blueprints
                UNION ALL SELECT "SlotsJson"::text FROM hunts
                UNION ALL SELECT "SnapshotJson"::text FROM sessions
            ) AS documents
            CROSS JOIN LATERAL regexp_matches(
                documents.doc,
                '"mediaId"\s*:\s*"([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})"',
                'g') AS m
            WHERE m[1]::uuid = ANY({{ids}})
            """).ToListAsync(cancellationToken);

        return found.ToHashSet();
    }
}
