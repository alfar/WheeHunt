# Midway plan: a solid foundation app (no templates, discovery or sharing)

## Context
Phases 1-5 are done, and phases 6 and 7 are done as first slices. The backend has the blueprint model, a rules engine, sessions and media. The editor only edits scene text blocks. The player renders blocks, but the game screen has fixed chrome. This plan lists what is missing for a hunt to be authored and played end to end, and the order to build it in.

## Vocabulary: blocks, not puzzles
Agreed. Everything in a scene is a block, and some block types are interactive (puzzles).
- Rename `PuzzleTypes`/`IPuzzleType` to `BlockTypes`/`IBlockType`. Keep "puzzle" only as a word for `Interactive == true` blocks.
- Update docs/design.md and README to match, as the first step of M1.

## Decisions recorded
1. **Image slots are in scope.** They are already designed in design.md section 4.2 (phase 6b). A Blueprint image block carries a `slot` id instead of a `mediaId`. The Hunt holds a private asset per slot (photos of the kids' house). The Session snapshot swaps the slot for the `mediaId` at start. Only text/place/Secret slots, declared slots with labels, and Template composition are deferred.
2. **Status displays are ordinary display blocks** (`current-character`, `character-picker`, `inventory`, `room-items`). Where = position and container. When = `visibleWhen`. The fixed chrome in the player `GameScreen` goes away. **New scenes start empty**, and a default template comes later with Templates.
3. **A locked connection carries an optional rule condition**, in the existing rules condition language. `Session.OpenScene` enforces it, and `RulesEngine.Inspect` explains why it is locked.
4. **Containers use first-class nesting (confirmed).** `ContentBlock` gets `Children` grouped by named area (wrapper has `default`; two-column has `left` and `right`). design.md section 3.7 is updated.
5. **Items are defined on the Blueprint** with id, name, description and icon (see M3).
6. **Storybook:** no skill flow. Write stories only for components where they make sense.
7. **`MediaReference` is one value type for every image reference.** It replaces the separate `mediaId`, `url` and `slot` fields on blocks and item icons. It is a tagged value with a `kind`:
   - `asset`: a Media asset id. A Blueprint may only use public ones (existing rule). A Hunt-owned private asset only arrives through a slot.
   - `url`: an external address (existing behaviour).
   - `sprite`: a cell in a sprite sheet. It holds a sheet (an `asset` reference) plus a grid (`columns`, `rows`) and a cell `index`, or an explicit `x,y,w,h` rectangle. The player draws it with CSS, so one sheet serves many icons.
   - `slot`: a slot id the Hunt fills with a private photo (for example "upload a picture of the actual screwdriver"). Valid anywhere a `MediaReference` is, so an item icon, an image block and a hint card can all share one slot id. A slot with no photo shows nothing (the existing 4.2 behaviour).
   - Leaves room for more kinds later (for example `emoji` or a built-in icon name) without changing the callers.
   The domain stays pure: it only stores and validates the value (ids, ranges, `kind`). The API layer resolves it for the player (asset to a signed address, sprite to sheet address plus rectangle, slot already substituted at Session start). `WheeHuntsMediaReferences` and the Hunt validator work from one method that lists the asset ids and slot ids inside a `MediaReference`, so a new place that stores one cannot be forgotten. This departs from design.md 4.2 (a `slot` field on the block), so the doc is updated.

## Secrets (explanation, and what stays parked)
A Secret is a value that players bring from the physical world to the system, such as a padlock code, a code word from a puzzle, or a scanned QR. It is not only a password for a connection. It is the thing that lets the system learn something about the real world, because the system cannot see the padlock (design.md section 3.4). Its value is set per Hunt, so a parent can randomise it. A physical scene's outgoing connection is guarded by the Secret it produces. The unlock condition in decision 3 covers "enter the code to pass" through the existing `code-word` block plus a state flag. What stays parked is the Hunt-level value of a Secret and the shared definition that updates both the manuals and the answer (phase 6b).

## Working agreement
- Run in auto mode, one milestone at a time. **Stop at the end of each milestone** with a short summary (what changed, tests run, open points) so the user can commit. Never commit.
- Before each build or test run, remind the user to stop the C# debugger.
- To continue in a new chat: read this file, then start the next unchecked milestone. Tick milestones here when done.

Progress: [x] M1 (backend tests pass; `tsc -b` clean in both apps; oxlint has no errors; story tests not reported yet)  [x] M2 (all four .NET test projects pass, build has 0 warnings; `tsc -b` clean in both apps; story tests pass through `npx vitest run --project storybook`, since `storybook tools test run` could not start its runner)  [x] M3 (Domain 487, Api 192 tests pass, build 0 warnings; `tsc -b` clean in both apps; editor 28 and player 46 story tests pass via vitest)  [x] M4 (Domain 593, Api 226 tests pass, build 0 warnings; `tsc -b` clean in the editor; editor 75 story tests pass via vitest; player app unchanged and not rerun)  [ ] M5  [ ] M6

M1 notes: the existing `mediaId`/`url` block shapes were replaced, not migrated (nothing is released). The editor's block forms are generated from a field list per type (`WheeHunts.UI/wheehunts-editor/src/features/blocks/blockTypes.ts`); a type can get its own editor component later. The `slot` kind of `MediaReference` is accepted and renders as "no image" until M4 adds the Hunt side.

M2 notes: no new error codes (the nesting errors reuse `rules.invalid-value`, `rules.not-allowed` and `rules.duplicate-id` with the path, e.g. `$[0].children.left[1].id`), so no locale changes. The media sweep needed no change: it matches `"mediaId"` anywhere in the stored JSON, and a test now pins that for nested images. `box` has a `style` (plain, card, machine) instead of one fixed look. Added `divider`; `spacer` was left out. Editor: a block's "Move to" menu moves it into or out of any container area that fits (`features/blocks/blockTree.ts`). Player: `BlockRenderer` builds the children and hands them to the container as `areas`, and `attemptChild` routes a nested puzzle's attempt.

M3 notes: migration `BlueprintItems` adds `ItemsJson` (default `[]`) and is covered by `MigrationTests`. No new error codes. Item ids allow letters of any language (rules use "nøgle"), unlike the ASCII-only block ids. The view still carries `inventory` and `sceneItems` next to the blocks (tests and the sweep rely on them); both get names and icons, and their icons are resolved like block images. `ItemsJson` is in the sweep query of `WheeHuntsMediaReferences`. The full-screen role choice before a phone has a role stays in `GameScreen` (it is flow, not chrome), and so does the journal (M5). The editor edits a role's name, id and attributes. Attributes are a growable key/value list (`AttributesField`), each row typed as text, number or yes/no because rules compare typed values; an object or list value is kept as it is and shown read-only. A row that is not valid yet (empty or repeated name, a number that is not one) stays on screen with a message and is left out of what is saved. **Added after trying it:** items have a `start` list (floor of a scene, or a role's inventory) edited per item in the plan page; role swapping is limited to roles in the same scene (`play.character.elsewhere`, with Danish and English messages) and the picker lists only those. Roles can start in a scene (`startScene`, chosen per role in the plan page); such roles cannot be picked at the start, and when none can be picked a phone plays the default role "team" until it swaps in play. The default role can carry items; swapping out of it puts everything it carried on the floor of its scene. See design 3.7. **Not done:** "the validator warns about an unknown item id": no Blueprint validator exists yet, so it moves into the M4 validator (design 3.6).

M4 notes: migration `LockedConnectionsAndHuntPhotos` adds `connections.UnlockWhenJson` (jsonb, null) and `hunts.SlotsJson` (jsonb, default `{}`), tested in `MigrationTests`; photos are stored as `{"slot":{"mediaId":"..."}}` so the existing sweep regex finds them, and `SlotsJson` is in the sweep query. Locks work as in design 3.7 (a scene is gated by an enforced connection pointing at it; `unlockWhen` needs `enforced`; the snapshot carries the connections). New error codes: `connection.unlock.not-enforced`, `play.scene.not-reachable`, `play.scene.locked`, `hunt.slot.unknown`, `hunt.slot.photo-unavailable` (both locales and `LocalizationTests`). The Blueprint validator also does the unknown-item-id warning left over from M3. The graph is the main view for scenes (changed after trying M4): scenes are added from the graph with a "New scene" button that opens a dialog (name, optional description; the reusable `Dialog` is the browser's modal `<dialog>`), and a selected scene has a panel to edit its title, kind, place and note, make it the start, delete it (with its connections), add "a scene after this one" (new scene plus connection in one step) or open its content page; the old scene list became one drawer beside the graph that opens and closes, closed by default, holding an outline of the whole plan as a tree (one drawer with groups rather than one per type: roles and items belong to scenes, which only a single tree can show). The groups are Scenes, Roles, Items and Connections, each foldable; under a scene hang the connections leaving it, the roles that start in it (with the items they carry) and the items on its floor, as references to the same roles and items the groups list. Everything chosen in the outline (or in the picture) opens in the panel under the graph and is edited there: scenes and connections as before, and now roles and items too (`RolePanel`, `ItemPanel`, built on `RoleFields` and `ItemFields`). Each group has a "+" for a new one, and the Roles and Items sections lower on the page are gone, as is the connections list under the graph (the outline lists them). In the Roles group every role lists the items it carries, also when it starts in no scene. Roles and items save themselves (`useDefinitions`, held by the plan page so the graph, outline and panels share one copy); a role's new id is carried into the items that start with it, deleting a role removes the places items had with it, and deleting a scene unplaces the roles and items that started there. An id only changes when you leave its box and never to one that is taken. The blocks of a scene are still edited on the scene page. The graph editor draws the plan with an automatic layout (columns by distance from the start scene, separate groups below), so no scene positions are stored; connections are made with "Connect scenes" and edited in a panel; the unlock condition is a JSON box with three examples for now (the rules editor in M5 can replace it). Hunt page: one photo per slot (the file input opens the camera on a phone), plus the hunt validator's list. **Left for later:** an author-facing "why is this locked?" screen (the domain answer, `Session.InspectScene`, exists but no endpoint exposes it), slots used only in setup blocks, an explicit "no photo", and scene positions chosen by hand. The manual check at the end of M4 (a three-scene hunt played in a second browser) was not done; the same path is covered by API tests.

## Milestones (each is shippable and has tests and stories)

**M1: Block foundation**
- Do the rename above.
- Add per-block-type editors with a registry, replacing the hard-coded `text` check in `BlockListEditor.tsx:47`. The default is a form generated from the type's schema, and a type can supply its own editor.
- Cover all existing types: text, image (with the upload UI), hint-card, morse-lamp, code-word, sequence-memory, wire-cut and colour-match.
- Add player renderers for `sequence-memory`, `wire-cut` and `colour-match`.
- Add `Api.setSetupBlocks` (plus mock) and an editor for setup blocks.
- Introduce `MediaReference` (decision 7) in the domain with kinds `asset`, `url` and `sprite`, with its JSON converter, validation and one "list referenced asset ids / slot ids" method. Move `image`, `hint-card` and the `image` setup block to it. Existing blocks store `mediaId`/`url`, so this needs a data migration (tested in `MigrationTests`), or the parser keeps reading the old fields. Decide which when starting.
- Editor: one `MediaReferenceField` component (kind picker, asset upload and pick, URL, sprite cell picker over the sheet) used by every block editor and by item editors. Player: one `MediaImage` component that renders any resolved reference. These are good story candidates.

**M2: Containers and layout**
- Domain: add `Children` to `ContentBlock`. `BlockParser` validates recursively (depth limit, total-block limit including children, unique ids, per-type rules for allowed children). `Session.View`, `visibleWhen`, solved-state keys and `WheeHuntsMediaReferences` recurse. The media query is mandatory, or images inside containers are deleted after 24 hours.
- New block types: `box` (the gray box with an output slit), `columns` (2), and possibly `spacer`/`divider`.
- Editor: nested block list with areas, moving blocks into and out of an area, and reordering.
- Player: recursive `BlockRenderer`.
- Tests: depth and limits, a rejected parse leaves the aggregate untouched, media references found in children, hidden parents hide their children.

**M3: Items, characters and status blocks**
- Item definitions on the Blueprint: `ItemDefinition(Id, Name, Description, Icon)`, max count like characters, set with a `PUT /items` endpoint like `/characters`. Inventory and room items show name and icon in the player view. Rules keep referring to items by id, and the validator warns about an unknown id. `Icon` is a `MediaReference` (decision 7): a public asset, a sprite cell, or a slot so the parent can photograph the real object.
- Add the four display block types. Their `View` reads from the session snapshot.
- Remove the fixed chrome from `GameScreen.tsx`.
- Add editors for characters (the `PUT /characters` API exists) and items.
- Update `WheeHuntsMediaReferences` for item icons (through the shared `MediaReference` method).

**M4: Scene graph editor, locked connections and image slots**
- Canvas editor: nodes are scenes, edges are connections, with the start scene, an enforced toggle and an unlock condition. `Api` gets connect, disconnect and set-enforced (plus mock). The endpoints exist.
- Domain: `Connection.UnlockWhen` (nullable jsonb, migration reviewed). `Session.OpenScene` enforces connections (today any phone can open any scene). Expose `Inspect` so the player sees "locked" without the rule.
- Blueprint validator from design section 3.6 (unreachable scene, no start scene, unsatisfiable lock).
- Image slots (the phase 6b slice): enable the `slot` kind of `MediaReference` (blocks, hint cards and item icons; slot ids collected from all of them), a Hunt slot-value endpoint (private asset owned by the Hunt owner), snapshot substitution at Session start, an editor control to choose "slot" instead of an image, a Hunt UI to upload a photo per slot, the Hunt validator for missing photos, and the sweep reference query.
- Tests: a player cannot open a locked scene by id, slot values are accepted only for private assets owned by the Hunt's owner, `MigrationTests` for new columns.

**M5: Rule engine live in the session**
- Rules editor: simple mode (checklist of common patterns) and advanced mode (JSON with errors by path).
- Wire `CodeEnteredEvent` in `Session`. Decide on `TimeEvent` (a scheduler, or drop it for now).
- Show reveals and explanations in the player (`RulesEngine.Handle` already returns them).
- Add C# vectors for new behaviour in `tests/vectors/rules/`.

**M6: Hardening and dogfood**
- Hunt validator, an end-to-end test (author, run, play, finish), and Danish/English strings for all new error codes (`locales/*.json` and `LocalizationTests.cs`).
- Dogfood with a real hunt (design phase 8).

## Order and dependencies
M1, M2, M3 in order (status blocks sit inside containers). M4 is independent of M2 and M3 and can run in parallel, except that the slot editor needs M1's image editor. M5 needs M3 and M4. Then M6.

## Verification
- `dotnet build` stays at 0 warnings. Run the Domain, Access, Media and Api test projects (Api needs Docker). Stop the C# debugger first.
- Stories for the components that make sense, run with the story test runner where it works.
- Manual check after M4 and M5: author a three-scene hunt with a locked connection and an image slot, add a photo on the Hunt, play it as an anonymous player in a second browser, and confirm the locked scene cannot be opened until the condition holds.
