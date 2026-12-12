# WheeHunts

Treasure hunts for parents: real-world activity plus small online puzzles. Read `docs/design.md` for the vision,
the domain model and the phase plan, and `README.md` for the layout, endpoints and commands.

## Working here

- **Edit files with the Edit and Write tools, not shell heredocs, `sed` or Python one-liners.** Use Bash for
  building, running tests and `dotnet ef`. Shell edits bypass the read-before-write check and can fail silently.
- **Keep output small.** Prefer Grep or a Read with offset/limit over dumping files. Test runs print a lot of EF
  logging on failure, so filter them: `... 2>&1 | grep -E "^failed |Assert|Expected|Actual|total:|failed:|succeeded:"`.
- **Ask before adding Nuget packages** Explain why it is needed and why the one you chose is the best option.
- **Remind me to stop the c# debugger before trying to build or run tests**
- **Do not commit.**
- **`docs/design.md` records decisions.** If the code would depart from it, say so and ask before building, and
  update the doc when a decision changes. Do not silently pick a different default.

## Commands

```
dotnet build                                      # must stay at 0 warnings
dotnet test --project tests/WheeHunts.Domain.Tests    # rules engine, puzzles, hunts, sessions (no Docker)
dotnet test --project tests/Access.Domain.Tests       # accounts (no Docker)
dotnet test --project tests/Media.Domain.Tests        # image assets and URL signing (no Docker)
dotnet test --project tests/WheeHunts.Api.Tests       # real PostgreSQL via Testcontainers (needs Docker)
dotnet ef migrations add <Name> --project src/WheeHunts.Infrastructure --context WheeHuntsDbContext
dotnet ef migrations add <Name> --project src/Access.Infrastructure --context AccessContext
dotnet ef migrations add <Name> --project src/Media.Infrastructure --context MediaContext
```

Run `dotnet ef` against the Infrastructure project itself, not the API project.

## Architecture rules

- **Bounded contexts connected in one host.** WheeHunts (`WheeHunts.*`), Access (`Access.*`, accounts and sign-in), and Media (`Media.*`, storage for images and audio files).
  Access and Media depends on nothing from WheeHunts. The only things they share are the signed-in user's
  GUID as the name-identifier claim and, for Media, an asset GUID that other contexts store instead of a URL.
  `WheeHunts.Api` is the host and owns `Program.cs`. To add a context, read `docs/bounded_context.md`.
- **The domain is pure.** No EF or ASP.NET in `*.Domain`. A rejected action must leave the aggregate
  untouched (validate before mutating).
- **Rules and puzzles run on the server.** Answers and rules never reach a phone. The player view contains only
  what a puzzle type chooses to show.
- **Errors are codes, not strings.** The domain throws `DomainException` (or `AccessException`, `MediaException`,
  `RuleParseException`) with a stable code and parameters. The host turns them into localised problem responses.
- **Hunt first.** The author edits a **Hunt**; a **Blueprint** is a reusable fragment (some scenes with the items, roles
  and rules they need) that is *lifted* from a hunt or built alone, and *copied* into hunts (ids remapped, no link back).
  Both are a `Plan` (`WheeHunts.Domain/Blueprints/Plan.cs`), stored in one `plans` table (TPH, discriminator `Kind`), so
  every content mutation lives on `Plan` and works for both. `Hunt` adds entry points (scene cards), `StartToken` and
  `MaxActiveSessions`; `Blueprint` adds optional entry/exit scene hints. Lift and add are in `PlanFragments` and
  `Plan.AddFragment`. There are no slots: an empty image is a `MediaReference` of kind `none`.
- **There are no recipes, only public blueprints.** Any author publishes their own blueprint (`PUT /api/blueprints/{id}/visibility`,
  `Blueprint.SetPublic`). Everyone may list (`BlueprintEndpoints.List`, filtered by `scope` and `language`), read (`LoadReadable`),
  add and merge a public blueprint; everything that changes a plan loads it with `PlanEndpoints.Load`, which is the owner's alone.
  Optional details (`BlueprintDetails`: age, prep minutes, reusable, yields, materials and tools) are real columns on `plans` plus
  the `blueprint_materials` table, so lists can filter on them; material ids are checked against the catalogue
  (`catalogue/materials`, still files) when details are saved. `db/recipe-blueprints.sql` loads the first recipes as public rows.
- **Merge** (`Plan.MergeIntoScene`, `POST .../scenes/{sceneId}/merge`) appends one scene of a readable blueprint to the end of a
  scene's block and setup-block lists and brings the items, roles and rules it needs (ids remapped as in `AddFragment`); rules that
  reach outside the scene are left out and reported. **Handouts** are setup blocks in the `handout` section: printed in the sheets
  for the children, never in the setup, run book or reset documents, never in the player view.
- **Completeness is a validator, not a parser error.** Parsers accept an unfilled field and each block type reports its
  `Missing(config)`. `PlanValidator` runs the logic checks for both kinds, and the `hunt.*` to-do checks (empty image, no role
  picker) for hunts only; a blueprint is never checked for completeness. `play.start.incomplete` refuses the "new session"
  code while a hunt has `hunt.*` issues; the author's own test run (`POST /api/hunts/{id}/sessions`) is not gated.
- **Entry.** Two QR codes per hunt: *new session* (`POST /api/play/start`, the hunt's `StartToken`, capped by
  `MaxActiveSessions`, rate limited like join) and *join* (a running session's code). `POST /api/play/start/match` (device
  token needed, answers only yes or no) tells the player whether a start code is for the hunt the phone is already playing, so
  it offers "continue" only then. Both land the phone in the start scene
  (`Session.Arrive`). Idle sessions end by themselves (`IdleSessionSweeper`, `Play:IdleHours`, default 12).
- **Images are referenced by asset id, never by URL. A Blueprint may only use public ones; a Hunt may also use its
  author's own private ones.** Blocks (`image`, `hint-card`, the `image` setup block) and item icons take a `MediaReference`
  (`WheeHunts.Domain/Puzzles/MediaReference.cs`): a public asset (`mediaId`), an external `url`, a sprite cell, or empty
  (`none`). The check is kind-aware (`WheeHunts.Api/Attachments/BlueprintMedia.cs`): another author's private image and a
  missing one give the same `blueprint.media.unavailable`, so ids cannot be probed. Lifting strips private images (they become
  empty). The property name `mediaId` is reserved for references to an upload, because the sweep query looks for it. Private
  images reach phones only as signed, short-lived addresses, which the API layer adds to the player view; the domain never
  knows about Media. Media keeps no reference count: its sweep asks the host what is still used. **Anything new that stores
  an image id must be added to the query in `WheeHuntsMediaReferences`**, or its images are deleted after 24 hours.
- **Hunt and blueprint content endpoints are one mapping** (`WheeHunts.Api/Endpoints/PlanEndpoints.cs`), mounted under
  `/api/hunts/{id}` and `/api/blueprints/{id}`. Add new content endpoints there, not twice. Someone else's plan, or one of the
  other kind, is a 404.

## Localisation

Danish (`da`) is the default, English (`en`) the second language. Every new error code needs a message in
**both** `locales/da.json` and `locales/en.json` (same keys, same `{placeholders}`) **and** an entry in the code
list in `tests/WheeHunts.Api.Tests/LocalizationTests.cs`. The tests fail otherwise.

Validation issue codes (`hunt.field.missing`, `scene.unreachable`, ...) are not errors: they are not in the locale files,
the editor words them. Only codes thrown as exceptions need messages.

Danish terms: Blueprint = **plan**, Hunt = **jagt**, Character = **rolle**, Scene = **scene**.

## Database and migrations

- Review every generated migration. Check that new non-null `jsonb` columns get valid defaults (`"[]"` or `"{}"`,
  never `""`), and that tightening a column to NOT NULL cannot fail on existing rows.
- Migrations that change data are tested against a database seeded in the old shape (`MigrationTests`). The WheeHunts
  migration set was reset to a single `Initial` for the hunt-first change (nothing was released, no data converted), so
  `MigrationTests` only checks a fresh build against the model. Add an old-shape case with the first migration that has to
  keep real data.
- Declare owning foreign keys as required (`builder.Property<Guid>("...")`), or removing a child from a collection
  only nulls the key and leaves an orphan row.
- Ids are generated in the domain (`Guid.CreateVersion7()`), with `ValueGeneratedNever()` in the mapping.
- Each context keeps its own schema and migration history; Access lives in the `access` schema, Media in `media`.

## Security and privacy

- Players are anonymous: no personal data about children, ever. Device tokens are random and only their hash is stored.
- Author accounts hold an email address (never shown to others), a display name and a password hash.
- No credentials in the repo. Connection strings and the Media signing key (`Media:SigningKeys:0`) come from
  user-secrets or environment variables.
- Uploaded images are re-encoded and lose all metadata (phone photos carry GPS). Never serve an upload as it came in,
  and never accept SVG (it can carry script).
- There is no test backdoor in the product. API tests register real authors (`ApiFactory.CreateAuthorClientAsync`).

## Tests

Tests are heavy on purpose. The rules engine has shared JSON test vectors in `tests/vectors/rules/` (documented
there) that a future TypeScript fake engine must also pass, so keep them valid. New behaviour needs tests for the
failure paths and the security boundaries (who may see or change what), not only the happy path.
