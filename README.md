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
| `tests/WheeHunts.Domain.Tests` | xUnit unit tests for the domain. |
| `tests/Access.Domain.Tests` | xUnit unit tests for the Access domain (email, password policy, user). |
| `tests/WheeHunts.Api.Tests` | xUnit API tests against a real PostgreSQL in a Testcontainers container (needs Docker). |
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

## Migrations

Each context has its own migrations and its own history table. Run `dotnet ef` against the infrastructure
project itself (it holds the design-time factory; the API project does not reference EF Design):

```
dotnet ef migrations add <Name> --project src/WheeHunts.Infrastructure --context WheeHuntsDbContext
dotnet ef migrations add <Name> --project src/Access.Infrastructure --context AccessContext
```
Migrations are applied automatically only in Development. For anything else, generate a script
(`dotnet ef migrations script --context AccessContext` or `--context WheeHuntsDbContext`), review it, and apply it deliberately.
