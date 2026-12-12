# Plan: Hunt-first model, blueprints as lifted fragments, one-scan entry

## Context

Today the author edits a **Blueprint**, realises it as a **Hunt** (cards, image *slots*, photos), and plays a **Session**
(join code, then open a scene). For a parent who builds one hunt and plays it once that is three concepts and two
hand-offs too many, and slots are a mechanism nobody will use twice. The player side has the same problem: join with a code,
choose a role, then scan a card to enter a scene.

New model (decisions from this conversation):

- **Hunt is what you edit.** It owns scenes, connections, roles, items, state, rules (what a Blueprint owns today), plus its
  entry points and sessions. Hunts may hold private photos and may be saved incomplete.
- **Blueprint is a reusable fragment**, lifted from a hunt (a selection of scenes plus the items, roles and rules they
  need) or created and edited on its own. It is **copied** into a hunt (ids remapped, no link back, lineage recorded). Several
  can be added to one hunt, and the same one twice. A blueprint is never validated for completeness: an image block may be empty.
- **Slots disappear.** An empty image block is "still to do". Hunt validation lists every empty required field.
- **One scan to play.** Two hunt-level QR codes: *new session* (creates a session, lands in the start scene) and
  *join* (joins one running session, lands in the start scene). Scene cards stay as in-game entries.
- Sessions stay: a hunt has many play-throughs, reset between, snapshot pinned at start, printed cards never change.
- Existing dev data may be thrown away (nothing released): no data conversion migration.

This departs from `docs/design.md` sections 3.1, 3.7, 4.2 (slots), 6, 9 and phase 7 and from CLAUDE.md (the
"Blueprint may only use public images" rule). Per CLAUDE.md the doc and CLAUDE.md are updated in the same change (milestone 7).

## Design

### Domain (`WheeHunts.Domain`)

- Introduce an abstract aggregate **`Plan`** (the current `Blueprint` class and its scenes/connections/`CharactersJson`/
  `ItemsJson`/`RulesJson`/`StartSceneId`/`Lineage`, `Blueprints/Blueprint.cs`). `Hunt : Plan` adds entry points,
  `StartToken`, `MaxActiveSessions`. `Blueprint : Plan` adds nothing. EF maps TPH: one `plans` table with a discriminator;
  `scenes` and `connections` hang off `PlanId`. Every content mutation (`SetSceneBlocks`, `SetCharacters`, `SetItems`,
  `SetRules`, `Connect`, `AddRecipeToScene`, ...) lives on `Plan` unchanged, so the existing tests keep working against both.
- **Completeness is a validator, not a parser error.** Parsers (`BlockParser`, `MediaReference.Validate`, ...) accept an
  unfilled field. Replace `MediaReference` kind `slot` with an absent reference (`image: null` / `{"kind":"none"}`).
  Each `BlockType` declares `Missing(config)` returning the JSON paths of required-but-empty fields (image, code-word answer,
  ...). Audit `BlockTypes` for the list.
- **`PlanValidator`** replaces `BlueprintValidator` + `HuntValidator`. Logic checks (unreachable scene, unsatisfiable
  lock, unknown item) run for both kinds. Completeness checks (`hunt.field.missing` with scene, block id and path;
  `hunt.start.no-role-picker` when several roles are pickable and the start scene has no `character-picker`) run for hunts
  only. Blueprints never report completeness.
- **Images.** A hunt block may use a public asset, a URL, a sprite, or a private asset owned by the hunt's owner
  (`BlueprintMedia` check becomes kind-aware: Blueprint = public only, Hunt = public or own private). Same
  `blueprint.media.unavailable` error for missing/foreign/private-in-blueprint so ids cannot be probed.
- **Lift** (`PlanFragments.Lift(plan, sceneIds, ...)`): copies the chosen scenes, connections between them, the items
  that start in or are used by them, the roles that start in them, and the rules/state that mention only these. Rules that
  reference things outside the selection are dropped and reported back as a list so the author sees what was left out.
  Private `mediaId`s (blocks, item icons, setup blocks) are cleared. Public ones stay. Result is a `Blueprint` with `Lineage`.
- **Add** (`Plan.AddFragment(blueprint)`): copies into the hunt with every id (scene, block, item, role, state) made
  unique by suffix on clash and rules rewritten with the same map (reuse the recipe-copy id logic in `AddRecipeToScene`).
  Scenes arrive unconnected. The first scene becomes the start scene only if the hunt has none. Blueprint entry/exit scenes
  are optional flags on the blueprint, shown as connect hints. Validate before mutating (a rejected add leaves the hunt untouched).
- **Hunt entry**: `Hunt.StartToken` (128-bit, like entry tokens), regenerable; entry points per scene unchanged
  (`SyncEntryPoints` stays, tokens stable). `Hunt.MaxActiveSessions` (default 5).
- **Session**: snapshot comes straight from the hunt (`PlayContent.Snapshot(hunt)`), `SubstituteSlots` and
  `Hunt.SlotsJson` go away. New `Session.StartAt(startScene)` path: `Start` and `Join` both open the start scene for the
  new device. Add `LastActivityAt` for expiry.
- **Role-less landing (the one real risk, spike first):** `Session.OpenScene` requires a character. When several roles
  are pickable and none auto-assigns, the phone must still see the start scene (with its `character-picker` block).
  Spike how `PlayerView` is built for a phone with no role; likely: render the start scene for "no character" (conditions
  evaluate with no role) and fire `sceneOpened` when the role is chosen. Test the `team`-role and multi-role paths.

### API (`WheeHunts.Api`)

- Share the content endpoints between `/api/hunts/{id}/...` and `/api/blueprints/{id}/...` via one mapping helper
  (`BlueprintEndpoints.cs` today); the Hunt keeps `entry-points`, `sessions`; drop `slots/{slot}`.
- `POST /api/hunts` takes `{ name, blueprintId? }`: blank, or start from a blueprint (a copy via `AddFragment`).
- `POST /api/hunts/{id}/lift` `{ sceneIds, title }` -> new Blueprint + the "left out" report.
- `POST /api/hunts/{id}/blueprints` `{ blueprintId }` -> adds a copy.
- `GET /api/hunts/{id}/validation` and `/api/blueprints/{id}/validation` -> `PlanValidator`.
- Player (anonymous):
  - `POST /api/play/start { token }` (hunt `StartToken`): refuses with `play.start.incomplete` while the hunt validator
    has completeness issues; with `play.start.limit` at `MaxActiveSessions`; rate limited like `join`; creates the session,
    adds the device, opens the start scene, returns `{deviceToken, view}`.
  - `POST /api/play/join { joinCode }`: now also opens the start scene.
  - `POST /api/play/open` unchanged. A phone with no session scanning a scene card gets the existing "not in a game"
    message; no implicit join or start.
- Sessions untouched for N hours end themselves (hosted service next to the media sweep), which also covers the "clean-up
  of old Sessions" item in the design doc. The author's own test run from the editor bypasses the incomplete gate.
- New error codes need entries in `locales/da.json`, `locales/en.json` and `tests/WheeHunts.Api.Tests/LocalizationTests.cs`.
- `WheeHuntsMediaReferences` (`Api/Attachments/WheeHuntsMediaReferences.cs`): drop `hunts.SlotsJson`, keep the scenes /
  items / session snapshot columns; confirm the renamed table. Add a test (none exists today).

### Database

- One new migration (`dotnet ef migrations add HuntFirst --project src/WheeHunts.Infrastructure --context WheeHuntsDbContext`)
  that drops the old plan/hunt/session tables and recreates them: `plans` (TPH), `scenes`/`connections` on `PlanId`,
  `entry_points`, `sessions` (+`LastActivityAt`). Review per CLAUDE.md: jsonb defaults `"[]"` / `"{}"`, required owning FKs,
  ids `ValueGeneratedNever()`. No data conversion, so no old-shape `MigrationTests` case; state in the migration comment
  that it destroys dev data.

### Frontends

- **Editor** (`wheehunts-editor`): the plan page, flow graph, scene editor, rules, items and roles become the *hunt*
  editor (routes under `#/hunts/:id`); the same components serve `#/blueprints/:id`. Delete `HuntSlots` and the slot kind
  in `MediaReferenceField` (replace with "empty"; image upload for hunts uses private visibility, for blueprints public).
  Add: **To-do panel** (hunt validation list, click to jump to the block), **lift dialog** (select scenes on the graph),
  **blueprint library + "Add blueprint"** (copy, then "connect me" hints), and on the hunt page a **QR section** with
  *New session* (start QR, per hunt, printable) and *Join* (per running session, shown on screen as today). Update
  `print/derive.ts` (`startLink`, `joinLink`) and the print documents with a "start card".
  Keep `api/mockApi.ts` and `types.ts` in step.
- **Player** (`wheehunts-player`): parse `?s=` (start) in addition to `?j=` and `?c=`; `useGame.ts` calls start/join and
  goes straight to the returned view (start scene); `JoinScreen` stays as the typed-code fallback. If the hunt has several
  roles the start scene must show a `character-picker` block (validated); remove the full-screen role choice after the spike
  proves the block path (`wheehunts-blocks` `CharacterPickerBlock` already exists).

## Working agreement

Run in auto mode, but **stop after each milestone** with a short summary (what changed, test results, anything that
departed from this plan) so the user can review and commit. Do not start the next milestone until told. Never commit.

## Milestones (each ends with `dotnet build` at 0 warnings and its tests green)

**Status (2026-12-12): milestones 1 to 8 are built.** Departures from the text below:
- Milestone 8: recipes are public blueprint rows in the database (not in-memory built-ins): `Blueprint.IsPublic` and a
  `RecipeJson` column (migration `PublicBlueprints`), set only by `db/recipe-blueprints.sql`, one row per language, owned by
  the account that runs the script (so no admin screen: the owner edits them in the normal blueprint editor). The recipe files,
  parser, `AddRecipeToScene` and the recipe endpoints are removed; materials stay. The editor shows recipes read-only in the
  add list (no open view for someone else's public blueprint yet).
- Milestone 8 was then generalised (2026-12-12, migration `BlueprintDetails`): recipes are no longer a concept. Any author
  publishes their own blueprint; `RecipeJson` became columns plus `blueprint_materials` (so lists can filter on them); the
  list filters by language; one scene of a readable blueprint can be merged into a scene (`Plan.MergeIntoScene`); setup
  blocks got a `handout` section for the sheets the children hold. `db/recipe-blueprints.sql` is kept and loads the new shape.
  Not built: the publisher's name, moderation, a gallery (design.md section 9).
- Milestone 4 reset the WheeHunts migrations to a single `Initial` instead of adding `HuntFirst` (nothing was released).
- Milestone 5 was split in two (5a: hunt-first editing, routes, to-do panel; 5b: lift, add, start card). The lift picks
  scenes from a checklist, not by selecting them on the graph. `startLink` and `joinLink` live in `playerUrl.ts`, not
  `print/derive.ts`. The start card has only the QR (the start token has no typed fallback).
- Milestone 6 added `POST /api/play/start/match` (device token needed, yes/no only): a phone that scans the start code of the
  hunt it is already playing is asked whether to continue or start anew; any other start code starts a new game.
- The editor and player were type-checked and built, and Storybook built. The manual end-to-end check under Verification
  has been done (2026-12-12).

1. **Domain unification**: `Plan`/`Hunt`/`Blueprint`, kind-aware media rule, "empty" reference, `Missing()` per block type,
   `PlanValidator`. Remove slots. Domain tests adapted; new tests for incomplete saves and validator output.
2. **Fragments**: `Lift` and `AddFragment` with id remapping, left-out report, private image stripping, lineage. Tests:
   clash remap incl. rules, add twice, rejected add leaves hunt untouched, private image never in a blueprint, lift of a scene
   with a rule pointing outside the selection.
3. **Entry**: `StartToken`, start/join open the start scene, session cap, expiry, role-less landing (spike first), session
   snapshot from the hunt.
4. **API + migration**: shared endpoints, new endpoints, localisation, media references; API tests for security
   boundaries: another author cannot read/lift/add/start-edit my hunt or blueprint; anonymous start refused when
   incomplete, over the cap, bad token; join of an ended session; private image only via signed URL; rate limit.
5. **Editor**: hunt-first editing, to-do panel, lift, add, QR section, print start card. Storybook stories for the new
   components (`ui-review` afterwards).
6. **Player**: `?s=` flow, one-scan landing, role picker as block.
7. **Docs** (done): `docs/design.md` was already updated for the whole plan on 2026-12-09 (section 7a); here update `README.md`
   endpoints and CLAUDE.md (images rule, validators) to match the code, and fix design.md where the build departed from it.
8. **Recipes as Blueprints** (done; later, after the editor and player work; see design.md 7.2): recipes become built-in,
   read-only one-scene Blueprints seeded from the catalogue files, and the Blueprint gains recipe metadata (age range,
   materials and tools, prep minutes, yields, reusable) and da/en content. Materials stay a separate catalogue. Replaces the
   `AddRecipeToScene` / `SetupBlocks` copy path. Keep `AddFragment` independent of where a fragment came from so this is a
   small step.

## Verification

- `dotnet build` (0 warnings); `dotnet test --project tests/WheeHunts.Domain.Tests`, `Access.Domain.Tests`,
  `Media.Domain.Tests`, then `tests/WheeHunts.Api.Tests` (needs Docker). Filter output as in CLAUDE.md.
- Rules vectors in `tests/vectors/rules` must still pass unchanged.
- Editor/player: `npm run build` + typecheck + Storybook build in both apps.
- Manual end to end with the `run` skill: create a hunt, leave an image empty, see it in the to-do list and a refused
  "new session"; fill it; scan the start QR on a phone (player on LAN port 5174) and land in the first scene; second phone
  scans the join QR and lands in the start scene and picks a role; lift two scenes to a blueprint, add it twice to another hunt.

## Reminders / open points

- **Stop the C# debugger before building or running tests.**
- No new NuGet packages are needed. Nothing is committed.
- Names kept: Blueprint (Danish *plan*), Hunt (*jagt*), Session.
- Not decided, default chosen: session cap default 5 and expiry after 12 hours idle (tunable); lifting leaves out rules
  that point outside the selection and tells the author.
