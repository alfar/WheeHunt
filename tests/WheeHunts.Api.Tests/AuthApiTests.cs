using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Access.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;

namespace WheeHunts.Api.Tests;

public class AuthApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = ApiFactory.Password;

    private static string NewEmail() => $"parent-{Guid.NewGuid():N}@example.test";

    private static Task<HttpResponseMessage> Register(HttpClient client, string email, string displayName = "Mette", string password = Password) =>
        client.PostAsJsonAsync("/api/auth/register", new { email, displayName, password }, TestContext.Current.CancellationToken);

    private static Task<HttpResponseMessage> Login(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { email, password }, TestContext.Current.CancellationToken);

    private static async Task<JsonElement> Body(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement.Clone();

    private static string SetCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values) ? string.Join("; ", values) : "";

    private static Task<HttpResponseMessage> Me(HttpClient client) =>
        client.GetAsync("/api/auth/me", TestContext.Current.CancellationToken);

    // --- Registration ---

    [Fact]
    public async Task Registering_creates_the_account_signs_in_and_never_returns_secrets()
    {
        using var client = factory.CreateClient();
        var email = NewEmail();

        var response = await Register(client, email, "  Mette  ");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain(Password, raw);
        Assert.DoesNotContain("hash", raw, StringComparison.OrdinalIgnoreCase);

        var me = await Me(client);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var user = await Body(me);
        Assert.Equal(email, user.GetProperty("email").GetString());
        Assert.Equal("Mette", user.GetProperty("displayName").GetString());
        Assert.False(user.GetProperty("isPlatformAdmin").GetBoolean());

        // The new author can use the author endpoints.
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/blueprints", TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task The_password_is_stored_hashed()
    {
        using var client = factory.CreateClient();
        var email = NewEmail();
        await Register(client, email);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AccessContext>();
        var stored = await db.Users.AsNoTracking().SingleAsync(u => u.Email == Access.Domain.Users.ValueObjects.Email.Create(email), TestContext.Current.CancellationToken);

        Assert.NotEqual(Password, stored.PasswordHash);
        Assert.StartsWith("AQAAAA", stored.PasswordHash); // ASP.NET Core Identity v3 format
    }

    [Fact]
    public async Task The_same_email_cannot_register_twice_even_in_another_case()
    {
        using var first = factory.CreateClient();
        using var second = factory.CreateClient();
        var email = NewEmail();
        Assert.Equal(HttpStatusCode.Created, (await Register(first, email)).StatusCode);

        var response = await Register(second, email.ToUpperInvariant());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await Body(response);
        Assert.Equal("access.email.taken", problem.GetProperty("code").GetString());
        Assert.Equal("Der findes allerede en bruger med den e-mailadresse.", problem.GetProperty("detail").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await Me(second)).StatusCode); // the second attempt did not sign anyone in
    }

    [Theory]
    [InlineData("not-an-email", "Mette", Password, "access.email.invalid")]
    [InlineData("a@b", "Mette", Password, "access.email.invalid")]
    [InlineData("two@@example.test", "Mette", Password, "access.email.invalid")]
    [InlineData("valid@example.test", "Mette", "short", "access.password.too-short")]
    [InlineData("valid@example.test", "Mette", "", "access.password.too-short")]
    [InlineData("valid@example.test", "   ", Password, "access.displayName.required")]
    public async Task Invalid_registrations_are_rejected_with_a_code(string email, string displayName, string password, string code)
    {
        using var client = factory.CreateClient();

        var response = await Register(client, email, displayName, password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(code, (await Body(response)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await Me(client)).StatusCode);
    }

    [Fact]
    public async Task A_too_short_password_reports_the_minimum_and_follows_the_language()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("Accept-Language", "en");

        var response = await Register(client, NewEmail(), password: "short");

        var problem = await Body(response);
        Assert.Equal(10, problem.GetProperty("parameters").GetProperty("min").GetInt32());
        Assert.Equal("The password must be at least 10 characters.", problem.GetProperty("detail").GetString());
    }

    // --- Login ---

    [Fact]
    public async Task Login_with_the_right_password_signs_in_on_a_new_device()
    {
        var email = NewEmail();
        using (var phone = factory.CreateClient()) await Register(phone, email);

        using var laptop = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await Me(laptop)).StatusCode);

        var response = await Login(laptop, email.ToUpperInvariant(), Password); // the email is not case sensitive

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Me(laptop)).StatusCode);
    }

    [Theory]
    [InlineData("wrong password entirely")]
    [InlineData("")]
    public async Task A_wrong_password_is_rejected_without_issuing_a_cookie(string password)
    {
        var email = NewEmail();
        using (var phone = factory.CreateClient()) await Register(phone, email);
        using var laptop = factory.CreateClient();

        var response = await Login(laptop, email, password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("", SetCookie(response));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Me(laptop)).StatusCode);
    }

    [Theory]
    [InlineData("nobody@example.test", "some password here")]
    [InlineData("not an email", "some password here")]
    [InlineData("", "")]
    public async Task An_unknown_or_unusable_email_fails_exactly_like_a_wrong_password(string email, string password)
    {
        using var client = factory.CreateClient();

        var response = await Login(client, email, password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("", SetCookie(response));
        Assert.Equal("", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task An_absurdly_long_password_is_rejected_before_hashing()
    {
        using var client = factory.CreateClient();

        var response = await Login(client, NewEmail(), new string('x', 100_000));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // --- Session ---

    [Fact]
    public async Task Logout_ends_the_session()
    {
        using var client = await factory.CreateAuthorClientAsync();
        Assert.Equal(HttpStatusCode.OK, (await Me(client)).StatusCode);

        var response = await client.PostAsync("/api/auth/logout", null, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Me(client)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/blueprints", TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Me_needs_a_session_and_answers_401_not_a_redirect()
    {
        using var client = factory.CreateClient(new() { AllowAutoRedirect = false });

        var response = await Me(client);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task The_auth_cookie_is_http_only_and_same_site_lax()
    {
        using var client = factory.CreateClient();

        var cookie = SetCookie(await Register(client, NewEmail())).ToLowerInvariant();

        Assert.Contains("wheehunts.auth=", cookie);
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=lax", cookie);
        // No "secure" here: tests run over plain http in the Development environment. Every other
        // environment gets CookieSecurePolicy.Always (see Program.cs).
    }

    [Fact]
    public async Task Each_author_only_sees_their_own_blueprints()
    {
        using var mette = await factory.CreateAuthorClientAsync("Mette");
        using var jens = await factory.CreateAuthorClientAsync("Jens");

        var created = await mette.PostAsJsonAsync("/api/blueprints", new { title = "Mettes jagt", language = "da" }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await Body(created)).GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.OK, (await mette.GetAsync($"/api/blueprints/{id}", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await jens.GetAsync($"/api/blueprints/{id}", TestContext.Current.CancellationToken)).StatusCode);
    }

    // --- Abuse ---

    [Fact]
    public async Task Login_and_register_are_rate_limited_per_client()
    {
        using var limited = factory.WithWebHostBuilder(b => b.UseSetting("Access:Auth:PermitsPerMinute", "2"));
        using var client = limited.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(client, NewEmail(), "whatever password")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(client, NewEmail(), "whatever password")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Login(client, NewEmail(), "whatever password")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Register(client, NewEmail())).StatusCode); // login and register share the budget
    }
}
