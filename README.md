# WheeHunts

Build treasure hunts that combine real-world locations, physical puzzles and small online puzzles.
See [docs/design.md](docs/design.md) for the vision, the domain model and the development plan.

## Layout

| Path | What |
|---|---|
| `src/WheeHunts.Domain` | Domain model (Blueprint, Scene, Connection) and its rules. No dependencies. `Rules/` holds the rules engine (conditions, effects, interactions, the "why is this locked?" inspector). |
| `tests/vectors` | JSON test vectors shared by the C# engine and, later, the TypeScript fake engine. See `tests/vectors/rules/README.md`. |
| `src/WheeHunts.Infrastructure` | EF Core mapping and migrations for PostgreSQL. |
| `src/WheeHunts.Api` | The ASP.NET Core host. It mounts the bounded contexts and owns `Program.cs`. |
| `src/Access.Domain`, `Access.Infrastructure`, `Access.Api` | The Access bounded context: author accounts and sign-in. `Access.Api` is a library the host mounts with `AddAccess` / `MapAccessEndpoints`. Own schema (`access`) and migrations; depends on nothing from WheeHunts. |
| `src/Media.Domain`, `Media.Infrastructure`, `Media.Api` | The Media bounded context: uploaded images, signed addresses for private ones. Mounted with `AddMedia` / `MapMediaEndpoints`. Own schema (`media`) and migrations; depends on nothing from WheeHunts. See "Media" below. |
| `tests/WheeHunts.Domain.Tests` | xUnit unit tests for the domain. |
| `tests/Media.Domain.Tests` | xUnit unit tests for the Media domain (asset claims, URL signing). |
| `tests/Access.Domain.Tests` | xUnit unit tests for the Access domain (email, password policy, user). |
| `tests/WheeHunts.Api.Tests` | xUnit API tests against a real PostgreSQL in a Testcontainers container (needs Docker). |
| `catalogue` | The material and recipe catalogue (JSON). Copied next to the API and validated at startup; an invalid file stops the host. See "Catalogue" below. |
| `docs` | Design documents. |
| `reference` | Your earlier hunts. Git-ignored: it contains personal data. |

## Running locally

1. Make sure PostgreSQL is running and create an empty database (for example `wheehunts`).
2. Store the connection string in user-secrets. It never goes into a file in the repo:
   ```
   dotnet user-secrets init --project src/WheeHunts.Api
   dotnet user-secrets set "ConnectionStrings:WheeHunts" "Host=localhost;Port=5432;Database=wheehunts;Username=<user>;Password=<password>" --project src/WheeHunts.Api
   ```
3. Run the API: `dotnet run --project src/WheeHunts.Api`. In the Development environment it applies the
   migrations to that database on startup.

### Signing in

Authors are real accounts (see "Access" below). Register and sign in through the API:

```
POST /api/auth/register   { "email": "...", "displayName": "...", "password": "..." }   -> 201, signed in
POST /api/auth/login      { "email": "...", "password": "..." }                         -> 200, or 401
POST /api/auth/logout                                                                   -> 204
GET  /api/auth/me                                                                       -> 200, or 401
```

See `src/WheeHunts.Api/WheeHunts.Api.http` for ready-made requests. Sign-in sets an HTTP-only, SameSite=Lax cookie.

### Making and playing a game

A parent (signed in) authors a plan, turns it into a hunt, and starts a game. Kids' phones need no account.

```
# Author the content (each call replaces the whole document and is validated; errors name the path)
PUT  /api/blueprints/{id}/scenes/{sceneId}/blocks    [ {id, type, config, visibleWhen?, children?}, ... ]   types: text, image, hint-card, morse-lamp (display); code-word, sequence-memory, wire-cut, colour-match (interactive); box, columns, divider (layout; box and columns hold `children` by area, at most 6 levels, 50 blocks in all; a box has areas `default` and `output`); current-character, character-picker, inventory, room-items (status: show the game for the phone, no settings)
PUT  /api/blueprints/{id}/scenes/{sceneId}/setup-blocks   [ {id, section, type, config}, ... ]   for the parent only; section: setup | runbook | reset; types: text, image
POST /api/blueprints/{id}/scenes/{sceneId}/recipes   { recipeId, language? }      copies a catalogue recipe into the scene's setup blocks
PUT  /api/blueprints/{id}/characters                 [ {id, name, attributes?, startScene?}, ... ]
PUT  /api/blueprints/{id}/items                      [ {id, name, description?, icon?, start?}, ... ]   icon is a MediaReference (a public image only)
PUT  /api/blueprints/{id}/rules                      { stateDefaults?, interactions }
POST /api/blueprints/{id}/connections                { fromSceneId, toSceneId, enforced, unlockWhen? }   unlockWhen is a rules condition and needs enforced
PUT  /api/blueprints/{id}/connections/{connectionId} { enforced, unlockWhen? }          replaces both settings; no unlockWhen removes the condition
GET  /api/blueprints/{id}/validation                 { issues: [ {severity, code, subject?, parameters?} ] }   unreachable scenes, locks that can never open, unknown items

# Make a hunt, print its cards, start a game
POST /api/hunts                                      { blueprintId, name? }     -> one card (token) per scene, plus `slots` and `issues`
POST /api/hunts/{id}/entry-points                    brings the cards up to date after the plan changed
PUT  /api/hunts/{id}/slots/{slot}                    { mediaId }  this hunt's photo of a picture slot: a private image of the signed-in owner (DELETE removes it)
POST /api/hunts/{id}/sessions                        -> { id, joinCode }         (GET lists them)
POST /api/sessions/{id}/end

# A kid's phone
POST /api/play/join                                  { joinCode }  -> { deviceToken, view }
GET  /api/play/session                               the view; send If-None-Match to poll cheaply (304)
POST /api/play/open                                  { token }                  scan a card, or type its short code (ABCD-EFGH)
POST /api/play/puzzles/{blockId}/attempt             { input }
POST /api/play/items/take | drop                     { item, count? }
POST /api/play/items/use                             { item, puzzleId | sceneId }
PUT  /api/play/character                             { characterId }
# every call after joining sends:  Authorization: Device <deviceToken>
```

Each card has a `token` (goes into the QR) and a short `code` (printed next to it, for when scanning fails). The code is
unique within a hunt and only works for a phone that has joined a game on that hunt.

### Printables

The editor has print pages at `#/hunts/<id>/print` (opened from the hunt page). They are plain HTML laid out for A4
and printed with the browser's print dialog (100% scale, no headers or footers); there is no server-side PDF. They
are built from the plan and the hunt in the editor, so nothing extra is stored:

| Page | What |
|---|---|
| `print/test` | QR codes in three sizes and a 5 cm ruler: check your printer and phone first |
| `print/cards` | one QR card per scene, with the typed code |
| `print/fragments/<sceneId>` | one scene's QR cut into 4, 6 or 9 pieces, plus a page for you with the assembled code and a piece map |
| `print/companions` | sheets for the children: a cutting manual for every `wire-cut` puzzle, and a Morse chart |
| `print/setup` | setup manual: print, build, place, check |
| `print/runbook` | run book in game order, with answers (parent only) |
| `print/reset` | reset checklist |

See [docs/design.md](docs/design.md) section 3.7 for the decisions behind this. Joining is rate limited per client
address (`Play:JoinPermitsPerMinute`, default 20).

## Catalogue

Physical puzzle ideas, as files in `catalogue/`. Read-only for authors, signed in:

```
GET /api/catalogue/materials          materials and tools, named in the request language
GET /api/catalogue/recipes            recipe summaries (age, prep time, materials, tools, what it yields)
GET /api/catalogue/recipes/{id}       one recipe with its content blocks in the request language
```

- `catalogue/materials/*.json`: each file is an array of `{ id, kind: "material" | "tool", name, tags, affordances, notes? }`.
- `catalogue/recipes/<id>.json`: one recipe per file, named after its id. Its `content` holds setup blocks per language
  (`da` required; every language must have the same block ids, sections and types).
- Text is `{ "da": "...", "en": "..." }`. Danish is the default and the fallback.
- A recipe is **copied** into a scene by the `recipes` endpoint above; the copy is edited like any other content.
- Setup blocks never reach players: they are a separate list from the scene's `blocks`.
- To add a recipe, add the file; `CatalogueTests` validates the shipped catalogue (both languages, all three sections).
  The path can be overridden with the `Catalogue:Path` setting.

## Localisation

Danish (`da`) is the default language, English (`en`) is the second. The domain stays English and raises
errors with a stable code (for example `blueprint.title.too-long`) plus parameters (`max`).

- `locales/da.json` and `locales/en.json` hold one flat `key -> message` map per language, with `{name}`
  placeholders. They are embedded in the API and meant to be imported by the React apps too (with i18next,
  set `keySeparator: false`, since keys contain dots).
- The API picks the language from `Accept-Language`, falls back to Danish, and returns the localised text
  as `detail` on 400 responses. It also returns `code` and `parameters`, so a client with its own strings
  can localise the message itself.
- To add a domain error code: add it to both locale files and to the list in
  `tests/WheeHunts.Api.Tests/LocalizationTests.cs`. Tests fail if the languages have different keys or
  placeholders, or if a code has no message.
- To add a language, add `locales/<code>.json` with the same keys.

## Tests

```
dotnet test --project tests/WheeHunts.Domain.Tests
dotnet test --project tests/Access.Domain.Tests
dotnet test --project tests/Media.Domain.Tests
dotnet test --project tests/WheeHunts.Api.Tests      # needs Docker
```

## Access (accounts and sign-in)

A separate bounded context, so it could later become its own service. The only contract with the rest of
the application is the claim: a signed-in request carries the user's GUID as the name identifier claim.

- Email plus a display name and a password. Passwords are hashed with ASP.NET Core Identity's hasher; the
  only rule is a length of 10 to 128 characters. The email is never shown to other people, the display name is.
- Login and register are rate limited per client address (`Access:Auth:PermitsPerMinute`, default 10).
  Behind a reverse proxy, configure forwarded headers first, or every client shares one address.
- The cookie is `Secure` in every environment except Development.
- Not built yet: email verification and password reset (both need an email sender), so a forgotten password
  currently means a lost account.

## Media (images)

A separate bounded context that owns every uploaded file; other contexts store only the asset's GUID. Design:
`docs/design.md` 4.2. In WheeHunts an image is a block on a Scene, not a field of it: the `image` and `hint-card`
blocks and the `image` setup block take an `image` that is a **`MediaReference`**: `{kind: "asset", mediaId}`,
`{kind: "url", url}`, `{kind: "sprite", sheet, columns, rows, index}` or `{kind: "slot", slot}` (the Hunt supplies the
photo; not served yet). A Blueprint is
shareable, so its blocks may only use **public** images (upload with `visibility=public`; anyone may use a public image,
whoever uploaded it, so a copy keeps the original's images). Private images are for Hunts: they are served only to the
owner or through a signed, short-lived address, which the play endpoints add to the player view in
`WheeHunts.Api/Attachments` (never the id). Not built yet: the editor upload UI and preview, images on Recipes,
Materials and the author profile, and Hunt photos (the first private images).

| Endpoint | Who | Notes |
|---|---|---|
| `POST /api/media` | signed-in author | multipart `file` (+ optional `visibility`: `private` default, or `public`); JPEG, PNG, WebP, up to 10 MB and 50 megapixels |
| `GET /api/media/{id}/{variant}` | by visibility | variants `thumb` (320 px) and `display` (1600 px), always WebP. `private`: the owner, or a valid `exp` and `sig` query |
| `DELETE /api/media/{id}` | owner | refused (409) while a Scene or a running game uses it |

- Uploads are re-encoded from the pixels, so EXIF and GPS data are gone; the orientation is applied first.
- Signed addresses and the ownership check are internal calls (`IMediaService` in `Media.Domain`), not endpoints.
  There is no reference count: a background sweep (`Media:Sweep:IntervalMinutes`, default 60, and `Media:Sweep:GraceHours`,
  default 24) deletes assets older than the grace period that nothing refers to. It asks the host through
  `IMediaReferences`, which `WheeHunts.Api` implements by searching Scene blocks, setup blocks and the content copy of each
  Session. **Anything new that stores an image id must be added to that query** (`WheeHuntsMediaReferences`), or the sweep
  will delete its images.
- Configuration: `Media:SigningKeys:0` (base64, at least 32 bytes, for example `openssl rand -base64 32`; required
  outside Development, where a random key is used if it is missing), `Media:StoragePath` (default `media-data` next to the
  application; back it up with the database), `Media:Upload:PermitsPerMinute` (default 30 per user).
- Hosting is Windows (IIS), which the `SkiaSharp` package covers. If the host ever moves to Linux, add
  `SkiaSharp.NativeAssets.Linux.NoDependencies` at the same version as `SkiaSharp`.

## Migrations

Each context has its own migrations and its own history table. Run `dotnet ef` against the infrastructure
project itself (it holds the design-time factory; the API project does not reference EF Design):

```
dotnet ef migrations add <Name> --project src/WheeHunts.Infrastructure --context WheeHuntsDbContext
dotnet ef migrations add <Name> --project src/Access.Infrastructure --context AccessContext
dotnet ef migrations add <Name> --project src/Media.Infrastructure --context MediaContext
```Migrations are applied automatically only in Development. For anything else, generate a script
(`dotnet ef migrations script --context AccessContext` or `--context WheeHuntsDbContext`), review it, and apply it deliberately.
