namespace WheeHunts.Domain;

internal static class Guard
{
    /// <summary>Trims the value and requires it to be non-empty and within <paramref name="maxLength"/>.</summary>
    public static string Required(string? value, int maxLength, string field)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new DomainException($"{field}.required", $"{field} is required.");
        }

        if (trimmed.Length > maxLength)
        {
            throw new DomainException(
                $"{field}.too-long",
                $"{field} must be at most {maxLength} characters.",
                new Dictionary<string, object?> { ["max"] = maxLength });
        }

        return trimmed;
    }

    /// <summary>Trims the value; blank becomes null; enforces <paramref name="maxLength"/>.</summary>
    public static string? Optional(string? value, int maxLength, string field)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > maxLength)
        {
            throw new DomainException(
                $"{field}.too-long",
                $"{field} must be at most {maxLength} characters.",
                new Dictionary<string, object?> { ["max"] = maxLength });
        }

        return trimmed;
    }
}
