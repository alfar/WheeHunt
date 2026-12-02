namespace Media.Domain.Assets;

/// <summary>
/// The sizes generated on upload, so no page has to load a full-size original. Dimensions are the longest side in
/// pixels; an image is never enlarged.
/// </summary>
public static class MediaVariant
{
    public const string Thumb = "thumb";
    public const string Display = "display";

    public static IReadOnlyDictionary<string, int> MaxSides { get; } =
        new Dictionary<string, int> { [Thumb] = 320, [Display] = 1600 };

    public static bool IsKnown(string? variant) => variant is not null && MaxSides.ContainsKey(variant);
}
