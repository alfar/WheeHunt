using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Blueprints;

/// <summary>
/// A traversable link between two Scenes. In the real world it means "scanning B right after A is
/// allowed". A Scene that has an <see cref="Enforced"/> connection pointing at it can only be entered from a Scene
/// that has a connection to it, so arriving from anywhere else is refused (the "wrong way" lock). An enforced
/// connection may also carry an unlock condition (<see cref="UnlockWhen"/>), in the rules condition language: while
/// it does not hold, the way through is locked.
/// </summary>
public sealed class Connection
{
    public const int MaxUnlockWhenJsonLength = 20_000;

    // Required by EF Core.
    private Connection() { }

    internal Connection(Guid id, Guid fromSceneId, Guid toSceneId, bool enforced, string? unlockWhenJson = null)
    {
        Id = id;
        FromSceneId = fromSceneId;
        ToSceneId = toSceneId;
        Enforced = enforced;
        UnlockWhenJson = unlockWhenJson;
    }

    public Guid Id { get; private set; }

    public Guid FromSceneId { get; private set; }

    public Guid ToSceneId { get; private set; }

    public bool Enforced { get; internal set; }

    /// <summary>The unlock condition as JSON, or null for none. Only an enforced connection can have one. Stored as jsonb.</summary>
    public string? UnlockWhenJson { get; internal set; }

    public Condition? UnlockWhen => UnlockWhenJson is null ? null : RuleParser.ParseCondition(UnlockWhenJson);
}
