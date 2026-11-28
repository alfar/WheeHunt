using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;
using WheeHunts.Api.Auth;

namespace WheeHunts.Api.Tests;

/// <summary>
/// Hosts the real API against a throwaway PostgreSQL container (needs Docker). The Development environment
/// is the default for WebApplicationFactory, so the migrations run on startup and the dev author header works.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17").Build();

    public async ValueTask InitializeAsync() => await _postgres.StartAsync();

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:WheeHunts", _postgres.GetConnectionString());

    /// <summary>A client acting as the given author.</summary>
    public HttpClient CreateClientFor(Guid authorId)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add(DevAuthorHandler.HeaderName, authorId.ToString());
        return client;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}
