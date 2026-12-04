using System.Text.Json.Nodes;
using Media.Domain.Assets;
using Media.Domain.Services;
using WheeHunts.Domain.Play;

namespace WheeHunts.Api.Attachments;

/// <summary>
/// Turns the uploaded images in a player's view into addresses. The domain builds the view without knowing about
/// Media, so an image block holds a <c>mediaId</c>. Here, in the response, each one becomes a <c>url</c> (signed and
/// short-lived for a private image), so the phone never sees an id and the player app draws a plain address.
/// Only blocks that are in the view get a url: a block hidden by its condition is not in the view at all, so a
/// picture cannot be fetched before the game reveals it.
/// </summary>
internal static class PlayerViewMedia
{
    public static async Task ResolveAsync(PlayerView view, IMediaService media, CancellationToken cancellationToken)
    {
        var references = new List<(JsonObject Node, Guid Id)>();
        if (view.Scene is not null)
        {
            CollectBlocks(view.Scene.Blocks, references);
        }

        // Item icons: the inventory and the scene floor of the view, and the same icons inside status blocks.
        foreach (var stack in view.Inventory.Concat(view.SceneItems))
        {
            Collect(stack.Icon, references);
        }

        if (references.Count == 0)
        {
            return;
        }

        // One query for every image in the view; the phone polls often.
        var urls = await media.GetUrlsAsync(
            references.Select(r => r.Id).Distinct().ToList(), MediaVariant.Display, cancellationToken);

        foreach (var (node, id) in references)
        {
            node.Remove("mediaId");
            // An image that has since been deleted gets no address; the block still shows its description.
            node["url"] = urls.TryGetValue(id, out var url) ? url : null;
        }
    }

    // Blocks inside containers carry images too.
    private static void CollectBlocks(IEnumerable<BlockView> blocks, List<(JsonObject, Guid)> references)
    {
        foreach (var block in blocks)
        {
            Collect(block.Content, references);
            foreach (var area in block.Children.Values)
            {
                CollectBlocks(area, references);
            }
        }
    }

    private static void Collect(JsonNode? node, List<(JsonObject, Guid)> references)
    {
        switch (node)
        {
            case JsonObject obj:
                if (obj["mediaId"] is JsonValue value
                    && value.TryGetValue<string>(out var text)
                    && Guid.TryParseExact(text, "D", out var id))
                {
                    references.Add((obj, id));
                }

                foreach (var (_, child) in obj.ToList())
                {
                    Collect(child, references);
                }

                break;
            case JsonArray array:
                foreach (var child in array)
                {
                    Collect(child, references);
                }

                break;
        }
    }
}
