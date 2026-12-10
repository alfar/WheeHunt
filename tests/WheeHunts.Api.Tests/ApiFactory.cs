using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using System.Net;
using System.Net.Http.Json;

namespace WheeHunts.Api.Tests;

/// <summary>The real clock, moved forward by a settable amount. Dispose what <see cref="Advance"/> returns to move it back.</summary>
public sealed class ShiftedClock : TimeProvider
{
    private long _offsetTicks;

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + TimeSpan.FromTicks(Interlocked.Read(ref _offsetTicks));

    public IDisposable Advance(TimeSpan by)
    {
        Interlocked.Add(ref _offsetTicks, by.Ticks);
        return new Reset(this, by);
    }

    private sealed class Reset(ShiftedClock clock, TimeSpan by) : IDisposable
    {
        public void Dispose() => Interlocked.Add(ref clock._offsetTicks, -by.Ticks);
    }
}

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

        // Media: a throwaway folder for the files, and a known key so tests can sign addresses themselves
        // (for example to prove that an expired signature is rejected).
        builder.UseSetting("Media:StoragePath", _mediaDirectory);
        builder.UseSetting("Media:SigningKeys:0", Convert.ToBase64String(MediaSigningKey));
        builder.UseSetting("Media:Upload:PermitsPerMinute", "100000");

        // The host's clock is the real one plus an offset that a test can move forward for a while (see ShiftedClock), to
        // prove that a game left alone for hours ends.
        builder.ConfigureServices(services => services.AddSingleton<TimeProvider>(Clock));
    }

    public ShiftedClock Clock { get; } = new();

    private readonly string _mediaDirectory = Path.Combine(Path.GetTempPath(), "wheehunts-tests-" + Guid.NewGuid().ToString("N"));

    /// <summary>The key the host signs private media addresses with in tests.</summary>
    public static readonly byte[] MediaSigningKey = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);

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
        if (Directory.Exists(_mediaDirectory))
        {
            Directory.Delete(_mediaDirectory, recursive: true);
        }
    }
}
