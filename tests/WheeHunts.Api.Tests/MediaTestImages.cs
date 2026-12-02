using System.Text;
using SkiaSharp;

namespace WheeHunts.Api.Tests;

/// <summary>Small generated images for the Media tests, so no binary fixtures live in the repo.</summary>
internal static class MediaTestImages
{
    /// <summary>Text that must never survive an upload. It is hidden in the metadata of <see cref="JpegWithMetadata"/>.</summary>
    public const string SecretMarker = "GPS-LAT-55.6761-LON-12.5683";

    private static byte[] Encode(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.CornflowerBlue);
        using var paint = new SKPaint { Color = SKColors.OrangeRed };
        canvas.DrawRect(0, 0, width / 4f, height / 4f, paint); // marks the top-left corner
        using var image = SKImage.FromBitmap(bitmap);
        return image.Encode(format, 90).ToArray();
    }

    public static byte[] Png(int width, int height) => Encode(width, height, SKEncodedImageFormat.Png);

    public static byte[] Jpeg(int width, int height) => Encode(width, height, SKEncodedImageFormat.Jpeg);

    /// <summary>
    /// A JPEG with an EXIF block that says "rotate 90 degrees" (orientation 6) and carries a recognisable secret,
    /// as a phone photo carries GPS coordinates. The stored image must be turned upright and lose the block.
    /// </summary>
    public static byte[] JpegWithMetadata(int width, int height)
    {
        var jpeg = Jpeg(width, height);

        var exif = new List<byte>();
        exif.AddRange("Exif\0\0"u8.ToArray());
        exif.AddRange("MM\0*"u8.ToArray());                    // big-endian TIFF header
        exif.AddRange(new byte[] { 0, 0, 0, 8 });              // first IFD at offset 8
        exif.AddRange(new byte[] { 0, 1 });                    // one entry
        exif.AddRange(new byte[] { 0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, 6, 0, 0 }); // Orientation = 6
        exif.AddRange(new byte[] { 0, 0, 0, 0 });              // no next IFD
        exif.AddRange(Encoding.ASCII.GetBytes(SecretMarker));

        var segment = new List<byte> { 0xFF, 0xE1 };
        var length = exif.Count + 2;
        segment.Add((byte)(length >> 8));
        segment.Add((byte)(length & 0xFF));
        segment.AddRange(exif);

        // Right after the start-of-image marker.
        return [.. jpeg[..2], .. segment, .. jpeg[2..]];
    }

    /// <summary>A valid 1x1 GIF: a real image, but not one of the accepted formats.</summary>
    public static byte[] Gif() => Convert.FromBase64String("R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7");

    /// <summary>
    /// A PNG whose header claims 10000x10000 pixels, with no pixel data. A few dozen bytes that would decode to
    /// hundreds of megabytes if the decoder were trusted.
    /// </summary>
    public static byte[] PngClaimingHugeDimensions()
    {
        var ihdr = new List<byte>();
        ihdr.AddRange(BigEndian(10000));
        ihdr.AddRange(BigEndian(10000));
        ihdr.AddRange(new byte[] { 8, 2, 0, 0, 0 }); // 8-bit RGB

        var png = new List<byte> { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        png.AddRange(Chunk("IHDR", ihdr.ToArray()));
        // An empty compressed stream: enough for a decoder to accept the header without having any pixels.
        png.AddRange(Chunk("IDAT", [0x78, 0x9C, 0x03, 0x00, 0x00, 0x00, 0x00, 0x01]));
        png.AddRange(Chunk("IEND", []));
        return png.ToArray();
    }

    public static byte[] Svg() =>
        Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>");

    private static byte[] BigEndian(uint value) =>
        [(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];

    private static byte[] Chunk(string type, byte[] data)
    {
        var typeAndData = Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
        return [.. BigEndian((uint)data.Length), .. typeAndData, .. BigEndian(Crc32(typeAndData))];
    }

    private static uint Crc32(byte[] bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in bytes)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return ~crc;
    }
}
