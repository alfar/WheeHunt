namespace WheeHunts.Domain.Blueprints;

/// <summary>
/// How a Scene is experienced. A physical Scene is unobserved by the system: the system only
/// learns something when players present a Secret (see design document, section 3.5).
/// </summary>
public enum SceneMedium
{
    Virtual = 0,
    Physical = 1,
    Hybrid = 2,
}
