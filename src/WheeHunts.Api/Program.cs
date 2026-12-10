using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Access.Api;
using Access.Infrastructure;
using Media.Api;
using Media.Domain.Services;
using Media.Infrastructure;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using WheeHunts.Api;
using WheeHunts.Api.Attachments;
using WheeHunts.Api.Catalogue;
using WheeHunts.Api.Endpoints;
using WheeHunts.Api.Localization;
using WheeHunts.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddSingleton(TimeProvider.System);

// The material and recipe catalogue is read from files at startup; an invalid file stops the host.
builder.Services.AddSingleton(sp =>
    CatalogueLoader.Load(sp.GetRequiredService<IConfiguration>()["Catalogue:Path"] ?? CatalogueLoader.DefaultDirectory));

// Danish is the default language; the request language comes from the Accept-Language header.
var messages = MessageCatalogue.LoadEmbedded(typeof(Program).Assembly);
builder.Services.AddSingleton(messages);
builder.Services.AddSingleton<IMessageCatalogue>(messages);

// One PostgreSQL database; each bounded context keeps its own tables, schema and migrations.
// The connection string comes from configuration (user-secrets locally, environment variables elsewhere):
//   ConnectionStrings:WheeHunts
// It is resolved lazily so tests can override it after the host is built.
static string ConnectionString(IServiceProvider sp) =>
    sp.GetRequiredService<IConfiguration>().GetConnectionString("WheeHunts")
    ?? throw new InvalidOperationException(
        "ConnectionStrings:WheeHunts is not configured. Set it with user-secrets or an environment variable.");

builder.Services.AddDbContext<WheeHuntsDbContext>((sp, options) => options.UseNpgsql(ConnectionString(sp)));

// Access bounded context: author accounts, sign-in and the auth cookie.
// The cookie must be Secure everywhere except plain-http local development.
builder.Services.AddAccess(ConnectionString, requireSecureCookie: !builder.Environment.IsDevelopment());
builder.Services.AddAuthorization();

// Media bounded context: uploaded images and signed addresses for private ones.
// Media:SigningKeys:0 must be set outside development (see MediaOptions).
builder.Services.AddMedia(ConnectionString, allowEphemeralSigningKey: builder.Environment.IsDevelopment());

// Media never deletes an image that something still uses; this is how it asks what is in use.
builder.Services.AddScoped<IMediaReferences, WheeHuntsMediaReferences>();

// Games started from a code and then forgotten end by themselves (Play:IdleHours, default 12).
builder.Services.AddHostedService<IdleSessionSweeper>();

// Joining a game with a six-character code is the one anonymous way in, so it is rate limited per client
// address. (The limiter itself is registered by AddAccess; policies from several contexts add up.)
builder.Services.AddOptions<RateLimiterOptions>().Configure<IConfiguration>((limiter, configuration) =>
{
    var permits = configuration.GetValue("Play:JoinPermitsPerMinute", 20);
    limiter.AddPolicy(PlayEndpoints.JoinRateLimitPolicy, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

// Before the exception handler, so error responses are localised too.
app.UseRequestLocalization(new RequestLocalizationOptions()
    .SetDefaultCulture(MessageCatalogue.DefaultLanguage)
    .AddSupportedCultures(messages.Languages.ToArray())
    .AddSupportedUICultures(messages.Languages.ToArray()));

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    // Development convenience only: create or update the local database on startup.
    // Production migrations must be applied deliberately (generate a script, review it, then apply it).
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<WheeHuntsDbContext>().Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<AccessContext>().Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<MediaContext>().Database.MigrateAsync();
}

app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// Each of these adds its own /api/... prefix. Do not wrap them in another "/api" group: that doubles it.
app.MapAccessEndpoints();
app.MapMediaEndpoints();
app.MapBlueprintEndpoints();
app.MapCatalogueEndpoints();
app.MapHuntEndpoints();
app.MapPlayEndpoints();

// The player lives under /play and the editor at the root. Without these, /play/ and any unknown path below it
// would fall through to the editor's index.html. A missing file such as /play/assets/x.js stays a 404.
// No redirect from /play to /play/: routing ignores the trailing slash, so such a redirect loops.
app.MapFallbackToFile("/play/{*path:nonfile}", "play/index.html");
app.MapFallbackToFile("index.html");

app.Run();

// Makes the entry point visible to WebApplicationFactory in the API tests.
public partial class Program;
