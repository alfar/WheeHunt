using WheeHunts.Domain.Blueprints;

namespace WheeHunts.Domain.Hunts;

/// <summary>
/// The Hunt validator (design document section 3.6): what is still missing before this hunt can be played at home.
/// For now that is a photo for every picture slot the plan uses; a slot without one shows no picture to the players.
/// </summary>
public static class HuntValidator
{
    public static IReadOnlyList<ValidationIssue> Validate(Hunt hunt, Blueprint blueprint)
    {
        var photos = hunt.SlotPhotos;
        return blueprint.SlotIds()
            .Where(slot => !photos.ContainsKey(slot))
            .Select(slot => new ValidationIssue(ValidationIssue.Warning, "hunt.slot.missing", slot))
            .ToList();
    }
}
