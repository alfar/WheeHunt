using System.Text.Json;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Play;

/// <summary>One thing that was revealed to the players. <see cref="Seq"/> only ever grows.</summary>
public sealed record JournalEntry(int Seq, string Kind, string? Content, int? Seconds, string? Character, DateTimeOffset At);

/// <summary>
/// The record of what rules revealed (text, an image, a letter, a QR shown for N seconds). Keeping it in the
/// Session is what lets every phone see it and lets a letter collected earlier still be there later.
/// Only the latest entries are kept.
/// </summary>
internal sealed class Journal
{
    public const int MaxEntries = 200;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    private readonly List<JournalEntry> _entries;
    private int _next;

    private Journal(List<JournalEntry> entries, int next)
    {
        _entries = entries;
        _next = next;
    }

    public static Journal Empty => new([], 1);

    public static Journal Parse(string json)
    {
        var doc = JsonSerializer.Deserialize<Document>(json, Options)!;
        return new Journal(doc.Entries, doc.Next);
    }

    public void Add(Reveal reveal, string? forCharacter, DateTimeOffset now)
    {
        _entries.Add(new JournalEntry(_next++, KindName(reveal.Kind), reveal.Content, reveal.Seconds, forCharacter, now));
        if (_entries.Count > MaxEntries)
        {
            _entries.RemoveRange(0, _entries.Count - MaxEntries);
        }
    }

    /// <summary>The entries a Character may see: those meant for everyone, and those meant for them.</summary>
    public IReadOnlyList<JournalEntryView> VisibleTo(string? character) =>
        _entries
            .Where(e => e.Character is null || e.Character == character)
            .Select(e => new JournalEntryView(e.Seq, e.Kind, e.Content, e.Seconds, e.At))
            .ToList();

    public string ToJson() => JsonSerializer.Serialize(new Document(_next, _entries), Options);

    private static string KindName(RevealKind kind) => kind switch
    {
        RevealKind.FreeText => "freeText",
        RevealKind.Qr => "qr",
        _ => kind.ToString().ToLowerInvariant(),
    };

    private sealed record Document(int Next, List<JournalEntry> Entries);
}
