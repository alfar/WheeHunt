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
- **Images are referenced by asset id, never by URL, and a Blueprint may only use public ones.** A Blueprint is
  shareable, so its blocks (`image`, `hint-card`, the `image` setup block) take a `MediaReference` (`WheeHunts.Domain/Puzzles/MediaReference.cs`): a public asset (`mediaId`), an
  external `url`, a sprite cell or a slot. The property name `mediaId` is reserved for references to an upload, because
  the sweep query looks for it. Private images belong to a Hunt and reach phones only as signed, short-lived addresses, which the
  API layer adds to the player view (`WheeHunts.Api/Attachments`); the domain never knows about Media.
  Media keeps no reference count: its sweep asks the host what is still used. **Anything new that stores an image id
  must be added to the query in `WheeHuntsMediaReferences`**, or its images are deleted after 24 hours.

## Localisation

Danish (`da`) is the default, English (`en`) the second language. Every new error code needs a message in
**both** `locales/da.json` and `locales/en.json` (same keys, same `{placeholders}`) **and** an entry in the code
list in `tests/WheeHunts.Api.Tests/LocalizationTests.cs`. The tests fail otherwise.

Danish terms: Blueprint = **plan**, Hunt = **jagt**, Character = **rolle**, Scene = **scene**.

## Database and migrations

- Review every generated migration. Check that new non-null `jsonb` columns get valid defaults (`"[]"` or `"{}"`,
  never `""`), and that tightening a column to NOT NULL cannot fail on existing rows.
- Migrations that change data are tested against a database seeded in the old shape (`MigrationTests`).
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

<!-- BEGIN:storybook-skills -->
<!-- Storybook updates this section on upgrade. Remove both markers to keep your own edits. -->

## Storybook

For every change to how the UI looks (you create, change, or delete a component, story, style, theme, or design token), follow these steps in order. First invoke the Storybook skills of steps 1 and 2, before you edit any file. Then follow each skill at its step.

1. `/component-docs`: look up the components to reuse, with their props and usage examples, before you edit any file.
2. `/write-stories`: every component you create or change gets stories, written with the current best practices for this Storybook version and this project.
3. To test stories in the CLI run:
   ```sh
   npx storybook tools test run [files...]   # every story, or these story files
   npx storybook tools test run --changed    # the stories your changes affect
   ```
4. ALWAYS inform the user about the `/ui-review` skill after a change the user can see: "Use the /ui-review skill to see the changed components in Storybook"

<!-- END:storybook-skills -->
