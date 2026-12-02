using Media.Domain;
using Media.Domain.Assets;
using SkiaSharp;

namespace Media.Infrastructure.Imaging;

public sealed class SkiaImageProcessor : IImageProcessor
{
    private const int WebpQuality = 82;

    /// <summary>Only these are accepted. The format comes from the bytes, never from the file name or header.</summary>
    private static readonly SKEncodedImageFormat[] Allowed =
        [SKEncodedImageFormat.Jpeg, SKEncodedImageFormat.Png, SKEncodedImageFormat.Webp];

    public ProcessedImage Process(byte[] content)
    {
        using var stream = new SKMemoryStream(content);
        using var codec = SKCodec.Create(stream)
            ?? throw new MediaException("media.image.invalid", "The file is not an image that can be read.");

        if (!Allowed.Contains(codec.EncodedFormat))
        {
            throw new MediaException(
                "media.type.unsupported", "Only JPEG, PNG and WebP images are accepted.");
        }

        // From the header, before any pixels are decoded.
        if ((long)codec.Info.Width * codec.Info.Height > MediaPolicy.MaxPixels)
        {
            throw new MediaException(
                "media.image.too-many-pixels", "The image has too many pixels.", MediaErrorKind.TooLarge,
                new Dictionary<string, object?> { ["max"] = MediaPolicy.MaxPixels / 1_000_000 });
        }

        using var decoded = SKBitmap.Decode(codec)
            ?? throw new MediaException("media.image.invalid", "The file is not an image that can be read.");
        using var oriented = Orient(decoded, codec.EncodedOrigin);

        var variants = new Dictionary<string, byte[]>();
        foreach (var (name, maxSide) in MediaVariant.MaxSides)
        {
            variants[name] = Encode(oriented, maxSide);
        }

        return new ProcessedImage(oriented.Width, oriented.Height, variants);
    }

    private static byte[] Encode(SKBitmap bitmap, int maxSide)
    {
        var longest = Math.Max(bitmap.Width, bitmap.Height);
        SKBitmap? resized = null;
        try
        {
            var source = bitmap;
            if (longest > maxSide)
            {
                var scale = (double)maxSide / longest;
                var info = new SKImageInfo(
                    Math.Max(1, (int)Math.Round(bitmap.Width * scale)),
                    Math.Max(1, (int)Math.Round(bitmap.Height * scale)),
                    bitmap.ColorType, bitmap.AlphaType);
                resized = bitmap.Resize(info, SKFilterQuality.High)
                    ?? throw new MediaException("media.image.invalid", "The image could not be resized.");
                source = resized;
            }

            using var image = SKImage.FromBitmap(source);
            using var data = image.Encode(SKEncodedImageFormat.Webp, WebpQuality)
                ?? throw new MediaException("media.image.invalid", "The image could not be encoded.");
            return data.ToArray();
        }
        finally
        {
            resized?.Dispose();
        }
    }

    /// <summary>
    /// Applies the EXIF orientation to the pixels, because the orientation tag itself is dropped with the rest of
    /// the metadata. Without this a portrait phone photo would come out on its side.
    /// </summary>
    private static SKBitmap Orient(SKBitmap source, SKEncodedOrigin origin)
    {
        if (origin == SKEncodedOrigin.TopLeft)
        {
            // Hand back a copy so the caller can dispose both bitmaps uniformly.
            return source.Copy();
        }

        var swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var width = swap ? source.Height : source.Width;
        var height = swap ? source.Width : source.Height;

        var target = new SKBitmap(new SKImageInfo(width, height, source.ColorType, source.AlphaType));
        using var canvas = new SKCanvas(target);
        canvas.Clear(SKColors.Transparent);

        switch (origin)
        {
            case SKEncodedOrigin.TopRight: // mirror horizontally
                canvas.Translate(width, 0);
                canvas.Scale(-1, 1);
                break;
            case SKEncodedOrigin.BottomRight: // rotate 180
                canvas.Translate(width, height);
                canvas.RotateDegrees(180);
                break;
            case SKEncodedOrigin.BottomLeft: // mirror vertically
                canvas.Translate(0, height);
                canvas.Scale(1, -1);
                break;
            case SKEncodedOrigin.LeftTop: // transpose
                canvas.SetMatrix(new SKMatrix { ScaleX = 0, SkewX = 1, SkewY = 1, ScaleY = 0, Persp2 = 1 });
                break;
            case SKEncodedOrigin.RightTop: // rotate 90 clockwise
                canvas.Translate(width, 0);
                canvas.RotateDegrees(90);
                break;
            case SKEncodedOrigin.RightBottom: // transverse
                canvas.SetMatrix(new SKMatrix
                {
                    ScaleX = 0, SkewX = -1, TransX = width, SkewY = -1, ScaleY = 0, TransY = height, Persp2 = 1,
                });
                break;
            case SKEncodedOrigin.LeftBottom: // rotate 90 counter-clockwise
                canvas.Translate(0, height);
                canvas.RotateDegrees(-90);
                break;
        }

        canvas.DrawBitmap(source, 0, 0);
        return target;
    }
}
