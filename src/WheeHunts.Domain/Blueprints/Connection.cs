namespace WheeHunts.Domain.Blueprints;

/// <summary>
/// A traversable link between two Scenes. In the real world it means "scanning B right after A is
/// allowed"; when <see cref="Enforced"/> is true, arriving at B from anywhere else is refused.
/// </summary>
public sealed class Connection
{
    // Required by EF Core.
    private Connection() { }

    internal Connection(Guid id, Guid fromSceneId, Guid toSceneId, bool enforced)
    {
        Id = id;
        FromSceneId = fromSceneId;
        ToSceneId = toSceneId;
        Enforced = enforced;
    }

    public Guid Id { get; private set; }

    public Guid FromSceneId { get; private set; }

    public Guid ToSceneId { get; private set; }

    public bool Enforced { get; internal set; }
}
