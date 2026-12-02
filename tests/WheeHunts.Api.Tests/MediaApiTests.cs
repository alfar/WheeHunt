using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Media.Domain.Assets;
using Media.Domain.Services;
using Media.Domain.Signing;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace WheeHunts.Api.Tests;

public class MediaApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private record Uploaded(Guid Id, int Width, int Height, string Visibility, string Thumb, string Display);

    private static async Task<HttpResponseMessage> UploadRaw(
        HttpClient client, byte[] content, string fileName = "photo.png", string contentType = "image/png",
        string? visibility = null)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(file, "file", fileName);
        if (visibility is not null)
        {
            form.Add(new StringContent(visibility), "visibility");
        }

        return await client.PostAsync("/api/media", form, Ct);
    }

    private static async Task<Uploaded> Upload(HttpClient client, byte[] content, string? visibility = null)
    {
        var response = await UploadRaw(client, content, visibility: visibility);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Uploaded>(Ct))!;
    }

    private static async Task<string> ErrorCode(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return doc.RootElement.GetProperty("code").GetString()!;
    }

    private static async Task<Guid> UserId(HttpClient client)
    {
        using var doc = JsonDocument.Parse(await client.GetStringAsync("/api/auth/me", Ct));
        return doc.RootElement.GetProperty("userId").GetGuid();
    }

    private async Task<T> WithMedia<T>(Func<IMediaService, Task<T>> action)
    {
        using var scope = factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<IMediaService>());
    }

    private static SKCodec Decode(byte[] bytes) => SKCodec.Create(new SKMemoryStream(bytes))!;

    // --- Upload ---

    [Fact]
    public async Task Uploading_needs_a_signed_in_author()
    {
        using var anonymous = factory.CreateClient();

        var response = await UploadRaw(anonymous, MediaTestImages.Png(10, 10));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task An_upload_is_stored_as_webp_in_two_sizes_and_never_enlarged()
    {
        using var author = await factory.CreateAuthorClientAsync();

        var uploaded = await Upload(author, MediaTestImages.Png(3000, 2000));

        Assert.Equal(3000, uploaded.Width);
        Assert.Equal(2000, uploaded.Height);
        Assert.Equal("private", uploaded.Visibility);

        var display = await author.GetAsync(uploaded.Display, Ct);
        Assert.Equal(HttpStatusCode.OK, display.StatusCode);
        Assert.Equal("image/webp", display.Content.Headers.ContentType?.MediaType);
        using (var codec = Decode(await display.Content.ReadAsByteArrayAsync(Ct)))
        {
            Assert.Equal(SKEncodedImageFormat.Webp, codec.EncodedFormat);
            Assert.Equal(1600, codec.Info.Width);
            Assert.Equal(1067, codec.Info.Height);
        }

        using (var codec = Decode(await author.GetByteArrayAsync(uploaded.Thumb, Ct)))
        {
            Assert.Equal(320, codec.Info.Width);
            Assert.Equal(213, codec.Info.Height);
        }

        var small = await Upload(author, MediaTestImages.Png(100, 80));
        using var smallCodec = Decode(await author.GetByteArrayAsync(small.Display, Ct));
        Assert.Equal(100, smallCodec.Info.Width); // never enlarged
    }

    [Fact]
    public async Task Metadata_such_as_gps_is_stripped_and_the_photo_is_turned_upright()
    {
        using var author = await factory.CreateAuthorClientAsync();
        var original = MediaTestImages.JpegWithMetadata(200, 100);
        Assert.Contains(MediaTestImages.SecretMarker, Encoding.ASCII.GetString(original)); // the fixture has it

        var uploaded = await Upload(author, original);

        // The orientation (rotate 90) was applied to the pixels: 200x100 on the sensor is 100x200 upright.
        Assert.Equal(100, uploaded.Width);
        Assert.Equal(200, uploaded.Height);

        foreach (var variant in new[] { uploaded.Thumb, uploaded.Display })
        {
            var stored = await author.GetByteArrayAsync(variant, Ct);
            Assert.DoesNotContain(MediaTestImages.SecretMarker, Encoding.ASCII.GetString(stored));
            Assert.DoesNotContain("Exif", Encoding.ASCII.GetString(stored));
        }
    }

    [Fact]
    public async Task A_file_that_is_not_an_image_is_rejected_whatever_it_claims_to_be()
    {
        using var author = await factory.CreateAuthorClientAsync();

        var text = await UploadRaw(author, Encoding.UTF8.GetBytes("just some text"), "photo.png", "image/png");
        Assert.Equal(HttpStatusCode.BadRequest, text.StatusCode);
        Assert.Equal("media.image.invalid", await ErrorCode(text));

        var svg = await UploadRaw(author, MediaTestImages.Svg(), "logo.svg", "image/svg+xml");
        Assert.Equal(HttpStatusCode.BadRequest, svg.StatusCode);
        Assert.Equal("media.image.invalid", await ErrorCode(svg));

        // The real bytes decide, not the extension or the declared type.
        var disguised = await UploadRaw(author, MediaTestImages.Svg(), "photo.jpg", "image/jpeg");
        Assert.Equal(HttpStatusCode.BadRequest, disguised.StatusCode);
    }

    [Fact]
    public async Task A_real_image_in_a_format_we_do_not_accept_is_rejected()
    {
        using var author = await factory.CreateAuthorClientAsync();

        var response = await UploadRaw(author, MediaTestImages.Gif(), "anim.gif", "image/gif");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("media.type.unsupported", await ErrorCode(response));
    }

    [Fact]
    public async Task An_oversized_file_is_rejected()
    {
        using var author = await factory.CreateAuthorClientAsync();
        var tooBig = new byte[(int)MediaPolicy.MaxUploadBytes + 512 * 1024];

        var response = await UploadRaw(author, tooBig);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal("media.file.too-large", await ErrorCode(response));
    }

    [Fact]
    public async Task An_image_with_too_many_pixels_is_rejected_before_it_is_decoded()
    {
        using var author = await factory.CreateAuthorClientAsync();

        var response = await UploadRaw(author, MediaTestImages.PngClaimingHugeDimensions());

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal("media.image.too-many-pixels", await ErrorCode(response));
    }

    [Fact]
    public async Task A_missing_file_or_an_unknown_visibility_is_rejected()
    {
        using var author = await factory.CreateAuthorClientAsync();

        var empty = await author.PostAsync("/api/media", new MultipartFormDataContent { { new StringContent("x"), "other" } }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal("media.file.required", await ErrorCode(empty));

        var odd = await UploadRaw(author, MediaTestImages.Png(10, 10), visibility: "friends");
        Assert.Equal(HttpStatusCode.BadRequest, odd.StatusCode);
        Assert.Equal("media.visibility.invalid", await ErrorCode(odd));
    }

    [Fact]
    public async Task Error_messages_follow_the_request_language()
    {
        using var author = await factory.CreateAuthorClientAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/media")
        {
            Content = new MultipartFormDataContent { { new ByteArrayContent(MediaTestImages.Gif()), "file", "a.gif" } },
        };
        request.Headers.AcceptLanguage.ParseAdd("en");

        var response = await author.SendAsync(request, Ct);

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.Equal("Only JPEG, PNG and WebP images can be uploaded.", doc.RootElement.GetProperty("detail").GetString());
    }

    // --- Reading: public and private ---

    [Fact]
    public async Task A_public_file_can_be_fetched_by_anyone_and_cached_for_good()
    {
        using var author = await factory.CreateAuthorClientAsync();
        var uploaded = await Upload(author, MediaTestImages.Png(50, 50), visibility: "public");
        using var anonymous = factory.CreateClient();

        var response = await anonymous.GetAsync(uploaded.Thumb, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("public, max-age=31536000, immutable", response.Headers.CacheControl?.ToString());
        Assert.Contains("nosniff", response.Headers.GetValues("X-Content-Type-Options"));
    }

    [Fact]
    public async Task A_private_file_is_visible_to_its_owner_only_and_never_cached_publicly()
    {
        using var owner = await factory.CreateAuthorClientAsync();
        using var other = await factory.CreateAuthorClientAsync("Someone Else");
        using var anonymous = factory.CreateClient();
        var uploaded = await Upload(owner, MediaTestImages.Png(50, 50));

        var mine = await owner.GetAsync(uploaded.Display, Ct);
        Assert.Equal(HttpStatusCode.OK, mine.StatusCode);
        Assert.True(mine.Headers.CacheControl?.Private);
        Assert.False(mine.Headers.CacheControl?.Public);

        var theirs = await other.GetAsync(uploaded.Display, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, theirs.StatusCode);
        Assert.Equal("media.forbidden", await ErrorCode(theirs));

        Assert.Equal(HttpStatusCode.Forbidden, (await anonymous.GetAsync(uploaded.Display, Ct)).StatusCode);
    }

    [Fact]
    public async Task A_signed_address_opens_a_private_file_for_an_anonymous_player()
    {
        using var owner = await factory.CreateAuthorClientAsync();
        using var player = factory.CreateClient();
        var uploaded = await Upload(owner, MediaTestImages.Png(50, 50));

        var url = await WithMedia(m => m.GetUrlAsync(MediaId.From(uploaded.Id), MediaVariant.Display, Ct));

        Assert.Contains("sig=", url);
        var response = await player.GetAsync(url, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.Private);
        Assert.Equal(TimeSpan.FromHours(1), response.Headers.CacheControl?.MaxAge);
    }

    [Fact]
    public async Task A_tampered_signed_address_is_refused()
    {
        using var owner = await factory.CreateAuthorClientAsync();
        using var player = factory.CreateClient();
        var uploaded = await Upload(owner, MediaTestImages.Png(50, 50));
        var url = await WithMedia(m => m.GetUrlAsync(MediaId.From(uploaded.Id), MediaVariant.Display, Ct));

        // A different signature, a different expiry, and no signature at all.
        var badSignature = url[..^2] + (url[^1] == 'A' ? "BB" : "AA");
        Assert.Equal(HttpStatusCode.Forbidden, (await player.GetAsync(badSignature, Ct)).StatusCode);

        var exp = long.Parse(System.Text.RegularExpressions.Regex.Match(url, @"exp=(\d+)").Groups[1].Value);
        var later = url.Replace($"exp={exp}", $"exp={exp + 3600}");
        Assert.Equal(HttpStatusCode.Forbidden, (await player.GetAsync(later, Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await player.GetAsync(uploaded.Display, Ct)).StatusCode);
    }

    [Fact]
    public async Task A_signature_for_one_file_or_size_does_not_open_another()
    {
        using var owner = await factory.CreateAuthorClientAsync();
        using var player = factory.CreateClient();
        var first = await Upload(owner, MediaTestImages.Png(50, 50));
        var second = await Upload(owner, MediaTestImages.Png(60, 60));
        var firstUrl = await WithMedia(m => m.GetUrlAsync(MediaId.From(first.Id), MediaVariant.Thumb, Ct));
        var query = firstUrl[firstUrl.IndexOf('?')..];

        Assert.Equal(HttpStatusCode.OK, (await player.GetAsync(first.Thumb + query, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await player.GetAsync(second.Thumb + query, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await player.GetAsync(first.Display + query, Ct)).StatusCode);
    }

    [Fact]
    public async Task An_expired_signature_is_refused()
    {
        using var owner = await factory.CreateAuthorClientAsync();
        using var player = factory.CreateClient();
        var uploaded = await Upload(owner, MediaTestImages.Png(50, 50));
        var signer = new MediaUrlSigner([ApiFactory.MediaSigningKey]);
        var id = MediaId.From(uploaded.Id);

        var (expires, signature) = signer.Sign(id, MediaVariant.Display, DateTimeOffset.UtcNow.AddHours(-3));
        Assert.True(DateTimeOffset.FromUnixTimeSeconds(expires) < DateTimeOffset.UtcNow);
        var expired = await player.GetAsync($"{uploaded.Display}?exp={expires}&sig={signature}", Ct);
        Assert.Equal(HttpStatusCode.Forbidden, expired.StatusCode);

        // The same key and a valid time does work, so the refusal above was about the expiry.
        var (freshExpires, freshSignature) = signer.Sign(id, MediaVariant.Display, DateTimeOffset.UtcNow);
        var fresh = await player.GetAsync($"{uploaded.Display}?exp={freshExpires}&sig={freshSignature}", Ct);
        Assert.Equal(HttpStatusCode.OK, fresh.StatusCode);
    }

    [Fact]
    public async Task A_public_file_gets_a_plain_address_without_a_signature()
    {
        using var owner = await factory.CreateAuthorClientAsync();
        var uploaded = await Upload(owner, MediaTestImages.Png(50, 50), visibility: "public");

        var url = await WithMedia(m => m.GetUrlAsync(MediaId.From(uploaded.Id), MediaVariant.Thumb, Ct));

        Assert.Equal($"/api/media/{uploaded.Id}/thumb", url);
    }

    [Fact]
    public async Task Unknown_files_and_sizes_are_not_found()
    {
        using var author = await factory.CreateAuthorClientAsync();
        var uploaded = await Upload(author, MediaTestImages.Png(50, 50));

        var missing = await author.GetAsync($"/api/media/{Guid.NewGuid()}/display", Ct);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("media.not-found", await ErrorCode(missing));

        var size = await author.GetAsync($"/api/media/{uploaded.Id}/original", Ct);
        Assert.Equal(HttpStatusCode.NotFound, size.StatusCode);
        Assert.Equal("media.variant.unknown", await ErrorCode(size));
    }

    // --- Delete, claim and release ---

    [Fact]
    public async Task An_owner_can_delete_an_unclaimed_file()
    {
        using var author = await factory.CreateAuthorClientAsync();
        var uploaded = await Upload(author, MediaTestImages.Png(50, 50));

        var deleted = await author.DeleteAsync($"/api/media/{uploaded.Id}", Ct);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await author.GetAsync(uploaded.Display, Ct)).StatusCode);
    }

    [Fact]
    public async Task Someone_elses_file_cannot_be_deleted_and_looks_missing()
    {
        using var owner = await factory.CreateAuthorClientAsync();
        using var other = await factory.CreateAuthorClientAsync("Someone Else");
        var uploaded = await Upload(owner, MediaTestImages.Png(50, 50));

        var response = await other.DeleteAsync($"/api/media/{uploaded.Id}", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync(uploaded.Display, Ct)).StatusCode);
    }

    [Fact]
    public async Task A_file_that_is_in_use_cannot_be_deleted_until_it_is_released()
    {
        using var author = await factory.CreateAuthorClientAsync();
        var uploaded = await Upload(author, MediaTestImages.Png(50, 50));
        var id = MediaId.From(uploaded.Id);
        await WithMedia(async m => { await m.ClaimAsync(id, await UserId(author), Ct); return 0; });

        var blocked = await author.DeleteAsync($"/api/media/{uploaded.Id}", Ct);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal("media.in-use", await ErrorCode(blocked));

        await WithMedia(async m => { await m.ReleaseAsync(id, Ct); return 0; });
        Assert.Equal(HttpStatusCode.NoContent, (await author.DeleteAsync($"/api/media/{uploaded.Id}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Only_the_uploader_can_attach_a_fresh_upload_but_a_copy_may_share_an_existing_asset()
    {
        using var owner = await factory.CreateAuthorClientAsync();
        using var other = await factory.CreateAuthorClientAsync("Someone Else");
        var uploaded = await Upload(owner, MediaTestImages.Png(50, 50));
        var id = MediaId.From(uploaded.Id);
        var otherId = await UserId(other);

        // Another author cannot attach it, and cannot tell it exists.
        var ex = await Assert.ThrowsAsync<Media.Domain.MediaException>(
            () => WithMedia(async m => { await m.ClaimAsync(id, otherId, Ct); return 0; }));
        Assert.Equal("media.not-found", ex.Code);

        // A copy of a Blueprint shares the original author's asset: no owner check.
        await WithMedia(async m => { await m.ClaimAsync(id, null, Ct); return 0; });
        var asset = await WithMedia(m => m.FindAsync(id, Ct));
        Assert.Equal(1, asset!.ClaimCount);
    }

    [Fact]
    public async Task Claims_made_at_the_same_moment_are_all_counted()
    {
        using var author = await factory.CreateAuthorClientAsync();
        var uploaded = await Upload(author, MediaTestImages.Png(50, 50));
        var id = MediaId.From(uploaded.Id);

        // Each call has its own scope (and so its own database context), like separate requests.
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ =>
            WithMedia(async m => { await m.ClaimAsync(id, null, Ct); return 0; })));

        var asset = await WithMedia(m => m.FindAsync(id, Ct));
        Assert.Equal(4, asset!.ClaimCount);
    }

    [Fact]
    public async Task Claiming_an_unknown_asset_is_not_found()
    {
        var ex = await Assert.ThrowsAsync<Media.Domain.MediaException>(
            () => WithMedia(async m => { await m.ClaimAsync(MediaId.New(), null, Ct); return 0; }));

        Assert.Equal("media.not-found", ex.Code);
    }

    [Fact]
    public async Task The_sweep_deletes_only_unclaimed_assets_older_than_the_grace_period()
    {
        using var author = await factory.CreateAuthorClientAsync();
        var abandoned = await Upload(author, MediaTestImages.Png(50, 50));
        var used = await Upload(author, MediaTestImages.Png(50, 50));
        var released = await Upload(author, MediaTestImages.Png(50, 50));
        var userId = await UserId(author);
        await WithMedia(async m =>
        {
            await m.ClaimAsync(MediaId.From(used.Id), userId, Ct);
            await m.ClaimAsync(MediaId.From(released.Id), userId, Ct);
            await m.ReleaseAsync(MediaId.From(released.Id), Ct);
            return 0;
        });

        // Within the grace period nothing is deleted, however many are unclaimed.
        var tooEarly = await WithMedia(m => m.SweepAsync(TimeSpan.FromHours(24), Ct));
        Assert.Equal(0, tooEarly);
        Assert.Equal(HttpStatusCode.OK, (await author.GetAsync(abandoned.Display, Ct)).StatusCode);

        // With no grace, exactly the unclaimed ones go (other tests' unclaimed uploads may go too).
        await WithMedia(m => m.SweepAsync(TimeSpan.Zero, Ct));
        Assert.Equal(HttpStatusCode.NotFound, (await author.GetAsync(abandoned.Display, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await author.GetAsync(released.Display, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await author.GetAsync(used.Display, Ct)).StatusCode);
    }
}
