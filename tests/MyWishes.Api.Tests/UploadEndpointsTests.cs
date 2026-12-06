using System.Net;
using System.Net.Http.Headers;
using MyWishes.Api.Tests.Infrastructure;

namespace MyWishes.Api.Tests;

public class UploadEndpointsTests(MyWishesApiFactory factory) : IClassFixture<MyWishesApiFactory>
{
    // 1x1 PNG.
    private static readonly byte[] OnePixelPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private static HttpRequestMessage MultipartRequest(byte[] bytes, string fileName, string contentType, string? csrf)
    {
        var content = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        content.Add(fileContent, "file", fileName);

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/uploads/images") { Content = content };
        if (csrf is not null)
        {
            request.Headers.Add("X-CSRF-TOKEN", csrf);
        }

        return request;
    }

    [Fact]
    public async Task Upload_requires_authentication()
    {
        var client = factory.CreateApiClient();

        using var request = MultipartRequest(OnePixelPng, "test.png", "image/png", csrf: null);
        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Authenticated_upload_returns_static_url()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var csrf = await client.GetCsrfTokenAsync();

        using var request = MultipartRequest(OnePixelPng, "test.png", "image/png", csrf);
        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var url = (await response.ReadJsonAsync()).GetProperty("url").GetString();
        Assert.StartsWith("/uploads/", url);
        Assert.EndsWith(".png", url);
    }

    [Fact]
    public async Task Non_image_upload_is_rejected()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var csrf = await client.GetCsrfTokenAsync();

        using var request = MultipartRequest("not really an image"u8.ToArray(), "notes.txt", "text/plain", csrf);
        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "invalid_image",
            (await response.ReadJsonAsync()).GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task Oversized_upload_is_rejected()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var csrf = await client.GetCsrfTokenAsync();
        var oversized = new byte[(5 * 1024 * 1024) + (512 * 1024)];

        using var request = MultipartRequest(oversized, "huge.png", "image/png", csrf);
        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "file_too_large",
            (await response.ReadJsonAsync()).GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task Uploaded_file_is_served_with_nosniff()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var csrf = await client.GetCsrfTokenAsync();

        using var request = MultipartRequest(OnePixelPng, "served.png", "image/png", csrf);
        var upload = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        var url = (await upload.ReadJsonAsync()).GetProperty("url").GetString();

        var download = await factory.CreateApiClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.True(download.Headers.Contains("X-Content-Type-Options"));
        Assert.Contains("nosniff", string.Join(",", download.Headers.GetValues("X-Content-Type-Options")));
    }
}
