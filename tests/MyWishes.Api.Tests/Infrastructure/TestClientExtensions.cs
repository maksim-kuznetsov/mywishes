using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace MyWishes.Api.Tests.Infrastructure;

public static class TestClientExtensions
{
    public static HttpClient CreateApiClient(this MyWishesApiFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true,
        });

    public static async Task<string> GetCsrfTokenAsync(this HttpClient client)
    {
        var response = await client.GetAsync("/api/auth/csrf");
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        return payload.GetProperty("token").GetString()!;
    }

    /// <summary>POST с актуальным antiforgery-токеном (токен перевыпускается под текущую личность).</summary>
    public static async Task<HttpResponseMessage> PostJsonAsync(this HttpClient client, string url, object body)
    {
        var token = await client.GetCsrfTokenAsync();
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        request.Headers.Add("X-CSRF-TOKEN", token);
        return await client.SendAsync(request);
    }

    public static async Task<HttpResponseMessage> PutJsonAsync(this HttpClient client, string url, object body)
    {
        var token = await client.GetCsrfTokenAsync();
        var request = new HttpRequestMessage(HttpMethod.Put, url) { Content = JsonContent.Create(body) };
        request.Headers.Add("X-CSRF-TOKEN", token);
        return await client.SendAsync(request);
    }

    public static async Task<HttpResponseMessage> PatchJsonAsync(this HttpClient client, string url, object body)
    {
        var token = await client.GetCsrfTokenAsync();
        var request = new HttpRequestMessage(HttpMethod.Patch, url) { Content = JsonContent.Create(body) };
        request.Headers.Add("X-CSRF-TOKEN", token);
        return await client.SendAsync(request);
    }

    public static async Task<HttpResponseMessage> DeleteWithCsrfAsync(this HttpClient client, string url)
    {
        var token = await client.GetCsrfTokenAsync();
        var request = new HttpRequestMessage(HttpMethod.Delete, url);
        request.Headers.Add("X-CSRF-TOKEN", token);
        return await client.SendAsync(request);
    }

    public static async Task<JsonElement> ReadJsonAsync(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    /// <summary>Регистрирует нового пользователя и возвращает готовый авторизованный клиент.</summary>
    public static async Task<HttpClient> CreateAuthenticatedClientAsync(
        this MyWishesApiFactory factory,
        string? email = null)
    {
        var client = factory.CreateApiClient();
        email ??= $"user_{Guid.NewGuid():N}@example.com";

        var response = await client.PostJsonAsync("/api/auth/register", new
        {
            email,
            displayName = "Test User",
            password = "Password123!",
        });

        response.EnsureSuccessStatusCode();
        return client;
    }
}
