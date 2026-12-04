using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Play;

/// <summary>Whether a Character may enter a Scene: open, not reachable from where they are, or reachable but locked.</summary>
public enum SceneAccess { Open, NotReachable, Locked }

/// <summary>
/// The answer to "may this phone open that scene now?". <see cref="Why"/> says which checks failed, for the author
/// ("why is this locked?"); it is never sent to a phone, which would give the rule away.
/// </summary>
public sealed record SceneAccessInspection(SceneAccess Access, Explanation? Why);
