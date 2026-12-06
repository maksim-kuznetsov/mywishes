using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MyWishes.Api.Tests.Infrastructure;

namespace MyWishes.Api.Tests;

public class ForwardedHeadersTests(MyWishesApiFactory factory) : IClassFixture<MyWishesApiFactory>
{
    [Fact]
    public void Forwarded_headers_trust_all_proxies()
    {
        var options = factory.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;

        Assert.True(options.ForwardedHeaders.HasFlag(ForwardedHeaders.XForwardedProto));
        Assert.True(options.ForwardedHeaders.HasFlag(ForwardedHeaders.XForwardedFor));
        Assert.Empty(options.KnownProxies);
        Assert.Empty(options.KnownIPNetworks);
    }

    [Fact]
    public async Task Forwarded_proto_https_marks_auth_cookie_secure()
    {
        var client = factory.CreateApiClient();

        // Antiforgery-токен берём по http: cookie без Secure, иначе клиент не пришлёт её
        // обратно вместе с токеном.
        var token = await client.GetCsrfTokenAsync();

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/register")
        {
            Content = JsonContent.Create(new
            {
                email = $"user_{Guid.NewGuid():N}@example.com",
                displayName = "Test User",
                password = "Password123!",
            }),
        };
        request.Headers.Add("X-CSRF-TOKEN", token);
        // Регистрация сразу выполняет вход и выставляет cookie mywishes.auth.
        request.Headers.Add("X-Forwarded-Proto", "https");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var setCookies = response.Headers.TryGetValues("Set-Cookie", out var values) ? values : [];
        var authCookies = setCookies
            .Where(cookie => cookie.StartsWith("mywishes.auth=", StringComparison.Ordinal))
            .ToArray();

        Assert.NotEmpty(authCookies);
        // X-Forwarded-Proto: https → запрос считается HTTPS, поэтому cookie получает Secure.
        Assert.Contains(authCookies, cookie => cookie.Contains("secure", StringComparison.OrdinalIgnoreCase));
    }
}
