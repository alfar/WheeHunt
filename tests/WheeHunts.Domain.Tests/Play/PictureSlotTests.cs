using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Hunts;
using WheeHunts.Domain.Play;
using WheeHunts.Domain.Puzzles;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Play;

/// <summary>
/// A slot is a picture a Hunt fills with its own photo (a photo of the real screwdriver). The Blueprint only names the
/// slot; the Hunt holds the private photo; a game replaces the slot with the photo when it starts.
/// </summary>
public class PictureSlotTests
{
    private static readonly Guid Photo = Guid.Parse("0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b");
    private static readonly Guid OtherPhoto = Guid.Parse("0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5c");

    private const string SlotImage = """{ "id": "tool", "type": "image", "config": { "image": { "kind": "slot", "slot": "screwdriver" }, "alt": "The screwdriver" } }""";

    private static PlayFixtures WithSlotBlock()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetSceneBlocks(f.Hall.Id, J($"[ {SlotImage} ]"), T0);
        return f;
    }

    private static Hunt HuntOn(Blueprint blueprint) => Hunt.Create(blueprint, null, T0);

    // --- which slots a plan uses ---

    [Fact]
    public void Slots_are_found_in_blocks_inside_containers_hint_cards_and_item_icons_without_repeats_and_in_order()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetSceneBlocks(f.Hall.Id, J("""
            [ { "id": "wrap", "type": "box", "config": {}, "children": { "default": [
                { "id": "a", "type": "image", "config": { "image": { "kind": "slot", "slot": "toolbox" }, "alt": "x" } } ] } },
              { "id": "b", "type": "hint-card", "config": { "text": "x", "image": { "kind": "slot", "slot": "screwdriver" }, "imageAlt": "y" } },
              { "id": "c", "type": "image", "config": { "image": { "kind": "slot", "slot": "toolbox" }, "alt": "x" } } ]
            """), T0);
        f.Blueprint.SetItems(J("""[ { "id": "key", "name": "Key", "icon": { "kind": "slot", "slot": "the-key" } } ]"""), T0);

        Assert.Equal(["screwdriver", "the-key", "toolbox"], f.Blueprint.SlotIds());
    }

    [Fact]
    public void A_plan_with_only_uploads_and_addresses_has_no_slots_and_setup_blocks_do_not_count()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetSceneBlocks(f.Hall.Id, J("""[ { "id": "a", "type": "image", "config": { "image": { "kind": "url", "url": "https://e.test/a.png" }, "alt": "x" } } ]"""), T0);
        f.Blueprint.SetSceneSetupBlocks(f.Hall.Id, J("""
            [ { "id": "s", "section": "setup", "type": "image", "config": { "image": { "kind": "slot", "slot": "for-the-parent" }, "alt": "x" } } ]
            """), T0);

        Assert.Empty(f.Blueprint.SlotIds());
    }

    [Fact]
    public void Text_that_only_looks_like_a_slot_is_not_a_slot()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetSceneBlocks(f.Hall.Id, J("""[ { "id": "a", "type": "text", "config": { "text": "kind slot screwdriver" } } ]"""), T0);

        Assert.Empty(f.Blueprint.SlotIds());
    }

    // --- what a Hunt keeps ---

    [Fact]
    public void A_hunt_keeps_a_photo_for_a_slot_the_plan_uses_and_can_replace_and_remove_it()
    {
        var f = WithSlotBlock();
        var hunt = HuntOn(f.Blueprint);

        hunt.SetSlotPhoto(f.Blueprint, "screwdriver", Photo, T0.AddMinutes(1));
        Assert.Equal(Photo, hunt.SlotPhotos["screwdriver"]);
        Assert.Equal(T0.AddMinutes(1), hunt.UpdatedAt);

        hunt.SetSlotPhoto(f.Blueprint, "screwdriver", OtherPhoto, T0.AddMinutes(2));
        Assert.Equal(OtherPhoto, hunt.SlotPhotos["screwdriver"]);

        hunt.ClearSlotPhoto(f.Blueprint, "screwdriver", T0.AddMinutes(3));
        Assert.Empty(hunt.SlotPhotos);
    }

    [Fact]
    public void A_slot_the_plan_does_not_use_is_refused_and_changes_nothing()
    {
        var f = WithSlotBlock();
        var hunt = HuntOn(f.Blueprint);

        var set = Assert.Throws<DomainException>(() => hunt.SetSlotPhoto(f.Blueprint, "nothing", Photo, T0.AddMinutes(1)));
        var clear = Assert.Throws<DomainException>(() => hunt.ClearSlotPhoto(f.Blueprint, "nothing", T0.AddMinutes(1)));

        Assert.Equal(("hunt.slot.unknown", DomainErrorKind.NotFound), (set.Code, set.Kind));
        Assert.Equal("hunt.slot.unknown", clear.Code);
        Assert.Empty(hunt.SlotPhotos);
        Assert.Equal("{}", hunt.SlotsJson);
        Assert.Equal(T0, hunt.UpdatedAt);
    }

    [Fact]
    public void An_empty_photo_id_is_refused()
    {
        var f = WithSlotBlock();
        var hunt = HuntOn(f.Blueprint);

        Assert.Equal("hunt.slot.photo-unavailable", Assert.Throws<DomainException>(() => hunt.SetSlotPhoto(f.Blueprint, "screwdriver", Guid.Empty, T0)).Code);
        Assert.Empty(hunt.SlotPhotos);
    }

    [Fact]
    public void Photos_are_stored_so_the_search_for_images_in_use_finds_them()
    {
        var f = WithSlotBlock();
        var hunt = HuntOn(f.Blueprint);

        hunt.SetSlotPhoto(f.Blueprint, "screwdriver", Photo, T0);

        using var doc = JsonDocument.Parse(hunt.SlotsJson);
        Assert.Equal([Photo], MediaReferences.In(doc.RootElement)); // "mediaId" is the reserved name for an upload
    }

    [Fact]
    public void Syncing_lets_go_of_the_photos_of_slots_the_plan_no_longer_uses()
    {
        var f = WithSlotBlock();
        var hunt = HuntOn(f.Blueprint);
        hunt.SetSlotPhoto(f.Blueprint, "screwdriver", Photo, T0);
        f.Blueprint.SetSceneBlocks(f.Hall.Id, J("[]"), T0);

        var changed = hunt.SyncEntryPoints(f.Blueprint, T0.AddHours(1));

        Assert.True(changed);
        Assert.Empty(hunt.SlotPhotos);
    }

    [Fact]
    public void Syncing_keeps_the_photos_of_slots_that_are_still_used()
    {
        var f = WithSlotBlock();
        var hunt = HuntOn(f.Blueprint);
        hunt.SetSlotPhoto(f.Blueprint, "screwdriver", Photo, T0);

        var changed = hunt.SyncEntryPoints(f.Blueprint, T0.AddHours(1));

        Assert.False(changed);
        Assert.Equal(Photo, hunt.SlotPhotos["screwdriver"]);
    }

    // --- the hunt validator ---

    [Fact]
    public void The_hunt_validator_names_every_slot_without_a_photo()
    {
        var f = WithSlotBlock();
        f.Blueprint.SetItems(J("""[ { "id": "key", "name": "Key", "icon": { "kind": "slot", "slot": "the-key" } } ]"""), T0);
        var hunt = HuntOn(f.Blueprint);

        Assert.Equal(["screwdriver", "the-key"], HuntValidator.Validate(hunt, f.Blueprint).Select(i => i.Subject));

        hunt.SetSlotPhoto(f.Blueprint, "screwdriver", Photo, T0);
        var issue = Assert.Single(HuntValidator.Validate(hunt, f.Blueprint));
        Assert.Equal(("hunt.slot.missing", ValidationIssue.Warning, "the-key"), (issue.Code, issue.Severity, issue.Subject));

        hunt.SetSlotPhoto(f.Blueprint, "the-key", OtherPhoto, T0);
        Assert.Empty(HuntValidator.Validate(hunt, f.Blueprint));
    }

    // --- what a game plays ---

    [Fact]
    public void A_game_shows_the_hunts_photo_where_the_plan_has_a_slot()
    {
        var f = WithSlotBlock();
        var session = Session.Start(Guid.NewGuid(), f.Blueprint, "ABC234", T0, new Dictionary<string, Guid> { ["screwdriver"] = Photo });
        var phone = session.Join("p", T0);
        session.OpenScene(phone, f.Hall.Id.ToString(), T0);

        var image = session.View(phone, T0).Scene!.Blocks.Single().Content["image"]!;

        Assert.Equal(Photo.ToString(), (string?)image["mediaId"]); // the host turns it into a signed address
    }

    [Fact]
    public void A_slot_without_a_photo_shows_no_image_and_the_description_still_shows()
    {
        var f = WithSlotBlock();
        var session = Session.Start(Guid.NewGuid(), f.Blueprint, "ABC234", T0);
        var phone = session.Join("p", T0);
        session.OpenScene(phone, f.Hall.Id.ToString(), T0);

        var content = session.View(phone, T0).Scene!.Blocks.Single().Content;

        Assert.Null(content["image"]);
        Assert.Equal("The screwdriver", (string?)content["alt"]);
    }

    [Fact]
    public void The_photo_replaces_the_slot_inside_containers_and_in_item_icons_and_other_slots_stay()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetSceneBlocks(f.Hall.Id, J("""
            [ { "id": "wrap", "type": "box", "config": {}, "children": { "default": [
                { "id": "a", "type": "image", "config": { "image": { "kind": "slot", "slot": "toolbox" }, "alt": "x" } },
                { "id": "b", "type": "image", "config": { "image": { "kind": "slot", "slot": "other" }, "alt": "x" } } ] } },
              { "id": "inv", "type": "inventory", "config": {} } ]
            """), T0);
        f.Blueprint.SetItems(J("""[ { "id": "key", "name": "Key", "icon": { "kind": "slot", "slot": "toolbox" }, "start": [ { "character": "team" } ] } ]"""), T0);
        var session = Session.Start(Guid.NewGuid(), f.Blueprint, "ABC234", T0, new Dictionary<string, Guid> { ["toolbox"] = Photo });
        var phone = session.Join("p", T0);
        session.OpenScene(phone, f.Hall.Id.ToString(), T0);

        var view = session.View(phone, T0);
        var wrap = view.Scene!.Blocks.Single(b => b.Id == "wrap");

        Assert.Equal(Photo.ToString(), (string?)wrap.Children["default"][0].Content["image"]!["mediaId"]);
        Assert.Null(wrap.Children["default"][1].Content["image"]); // no photo for "other"
        Assert.Equal(Photo.ToString(), (string?)view.Inventory.Single().Icon!["mediaId"]);
    }

    [Fact]
    public void A_running_game_keeps_the_photo_it_started_with()
    {
        var f = WithSlotBlock();
        var hunt = HuntOn(f.Blueprint);
        hunt.SetSlotPhoto(f.Blueprint, "screwdriver", Photo, T0);
        var session = Session.Start(hunt.Id, f.Blueprint, "ABC234", T0, hunt.SlotPhotos);
        var phone = session.Join("p", T0);
        session.OpenScene(phone, f.Hall.Id.ToString(), T0);

        hunt.SetSlotPhoto(f.Blueprint, "screwdriver", OtherPhoto, T0.AddMinutes(1)); // the parent swaps it afterwards

        Assert.Equal(Photo.ToString(), (string?)session.View(phone, T0).Scene!.Blocks.Single().Content["image"]!["mediaId"]);
        Assert.Contains(Photo.ToString(), session.SnapshotJson); // so the sweep keeps it while the game runs
        Assert.DoesNotContain(OtherPhoto.ToString(), session.SnapshotJson);
    }

    [Fact]
    public void The_plan_itself_is_not_changed_by_a_game_taking_a_photo()
    {
        var f = WithSlotBlock();
        var before = f.Hall.BlocksJson;

        Session.Start(Guid.NewGuid(), f.Blueprint, "ABC234", T0, new Dictionary<string, Guid> { ["screwdriver"] = Photo });

        Assert.Equal(before, f.Hall.BlocksJson);
        Assert.DoesNotContain(Photo.ToString(), f.Hall.BlocksJson); // a Blueprint never holds a private photo
    }
}
