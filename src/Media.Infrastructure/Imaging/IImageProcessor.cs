namespace Media.Infrastructure.Imaging;

/// <summary>An accepted image: its dimensions after orientation, and the encoded bytes of every variant.</summary>
public sealed record ProcessedImage(int Width, int Height, IReadOnlyDictionary<string, byte[]> Variants);

public interface IImageProcessor
{
    /// <summary>
    /// Decodes the upload, applies its orientation, and encodes each variant from the pixels alone, so nothing
    /// else in the file (EXIF, GPS, camera data, embedded thumbnails) survives.
    /// Throws a <see cref="Media.Domain.MediaException"/> if the bytes are not an acceptable image.
    /// </summary>
    ProcessedImage Process(byte[] content);
}
