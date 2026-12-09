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
        public string? LastUserAgent;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            LastUri = r.RequestUri;
            LastUserAgent = r.Headers.UserAgent.ToString();
            return Task.FromResult(responder(r));
        }
    }

    private static HttpClient Client(StubHandler handler) => new(handler);

    [Fact]
    public async Task Wildberries_fetches_page_with_crawler_ua_and_parses_opengraph()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                "<meta property=\"og:title\" content=\"Кроссовки\"><meta property=\"og:image\" content=\"https://basket-54.wbbasket.ru/x.webp\">")
        });
        var client = Client(handler);
        // Как в проде: у клиента выставлен браузерный UA — резолвер должен перекрыть его краулерным.
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
        var resolver = new WildberriesResolver(client);

        var info = await resolver.ResolveAsync("150129790", new Uri("https://www.wildberries.ru/catalog/150129790/detail.aspx"), default);

        Assert.NotNull(info);
        Assert.Equal("Кроссовки", info!.Title);
        Assert.Equal("https://basket-54.wbbasket.ru/x.webp", info.ImageUrl);
        Assert.Equal("www.wildberries.ru", handler.LastUri!.Host);
        // WB отдаёт OpenGraph только краулерным UA (браузерный → 498).
        Assert.Contains("WhatsApp", handler.LastUserAgent!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Mozilla", handler.LastUserAgent!, StringComparison.OrdinalIgnoreCase);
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
    public async Task Ozon_fetches_page_with_crawler_ua_and_parses_opengraph()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<meta property=\"og:title\" content=\"Телефон\"><meta property=\"og:image\" content=\"https://ir.ozone.ru/x.jpg\">")
        });
        var client = Client(handler);
        // Как в проде: у клиента глобальный браузерный UA — Ozon отдаёт OG только краулерному UA.
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
        var resolver = new OzonResolver(client);

        var info = await resolver.ResolveAsync("1234567890", new Uri("https://www.ozon.ru/product/x-1234567890/"), default);

        Assert.NotNull(info);
        // Ozon отдаёт OpenGraph только link-preview-боту; браузерный UA → 307/403.
        Assert.Contains("WhatsApp", handler.LastUserAgent!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Mozilla", handler.LastUserAgent!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Avito_fetches_page_with_crawler_ua_and_parses_opengraph()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<meta property=\"og:title\" content=\"Аквариум\">")
        });
        var client = Client(handler);
        // Как в проде: у клиента глобальный браузерный UA — Авито отдаёт OG только краулерному UA.
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
        var resolver = new AvitoResolver(client);

        var info = await resolver.ResolveAsync("8580821513", new Uri("https://www.avito.ru/chelyabinsk/akvarium/akvarium_dlya_rybok_malenkiy_45l_8580821513"), default);

        Assert.NotNull(info);
        Assert.Equal("Аквариум", info!.Title);
        // Авито отдаёт OpenGraph краулерному UA; браузерный → 429.
        Assert.Contains("WhatsApp", handler.LastUserAgent!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Mozilla", handler.LastUserAgent!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Avito_returns_null_on_antibot_status()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests)
        {
            Content = new StringContent("blocked")
        });
        var resolver = new AvitoResolver(Client(handler));

        Assert.Null(await resolver.ResolveAsync("1", new Uri("https://www.avito.ru/moskva/x_1"), default));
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
        var handler = new SocketsHttpHandler();
        SsrfGuard.Configure(handler);
        var guarded = new HttpClient(handler);

        await Assert.ThrowsAsync<HttpRequestException>(() => guarded.GetAsync("http://127.0.0.1/"));
    }

    // --- Extra coverage for the binding controller rulings ---

    [Fact]
    public async Task Wildberries_falls_back_to_card_api_when_page_has_no_opengraph()
    {
        var handler = new StubHandler(request => request.RequestUri!.Host.Contains("card.wb.ru", StringComparison.Ordinal)
            ? new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"data":{"products":[{"name":"Кроссовки Nike","id":150129790,"sizes":[{"price":{"product":4999000}}]}]}}""")
            }
            : new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<html>no opengraph here</html>")
            });
        var resolver = new WildberriesResolver(Client(handler));

        var info = await resolver.ResolveAsync("150129790", new Uri("https://www.wildberries.ru/catalog/150129790/detail.aspx"), default);

        Assert.NotNull(info);
        Assert.Equal(49990m, info!.Price);
    }

    [Fact]
    public async Task Wildberries_skips_card_api_for_non_numeric_id()
    {
        var cardCalls = 0;
        var handler = new StubHandler(request =>
        {
            if (request.RequestUri!.Host.Contains("card.wb.ru", StringComparison.Ordinal))
            {
                cardCalls++;
            }

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>no opengraph here</html>") };
        });
        var resolver = new WildberriesResolver(Client(handler));

        var info = await resolver.ResolveAsync("abc", new Uri("https://www.wildberries.ru/catalog/1/detail.aspx"), default);

        Assert.Null(info);
        Assert.Equal(0, cardCalls);
    }

    [Fact]
    public async Task Yandex_parses_opengraph_from_product_page()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<meta property=\"og:title\" content=\"Пылесос\">")
        });
        var client = Client(handler);
        // Как в проде: у клиента глобальный браузерный UA — Маркет отдаёт OG только краулерному UA.
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
        var resolver = new YandexMarketResolver(client);

        var info = await resolver.ResolveAsync("1728212345", new Uri("https://market.yandex.ru/product--pylesos/1728212345"), default);

        Assert.NotNull(info);
        Assert.Equal("Пылесос", info!.Title);
        // Маркет пускает к OpenGraph только link-preview-бота; браузерный UA → SmartCaptcha.
        Assert.Contains("TelegramBot", handler.LastUserAgent!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Mozilla", handler.LastUserAgent!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Yandex_follows_product_redirect_to_card_page()
    {
        const string productUrl = "https://market.yandex.ru/product--pylesos/1728212345";
        const string cardUrl = "https://market.yandex.ru/card/pylesos/0?productId=1728212345";
        var handler = new StubHandler(request => request.RequestUri!.AbsoluteUri == productUrl
            ? new HttpResponseMessage(HttpStatusCode.Found)
            {
                Headers = { Location = new Uri(cardUrl) }
            }
            : new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<meta property=\"og:title\" content=\"Пылесос\">")
            });
        var resolver = new YandexMarketResolver(Client(handler));

        var info = await resolver.ResolveAsync("1728212345", new Uri(productUrl), default);

        Assert.NotNull(info);
        Assert.Equal("Пылесос", info!.Title);
        Assert.Equal(cardUrl, handler.LastUri!.AbsoluteUri);
    }

    [Fact]
    public async Task Yandex_does_not_follow_redirect_off_the_allowlist()
    {
        const string productUrl = "https://market.yandex.ru/product--pylesos/1728212345";
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Found)
        {
            Headers = { Location = new Uri("https://evil.example.com/steal") }
        });
        var resolver = new YandexMarketResolver(Client(handler));

        var info = await resolver.ResolveAsync("1728212345", new Uri(productUrl), default);

        Assert.Null(info);
        // Ушли только на исходный хост; за allowlist не ходили.
        Assert.Equal(productUrl, handler.LastUri!.AbsoluteUri);
    }

    [Fact]
    public void Resolvers_report_their_marketplace()
    {
        var http = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.Equal(Marketplace.Wildberries, new WildberriesResolver(http).Marketplace);
        Assert.Equal(Marketplace.Ozon, new OzonResolver(http).Marketplace);
        Assert.Equal(Marketplace.YandexMarket, new YandexMarketResolver(http).Marketplace);
        Assert.Equal(Marketplace.Avito, new AvitoResolver(http).Marketplace);
    }

    [Fact]
    public async Task LimitedRead_caps_the_body_at_max_bytes()
    {
        var content = new StringContent(new string('a', 100));
        var result = await LimitedRead.AsStringAsync(content, 10, default);
        Assert.Equal(10, result.Length);
    }
}
