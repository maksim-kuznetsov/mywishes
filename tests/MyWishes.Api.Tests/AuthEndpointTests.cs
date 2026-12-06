using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MyWishes.Api.Tests.Infrastructure;

namespace MyWishes.Api.Tests;

public class AuthEndpointTests(MyWishesApiFactory factory) : IClassFixture<MyWishesApiFactory>
{
    private static object Register(string email, string password = "Password123!") =>
        new { email, displayName = "Test User", password };

    [Fact]
    public async Task Csrf_endpoint_returns_token()
    {
        var client = factory.CreateApiClient();

        var response = await client.GetAsync("/api/auth/csrf");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(string.IsNullOrWhiteSpace(payload.GetProperty("token").GetString()));
    }

    [Fact]
    public async Task Me_without_authentication_returns_unauthorized()
    {
        var client = factory.CreateApiClient();

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_without_antiforgery_token_is_rejected()
    {
        var client = factory.CreateApiClient();

        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { email = "user@example.com", password = "password123" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_rejects_password_without_digit()
    {
        var client = factory.CreateApiClient();

        var response = await client.PostJsonAsync(
            "/api/auth/register", Register($"user_{Guid.NewGuid():N}@example.com", "abcdefgh"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = (await response.ReadJsonAsync()).GetProperty("error");
        Assert.Equal("validation_failed", error.GetProperty("code").GetString());
        Assert.True(error.GetProperty("fields").TryGetProperty("password", out _));
    }

    [Fact]
    public async Task Register_rejects_password_without_ascii_case()
    {
        // Identity проверяет ASCII-диапазоны ('a'-'z'/'A'-'Z'), поэтому кириллический
        // пароль отклоняется нашим валидатором как validation_failed (а не registration_failed из UserManager).
        var client = factory.CreateApiClient();

        var response = await client.PostJsonAsync(
            "/api/auth/register", Register($"user_{Guid.NewGuid():N}@example.com", "Пароль123!"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "validation_failed",
            (await response.ReadJsonAsync()).GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task Register_login_me_roundtrip()
    {
        var email = $"user_{Guid.NewGuid():N}@example.com";
        var client = factory.CreateApiClient();

        var register = await client.PostJsonAsync("/api/auth/register", Register(email));
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var me = await (await client.GetAsync("/api/auth/me")).ReadJsonAsync();
        Assert.Equal(email, me.GetProperty("email").GetString());

        await client.PostJsonAsync("/api/auth/logout", new { });
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);

        var login = await client.PostJsonAsync("/api/auth/login", new { email, password = "Password123!" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(email, (await (await client.GetAsync("/api/auth/me")).ReadJsonAsync()).GetProperty("email").GetString());
    }

    [Fact]
    public async Task Login_with_wrong_password_returns_401()
    {
        var email = $"user_{Guid.NewGuid():N}@example.com";
        var registerClient = factory.CreateApiClient();
        (await registerClient.PostJsonAsync("/api/auth/register", Register(email))).EnsureSuccessStatusCode();

        var client = factory.CreateApiClient();
        var response = await client.PostJsonAsync("/api/auth/login", new { email, password = "WrongPass123!" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(
            "invalid_credentials",
            (await response.ReadJsonAsync()).GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task Register_duplicate_email_returns_email_taken()
    {
        var email = $"user_{Guid.NewGuid():N}@example.com";
        (await factory.CreateApiClient().PostJsonAsync("/api/auth/register", Register(email)))
            .EnsureSuccessStatusCode();

        var response = await factory.CreateApiClient().PostJsonAsync("/api/auth/register", Register(email));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "email_taken",
            (await response.ReadJsonAsync()).GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task Repeated_failed_logins_lock_the_account()
    {
        var email = $"user_{Guid.NewGuid():N}@example.com";
        (await factory.CreateApiClient().PostJsonAsync("/api/auth/register", Register(email)))
            .EnsureSuccessStatusCode();

        var client = factory.CreateApiClient();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await client.PostJsonAsync("/api/auth/login", new { email, password = "WrongPass123!" });
        }

        var locked = await client.PostJsonAsync("/api/auth/login", new { email, password = "Password123!" });

        Assert.Equal(HttpStatusCode.Locked, locked.StatusCode);
    }
}
