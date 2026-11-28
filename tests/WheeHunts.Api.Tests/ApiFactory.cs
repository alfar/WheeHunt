using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;
using System.Net;
using System.Net.Http.Json;

namespace WheeHunts.Api.Tests;

/// <summary>
/// Hosts the real API against a throwaway PostgreSQL container (needs Docker). The Development environment
/// is the default for WebApplicationFactory, so the migrations run on startup. Authors are real accounts:
/// there is no test backdoor in the product.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17").Build();

    public async ValueTask InitializeAsync() => await _postgres.StartAsync();

    public const string Password = "correct horse battery";

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:WheeHunts", _postgres.GetConnectionString());

        // Every test registers its own author from the same address; the rate limit has its own test.
        builder.UseSetting("Access:Auth:PermitsPerMinute", "100000");
        builder.UseSetting("Play:JoinPermitsPerMinute", "100000");
    }

    /// <summary>A fresh author: registers a new account and returns a client holding its sign-in cookie.</summary>
    public async Task<HttpClient> CreateAuthorClientAsync(string displayName = "Test Author")
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new { email = $"author-{Guid.NewGuid():N}@example.test", displayName, password = Password },
            TestContext.Current.CancellationToken);

        if (response.StatusCode != HttpStatusCode.Created)
        {
            throw new InvalidOperationException($"Could not register a test author: {response.StatusCode}.");
        }

        return client;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}
