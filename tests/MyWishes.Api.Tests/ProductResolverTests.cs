using System.Net;
using MyWishes.Api.Features.Products;
using MyWishes.Api.Features.Products.Http;
using MyWishes.Api.Features.Products.Resolvers;

namespace MyWishes.Api.Tests;

public class ProductResolverTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public Uri? LastUri;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            LastUri = r.RequestUri;
            return Task.FromResult(responder(r));
        }
    }

    private static HttpClient Client(StubHandler handler) => new(handler);

    [Fact]
    public async Task Wildberries_hits_card_api_and_parses()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"data":{"products":[{"name":"Кроссовки Nike","id":150129790,"sizes":[{"price":{"product":4999000}}]}]}}""")
        });
        var resolver = new WildberriesResolver(Client(handler));

        var info = await resolver.ResolveAsync("150129790", new Uri("https://www.wildberries.ru/catalog/150129790/detail.aspx"), default);

        Assert.NotNull(info);
        Assert.Equal(49990m, info!.Price);
        Assert.Contains("card.wb.ru", handler.LastUri!.Host);
    }

    [Fact]
    public async Task Ozon_parses_opengraph_from_product_page()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<meta property=\"og:title\" content=\"Телефон\"><meta property=\"og:image\" content=\"https://ir.ozone.ru/x.jpg\">")
        });
        var resolver = new OzonResolver(Client(handler));

        var info = await resolver.ResolveAsync("1234567890", new Uri("https://www.ozon.ru/product/x-1234567890/"), default);

        Assert.NotNull(info);
        Assert.Equal("Телефон", info!.Title);
    }

    [Fact]
    public async Task Adapter_returns_null_on_captcha_status()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden)
        {
            Content = new StringContent("blocked")
        });
        var resolver = new OzonResolver(Client(handler));
        Assert.Null(await resolver.ResolveAsync("1", new Uri("https://www.ozon.ru/product/x-1/"), default));
    }

    [Fact]
    public async Task Ssrf_guard_blocks_loopback_host()
    {
        var inner = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var guarded = new HttpClient(new SsrfGuardHandler { InnerHandler = inner });
        await Assert.ThrowsAsync<HttpRequestException>(() => guarded.GetAsync("http://127.0.0.1/"));
    }

    // --- Extra coverage for the binding controller rulings ---

    [Fact]
    public async Task Wildberries_falls_back_to_opengraph_when_card_api_fails()
    {
        var handler = new StubHandler(request => request.RequestUri!.Host.Contains("card.wb.ru", StringComparison.Ordinal)
            ? new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("nope") }
            : new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<meta property=\"og:title\" content=\"Кроссовки\">")
            });
        var resolver = new WildberriesResolver(Client(handler));

        var info = await resolver.ResolveAsync("150129790", new Uri("https://www.wildberries.ru/catalog/150129790/detail.aspx"), default);

        Assert.NotNull(info);
        Assert.Equal("Кроссовки", info!.Title);
    }

    [Fact]
    public async Task Wildberries_returns_null_for_non_numeric_id_without_calling_network()
    {
        var handler = new StubHandler(_ => throw new InvalidOperationException("network must not be used"));
        var resolver = new WildberriesResolver(Client(handler));

        Assert.Null(await resolver.ResolveAsync("abc", new Uri("https://www.wildberries.ru/catalog/150129790/detail.aspx"), default));
        Assert.Null(handler.LastUri);
    }

    [Fact]
    public async Task Yandex_parses_opengraph_from_product_page()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<meta property=\"og:title\" content=\"Пылесос\">")
        });
        var resolver = new YandexMarketResolver(Client(handler));

        var info = await resolver.ResolveAsync("1728212345", new Uri("https://market.yandex.ru/product--pylesos/1728212345"), default);

        Assert.NotNull(info);
        Assert.Equal("Пылесос", info!.Title);
    }

    [Fact]
    public void Resolvers_report_their_marketplace()
    {
        var http = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.Equal(Marketplace.Wildberries, new WildberriesResolver(http).Marketplace);
        Assert.Equal(Marketplace.Ozon, new OzonResolver(http).Marketplace);
        Assert.Equal(Marketplace.YandexMarket, new YandexMarketResolver(http).Marketplace);
    }

    [Fact]
    public async Task LimitedRead_caps_the_body_at_max_bytes()
    {
        var content = new StringContent(new string('a', 100));
        var result = await LimitedRead.AsStringAsync(content, 10, default);
        Assert.Equal(10, result.Length);
    }
}
