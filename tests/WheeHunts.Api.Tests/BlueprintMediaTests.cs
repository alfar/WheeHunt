using System.Text.Json;
using Media.Domain.Assets;
using Media.Domain.Services;
using WheeHunts.Api.Attachments;
using WheeHunts.Domain;

namespace WheeHunts.Api.Tests;

/// <summary>
/// Which uploaded images may go into a Blueprint's blocks: public ones only, whoever uploaded them. These need no
/// database: the Media service is replaced by a fake that knows which images are public.
/// </summary>
public class BlueprintMediaTests
{
    private static readonly Guid PublicOne = Guid.NewGuid();
    private static readonly Guid PublicTwo = Guid.NewGuid();
    private static readonly Guid Private = Guid.NewGuid();
    private static readonly Guid Unknown = Guid.NewGuid();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static string ImageBlocks(params Guid[] ids) =>
        "[" + string.Join(",", ids.Select((id, i) =>
            $$"""{ "id": "b{{i}}", "type": "image", "config": { "image": { "kind": "asset", "mediaId": "{{id}}" }, "alt": "x" } }""")) + "]";

    private static FakeMedia Media() => new(publicIds: [PublicOne, PublicTwo]); // Private exists but is not public

    [Fact]
    public async Task Public_images_are_accepted_whoever_uploaded_them()
    {
        // The fake is not told who is asking: ownership plays no part, which is what lets a copy keep the original's images.
        await BlueprintMedia.EnsurePublicAsync(Json(ImageBlocks(PublicOne, PublicTwo)), Media(), Ct);
    }

    [Theory]
    [InlineData("private")]
    [InlineData("unknown")]
    public async Task A_private_image_and_a_missing_one_are_refused_the_same_way(string which)
    {
        var id = which == "private" ? Private : Unknown;

        var error = await Assert.ThrowsAsync<DomainException>(() =>
            BlueprintMedia.EnsurePublicAsync(Json(ImageBlocks(id)), Media(), Ct));

        Assert.Equal("blueprint.media.unavailable", error.Code);
        Assert.Equal(id, error.Parameters["id"]);
    }

    [Fact]
    public async Task One_private_image_among_public_ones_refuses_the_whole_document()
    {
        var error = await Assert.ThrowsAsync<DomainException>(() =>
            BlueprintMedia.EnsurePublicAsync(Json(ImageBlocks(PublicOne, Private, PublicTwo)), Media(), Ct));

        Assert.Equal(Private, error.Parameters["id"]);
    }

    [Fact]
    public async Task Hint_cards_and_setup_blocks_follow_the_same_rule()
    {
        var hint = Json($$"""
            [ { "id": "h", "type": "hint-card", "config": { "text": "x", "image": { "kind": "asset", "mediaId": "{{Private}}" }, "imageAlt": "y" } } ]
            """);
        var setup = Json($$"""
            [ { "id": "s", "section": "setup", "type": "image", "config": { "image": { "kind": "asset", "mediaId": "{{Private}}" }, "alt": "y" } } ]
            """);
        var sprite = Json($$"""
            [ { "id": "p", "type": "image", "config": { "image": { "kind": "sprite", "sheet": { "kind": "asset", "mediaId": "{{Private}}" }, "columns": 2, "rows": 2, "index": 1 }, "alt": "y" } } ]
            """);

        Assert.Equal("blueprint.media.unavailable",
            (await Assert.ThrowsAsync<DomainException>(() => BlueprintMedia.EnsurePublicAsync(hint, Media(), Ct))).Code);
        Assert.Equal("blueprint.media.unavailable",
            (await Assert.ThrowsAsync<DomainException>(() => BlueprintMedia.EnsurePublicAsync(setup, Media(), Ct))).Code);
        // A private sprite sheet is as private as a private picture.
        Assert.Equal("blueprint.media.unavailable",
            (await Assert.ThrowsAsync<DomainException>(() => BlueprintMedia.EnsurePublicAsync(sprite, Media(), Ct))).Code);
    }

    [Fact]
    public async Task A_document_without_images_does_not_ask_media_anything()
    {
        var media = Media();

        await BlueprintMedia.EnsurePublicAsync(
            Json("""[ { "id": "t", "type": "text", "config": { "text": "hej" } } ]"""), media, Ct);

        Assert.Equal(0, media.Calls);
    }

    /// <summary>Knows only which images are public. Everything else is not part of this check.</summary>
    private sealed class FakeMedia(IEnumerable<Guid> publicIds) : IMediaService
    {
        private readonly HashSet<Guid> _public = [.. publicIds];

        public int Calls { get; private set; }

        public Task<IReadOnlySet<Guid>> FilterPublicAsync(
            IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult<IReadOnlySet<Guid>>(ids.Where(_public.Contains).ToHashSet());
        }

        public Task<IReadOnlySet<Guid>> FilterUsableAsync(
            IReadOnlyCollection<Guid> ids, Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<MediaAsset> UploadAsync(Guid ownerId, Stream content, MediaVisibility visibility, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<MediaAsset?> FindAsync(MediaId id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task DeleteAsync(MediaId id, Guid ownerId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<string> GetUrlAsync(MediaId id, string variant, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<Guid, string>> GetUrlsAsync(IReadOnlyCollection<Guid> ids, string variant, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<int> SweepAsync(TimeSpan grace, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
