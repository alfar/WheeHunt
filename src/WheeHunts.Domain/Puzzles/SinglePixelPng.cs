using System.IO.Compression;

namespace WheeHunts.Domain.Puzzles;

/// <summary>A one-pixel PNG of one colour, as a data URI. Built by hand so the domain needs no imaging library.</summary>
public static class SinglePixelPng
{
    private static readonly uint[] CrcTable = BuildCrcTable();

    public static string DataUri(int r, int g, int b) =>
        "data:image/png;base64," + Convert.ToBase64String(Build(r, g, b));

    public static byte[] Build(int r, int g, int b)
    {
        using var png = new MemoryStream();
        png.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);

        // 1 x 1, 8 bits per channel, colour type 2 (RGB), no interlace.
        Chunk(png, "IHDR", [0, 0, 0, 1, 0, 0, 0, 1, 8, 2, 0, 0, 0]);

        // One scanline: filter type 0, then the pixel.
        using var raw = new MemoryStream();
        using (var zlib = new ZLibStream(raw, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            zlib.Write([0, (byte)r, (byte)g, (byte)b]);
        }

        Chunk(png, "IDAT", raw.ToArray());
        Chunk(png, "IEND", []);
        return png.ToArray();
    }

    private static void Chunk(Stream to, string type, byte[] data)
    {
        var typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
        to.Write(BigEndian((uint)data.Length));
        to.Write(typeBytes);
        to.Write(data);

        var crc = 0xFFFFFFFFu;
        foreach (var value in typeBytes.Concat(data))
        {
            crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        }

        to.Write(BigEndian(crc ^ 0xFFFFFFFFu));
    }

    private static byte[] BigEndian(uint value) =>
        [(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            }

            table[n] = c;
        }

        return table;
    }
}
