using Media.Domain.Assets;

namespace Media.Infrastructure.Storage;

/// <summary>
/// Keeps files under one root: {root}/{first two hex digits}/{id}/{variant}.webp. The path is built only from a
/// GUID and a variant from the fixed list, never from user input, so it cannot leave the root.
/// </summary>
public sealed class LocalDiskBlobStore(string root) : IBlobStore
{
    public async Task WriteAsync(MediaId id, string variant, byte[] content, CancellationToken cancellationToken = default)
    {
        var path = PathFor(id, variant);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // Write to a temporary name first so a reader never sees half a file.
        var temp = path + ".tmp";
        await File.WriteAllBytesAsync(temp, content, cancellationToken);
        File.Move(temp, path, overwrite: true);
    }

    public Task<Stream?> OpenReadAsync(MediaId id, string variant, CancellationToken cancellationToken = default)
    {
        var path = PathFor(id, variant);
        Stream? stream = File.Exists(path)
            ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true)
            : null;
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(MediaId id, CancellationToken cancellationToken = default)
    {
        var directory = DirectoryFor(id);
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }

        return Task.CompletedTask;
    }

    private string DirectoryFor(MediaId id)
    {
        var name = id.Value.ToString("N");
        return Path.Combine(root, name[..2], name);
    }

    private string PathFor(MediaId id, string variant)
    {
        if (!MediaVariant.IsKnown(variant))
        {
            throw new ArgumentException($"Unknown variant '{variant}'.", nameof(variant));
        }

        return Path.Combine(DirectoryFor(id), variant + ".webp");
    }
}
