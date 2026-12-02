# Setting up a bounded context

How a bounded context is laid out in this repo, taken from **Access** (`src/Access.*`), which is the reference
implementation. Read this before adding a context (the planned one is **Media**, see `design.md` 4.2) so you do not
have to analyse Access again. Paths below use Access as the example; replace `Access` with the new name.

## The shape

One context is three class libraries, one test project, one schema, one migration history, all mounted into the single
host `WheeHunts.Api`. There is no separate host.

| Project | SDK / type | References | Holds |
|---|---|---|---|
| `src/Access.Domain` | `Microsoft.NET.Sdk`, net10.0, no packages | nothing | Aggregates, value objects, the context's exception type. No EF, no ASP.NET. |
| `src/Access.Infrastructure` | `Microsoft.NET.Sdk`, EF Core + Npgsql | its own Domain | DbContext, entity configurations, value converters, migrations, query classes, `AddXRepository` registration. |
| `src/Access.Api` | `Microsoft.NET.Sdk` + `FrameworkReference Microsoft.AspNetCore.App` (a library, **not** `Sdk.Web`) | its own Infrastructure and Domain | Endpoints, JSON converters, DTOs, auth/cookie setup, the `AddX` / `MapXEndpoints` extension methods. |
| `tests/Access.Domain.Tests` | xunit.v3 (`xunit.v3.mtp-v2`), `OutputType` Exe | its own Domain only | Pure unit tests, no Docker. |

Rules that hold:

- **A context depends on nothing from another context.** `Access.*` does not reference `WheeHunts.*` and the reverse.
  The only shared thing is the signed-in user's GUID (`ClaimTypes.NameIdentifier`). Shared ids cross the boundary as
  plain `Guid`, never as another context's types.
- **Only `WheeHunts.Api` references a context's `*.Api` project** (`WheeHunts.Api.csproj` has a
  `ProjectReference` to `Access.Api`). It owns `Program.cs`.
- Infrastructure abstractions (`IRepository<,>`, `IUnitOfWork`) are **copied per context**, in
  `Access.Infrastructure/Abstractions`, not shared. Keep it that way: sharing would create a dependency between contexts.
- Package versions are pinned per project; there is no `Directory.Packages.props`. `Access.Infrastructure` pins
  `System.Security.Cryptography.Pkcs` and `.Xml` above what EF Design pulls in (known vulnerabilities); copy those two
  lines into any new Infrastructure project.

## Domain (`Access.Domain`)

- Aggregates are `sealed` classes with a private parameterless constructor for EF, `required ... { get; init; }` or
  `private set` properties, and a static factory (`User.Register`) that **validates before building**, so a rejected
  action leaves nothing half-made.
- Ids are strongly typed records (`UserId(Guid Value)` with `From(Guid)` and `TryParse`) and are generated in the
  domain: `Guid.CreateVersion7()`. Never let the database generate them.
- Other value objects (`Email`) live in `Users/ValueObjects`.
- Errors: one exception type per context (`AccessException`) with a stable `Code` (`access.email.taken`), a
  `Kind` enum (`Invalid` = 400, `Conflict` = 409; add `NotFound` for 404 if needed, as `DomainErrorKind` has), a
  `Parameters` dictionary for `{placeholders}`, and an English developer `Message`. Codes are prefixed with the context.
- Policies as static classes (`PasswordPolicy.Validate`).

## Infrastructure (`Access.Infrastructure`)

- `AccessContext : DbContext, IAccessUnitOfWork, IRepository<User, UserId>`. It is its own unit of work and its own
  repository. `const string Schema = "access"`, `OnModelCreating` calls `HasDefaultSchema(Schema)` then one
  `modelBuilder.AddUsers()` extension per aggregate.
- Entity configuration lives in `Configuration/<Aggregate>Configuration.cs`: an `internal static` class with
  `AddX(this ModelBuilder)` (sets the table name, lower case) and `Configure(this EntityTypeBuilder<X>)`.
- Value converters in `ValueConverters/` (`UserIdValueConverter : ValueConverter<UserId, Guid>`).
- **Write paths go through `IAccessUnitOfWork.GetRepository<TAggregate, TKey>()`** (find, add, delete, then
  `SaveChangesAsync`). **Read paths for lookups go through a query interface** (`IUserQueries`/`UserQueries`) injected
  next to it. Add a query method rather than exposing the DbContext to the Api project.
- `ServiceExtensions.AddAccessRepository(services, Func<IServiceProvider, string> connectionString)` registers the
  DbContext, `IAccessUnitOfWork` (scoped, forwarding to the context) and the query classes. The connection string is a
  **delegate resolved lazily** so tests can override configuration after the host is built.
- `AccessContextOptions.Configure` sets `MigrationsHistoryTable("__EFMigrationsHistory", Schema)`, so each context has
  its own history table in its own schema. Pass it to `UseNpgsql(...)`.
- `AccessContextFactory : IDesignTimeDbContextFactory<AccessContext>` for `dotnet ef`. It reads
  `WHEEHUNTS_DESIGN_CONNECTION` and otherwise uses a credential-free fallback (creating a migration does not connect).
- Migrations live in `Migrations/`. Create them with
  `dotnet ef migrations add <Name> --project src/Access.Infrastructure --context AccessContext` (the Infrastructure
  project itself, not the Api project). Review each one against the rules in `CLAUDE.md` (jsonb defaults, NOT NULL
  tightening, required owning FKs, `ValueGeneratedNever()` for ids).

## Api (`Access.Api`)

- `EndpointExtensions.AddAccess(services, connectionString, requireSecureCookie)` registers everything the context
  needs: repository, authentication, rate-limit policy, `ConfigureHttpJsonOptions` with the context's JSON converters.
  `MapAccessEndpoints(app)` maps routes under `/api` with `MapGroup`. The extension classes use global `Using`
  items in the csproj (`Microsoft.AspNetCore.Builder`, `.Http`, `.Routing`, `Configuration`, `DependencyInjection`).
- The context **cannot** call `UseAuthentication`, `UseAuthorization` or `UseRateLimiter`; the host does that in
  `Program.cs`, after `UseExceptionHandler`. Document any such host obligation in the extension's XML comment.
- Endpoints are `internal class XEndpoint` with a static `Handle` method and nested request/response records, mapped
  with `group.MapPost("/register", RegisterEndpoint.Handle)`. Handlers take `IAccessUnitOfWork` and the query
  interface by injection and let domain exceptions propagate.
- Authorization: `.RequireAuthorization()` on the route; the user id is read from the `NameIdentifier` claim.
  Custom claim types go in a public static class (`AccessClaimTypes`).
- Rate limiting: register the policy in `AddX` through `AddOptions<RateLimiterOptions>().Configure(...)`; policies from
  several contexts add up. Per-endpoint: `.RequireRateLimiting(policyName)`. Limits come from configuration keys
  `Access:Auth:PermitsPerMinute` style (`<Context>:<Area>:<Setting>`), and tests raise them in `ApiFactory`.
- JSON converters for the context's id types sit in `JsonConverters/` and are added in `AddX`.

## Host wiring (`src/WheeHunts.Api`)

Adding a context touches these places in the host and nowhere else in other contexts:

1. `WheeHunts.Api.csproj`: `ProjectReference` to `<Context>.Api`.
2. `Program.cs`: `builder.Services.AddX(ConnectionString, ...)` (same one PostgreSQL database, same lazy
   `ConnectionString` helper); in the `IsDevelopment()` block add
   `await scope.ServiceProvider.GetRequiredService<XContext>().Database.MigrateAsync();`; `app.MapXEndpoints();`.
   Production migrations are applied deliberately from a reviewed script, never on startup.
3. `DomainExceptionHandler`: add a `switch` arm that maps the context's exception to a status code. Without it the
   exception becomes a 500.
4. `WheeHunts.sln`: add the new projects (including the test project).
5. `README.md`: the layout table and the commands (the `dotnet ef migrations add` line for the new context).
6. `CLAUDE.md`: the commands block (new test project, `dotnet ef` line) if the new context has them.

## Localisation

Every new error code needs a message in **both** `locales/da.json` and `locales/en.json` (same keys, same
`{placeholders}`) **and** an entry in the `DomainCodes` array in `tests/WheeHunts.Api.Tests/LocalizationTests.cs`.
The locale files are one flat key-to-message file per language, embedded into `WheeHunts.Api`. The tests fail when a
key is missing or stray.

## Tests

- `tests/<Context>.Domain.Tests`: pure unit tests of aggregates, value objects and policies, including failure paths.
- `tests/WheeHunts.Api.Tests`: the host against real PostgreSQL via Testcontainers (needs Docker). `ApiFactory`
  starts the container, overrides `ConnectionStrings:WheeHunts` and the rate-limit settings, and
  `CreateAuthorClientAsync()` registers a real author and returns a client holding the cookie. There is **no test
  backdoor**. Add `<Context>ApiTests.cs` here for the endpoints, covering who may see or change what.
- `MigrationTests` seeds a database in the old shape for migrations that change data. A new context needs a case if a
  migration moves data.

## Checklist for a new context

1. Create `Name.Domain`, `Name.Infrastructure`, `Name.Api`, `tests/Name.Domain.Tests` with the references above.
2. Domain: ids, aggregate, exception type with a `Kind`, codes prefixed `name.`.
3. Infrastructure: DbContext with `Schema = "name"`, configuration, converters, query classes, `AddNameRepository`,
   design-time factory, then `dotnet ef migrations add InitialCreate --project src/Name.Infrastructure --context NameContext`.
4. Api: `AddName`, `MapNameEndpoints`, endpoints, JSON converters.
5. Host wiring (list above), locale keys in `da` and `en`, `DomainCodes` entries.
6. Tests: domain unit tests, API tests (including security boundaries), then `dotnet build` at 0 warnings.
7. Update `README.md`, `CLAUDE.md` and `design.md`.

## Things to know

- **Media deviates from Access in three places, on purpose.** (1) It has no `IRepository`/`IUnitOfWork` copy:
  `MediaService` in `Media.Infrastructure` uses `MediaContext` directly, and other contexts reach Media through
  `IMediaService`, an interface declared in `Media.Domain` so callers need no EF reference. (2) Its settings come
  from an options class (`MediaOptions`, section `Media`) bound in `AddMedia`, because the signing key and storage path
  are not just a connection string. (3) It needs to know what other contexts still use, without depending on them, so
  it declares an interface (`IMediaReferences` in `Media.Domain`) that the host implements and registers
  (`WheeHuntsMediaReferences`, `AddScoped<IMediaReferences, ...>` in `Program.cs`). Use that inversion whenever a context
  must ask "is this still used?" of the contexts that use it, instead of keeping a reference count in step.
  Use Access's repository pattern when a context has several aggregates with their own repositories; use a service
  interface when other contexts call into it.
- **Optimistic concurrency with `xmin`.** Media no longer needs it (an asset row is only inserted and deleted), but
  an aggregate that concurrent requests update can get a `uint Version` property mapped with `IsRowVersion()`; Npgsql
  maps it to PostgreSQL's hidden `xmin` column. The generated migration lists an `xmin` column (`rowVersion: true`),
  and it was applied to PostgreSQL without problems when tried in this repo, so no hand edit is needed. Catch
  `DbUpdateConcurrencyException` and retry. A delete of a row that may already be gone is better written as
  `ExecuteDeleteAsync` than as `Remove` plus `SaveChanges`, which throws on the missing row.

- Two sets of exceptions exist (`DomainException` in `WheeHunts.Domain`, `AccessException` in `Access.Domain`), and
  the host's handler knows both. That is the cost of not sharing a base type across contexts. A third context adds a
  third arm; if it becomes four, consider a tiny shared `Contracts` project holding only the exception shape.
- Access uses `Guid` ids wrapped in records; the `WheeHunts.Domain` side may use a different id style. Follow the
  context you are in.
- `WheeHunts.Api.Tests` is the only place the contexts meet in tests.
