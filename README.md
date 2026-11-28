# WheeHunts

Build treasure hunts that combine real-world locations, physical puzzles and small online puzzles.
See [docs/design.md](docs/design.md) for the vision, the domain model and the development plan.

## Layout

| Path | What |
|---|---|
| `src/WheeHunts.Domain` | Domain model (Blueprint, Scene, Connection) and its rules. No dependencies. `Rules/` holds the rules engine (conditions, effects, interactions, the "why is this locked?" inspector). |
| `tests/vectors` | JSON test vectors shared by the C# engine and, later, the TypeScript fake engine. See `tests/vectors/rules/README.md`. |
| `src/WheeHunts.Infrastructure` | EF Core mapping and migrations for PostgreSQL. |
| `src/WheeHunts.Api` | ASP.NET Core API. |
| `tests/WheeHunts.Domain.Tests` | xUnit unit tests for the domain. |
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

### Temporary sign-in (development only)

Real author accounts are not built yet. In the Development environment, send an `X-Dev-Author: <any GUID>`
header to act as that author. In every other environment the author endpoints answer 401. Replace this
before any deployment.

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
dotnet test --project tests/WheeHunts.Api.Tests      # needs Docker
```

## Migrations

```
dotnet ef migrations add <Name> --project src/WheeHunts.Infrastructure --startup-project src/WheeHunts.Api
```
Migrations are applied automatically only in Development. For anything else, generate a script
(`dotnet ef migrations script`), review it, and apply it deliberately.
