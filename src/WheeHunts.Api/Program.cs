using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using WheeHunts.Api;
using WheeHunts.Api.Auth;
using WheeHunts.Api.Endpoints;
using WheeHunts.Api.Localization;
using WheeHunts.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddSingleton(TimeProvider.System);

// Danish is the default language; the request language comes from the Accept-Language header.
var messages = MessageCatalogue.LoadEmbedded(typeof(Program).Assembly);
builder.Services.AddSingleton(messages);
builder.Services.AddSingleton<IMessageCatalogue>(messages);

// The connection string comes from configuration (user-secrets locally, environment variables elsewhere):
//   ConnectionStrings:WheeHunts
// It is resolved lazily so tests can override it after the host is built.
builder.Services.AddDbContext<WheeHuntsDbContext>((sp, options) =>
    options.UseNpgsql(
        sp.GetRequiredService<IConfiguration>().GetConnectionString("WheeHunts")
        ?? throw new InvalidOperationException(
            "ConnectionStrings:WheeHunts is not configured. Set it with user-secrets or an environment variable.")));

builder.Services
    .AddAuthentication(DevAuthorHandler.Scheme)
    .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, DevAuthorHandler>(
        DevAuthorHandler.Scheme, null);
builder.Services.AddAuthorization();

var app = builder.Build();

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
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

app.MapBlueprintEndpoints();

app.Run();

// Makes the entry point visible to WebApplicationFactory in the API tests.
public partial class Program;
