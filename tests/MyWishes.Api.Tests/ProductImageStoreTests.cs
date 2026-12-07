using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using MyWishes.Api.Features.Products;

namespace MyWishes.Api.Tests;

public class ProductImageStoreTests : IDisposable
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];

    private readonly string _root = Path.Combine(Path.GetTempPath(), "mywishes-img-" + Guid.NewGuid().ToString("N"));

    private sealed class StubHandler(Func<HttpResponseMessage> respond) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            return await Task.FromResult(respond());
        }
    }

    private sealed class StubFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler);
    }

    private sealed class FakeEnvironment(string root) : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "test";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = root;
        public string EnvironmentName { get; set; } = "test";
        public string ContentRootPath { get; set; } = root;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private ProductImageStore Build(Func<HttpResponseMessage> respond, out StubHandler handler)
    {
        handler = new StubHandler(respond);
        return new ProductImageStore(new StubFactory(handler), new FakeEnvironment(_root));
    }

    private static HttpResponseMessage Response(HttpStatusCode status, byte[] body) =>
        new(status) { Content = new ByteArrayContent(body) };

    private static readonly Uri ImageUrl = new("https://www.ozon.ru/og-image/1/x.jpg");

    [Fact]
    public async Task Stores_downloaded_image_and_returns_upload_path()
    {
        var store = Build(() => Response(HttpStatusCode.OK, Jpeg), out var handler);

        var result = await store.RehostAsync(ImageUrl, "test-crawler/1.0", default);

        Assert.NotNull(result);
        Assert.StartsWith("/uploads/", result);
        Assert.True(handler.LastRequest!.Headers.TryGetValues("User-Agent", out var ua));
        Assert.Contains("test-crawler/1.0", ua);

        var relative = result!["/uploads/".Length..].Replace('/', Path.DirectorySeparatorChar);
        var file = Path.Combine(_root, "storage", "uploads", relative);
        Assert.True(File.Exists(file));
    }

    [Fact]
    public async Task Returns_null_on_non_success()
    {
        var store = Build(() => Response(HttpStatusCode.Forbidden, []), out _);
        Assert.Null(await store.RehostAsync(ImageUrl, "ua", default));
    }

    [Fact]
    public async Task Returns_null_when_download_throws_io_error()
    {
        var store = Build(() => throw new IOException("mid-stream"), out _);
        Assert.Null(await store.RehostAsync(ImageUrl, "ua", default));
    }

    [Fact]
    public async Task Returns_null_when_body_is_not_an_image()
    {
        var store = Build(() => Response(HttpStatusCode.OK, "<html>"u8.ToArray()), out _);
        Assert.Null(await store.RehostAsync(ImageUrl, "ua", default));
    }

    [Fact]
    public async Task Returns_null_when_body_exceeds_limit()
    {
        var store = Build(() => Response(HttpStatusCode.OK, new byte[5 * 1024 * 1024 + 1]), out _);
        Assert.Null(await store.RehostAsync(ImageUrl, "ua", default));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
