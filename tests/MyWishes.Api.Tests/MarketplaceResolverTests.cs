using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using MyWishes.Api.Features.Products;

namespace MyWishes.Api.Tests;

public class MarketplaceResolverTests
{
    private sealed class FakeResolver(Marketplace marketplace, Func<ProductInfo?> produce) : IProductResolver
    {
        public Marketplace Marketplace => marketplace;
        public string UserAgent => "test";
        public int Calls;
        public Uri? LastSource;
        public Task<ProductInfo?> ResolveAsync(string id, Uri source, CancellationToken ct)
        {
            Calls++;
            LastSource = source;
            return Task.FromResult(produce());
        }
    }

    private sealed class CancellingResolver(Marketplace marketplace) : IProductResolver
    {
        public Marketplace Marketplace => marketplace;
        public string UserAgent => "test";

        public Task<ProductInfo?> ResolveAsync(string id, Uri source, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            throw new OperationCanceledException(ct);
        }
    }

    private sealed class FakeImageStore : IProductImageStore
    {
        public string? Result { get; set; }
        public Exception? Throw { get; set; }
        public bool Called { get; private set; }
        public Uri? LastUri { get; private set; }
        public string? LastUserAgent { get; private set; }

        public Task<string?> RehostAsync(Uri imageUrl, string userAgent, CancellationToken ct)
        {
            Called = true;
            LastUri = imageUrl;
            LastUserAgent = userAgent;
            if (Throw is not null)
            {
                throw Throw;
            }

            return Task.FromResult(Result);
        }
    }

    private static MarketplaceResolver Build(IProductImageStore store, params IProductResolver[] resolvers) =>
        new(resolvers, new MemoryCache(new MemoryCacheOptions()), store, NullLogger<MarketplaceResolver>.Instance);

    private static MarketplaceResolver Build(params IProductResolver[] resolvers) =>
        Build(new FakeImageStore(), resolvers);

    [Fact]
    public async Task Picks_resolver_by_marketplace_and_sets_provider()
    {
        var wb = new FakeResolver(Marketplace.Wildberries, () => new ProductInfo("Krossovki", "https://x/1.webp", 49990m, "RUB"));
        var resolver = Build(wb);

        var result = await resolver.ResolveAsync(Marketplace.Wildberries, "1", new Uri("https://www.wildberries.ru/catalog/1/detail.aspx"), default);

        Assert.True(result.Resolved);
        Assert.Equal("wildberries", result.Provider);
        Assert.Equal("Krossovki", result.Title);
        Assert.Equal(49990m, result.Price);
    }

    [Fact]
    public async Task Failure_maps_to_resolved_false_with_all_nulls()
    {
        var ozon = new FakeResolver(Marketplace.Ozon, () => null);
        var result = await Build(ozon).ResolveAsync(Marketplace.Ozon, "1", new Uri("https://www.ozon.ru/product/x-1/"), default);

        Assert.False(result.Resolved);
        Assert.Equal("ozon", result.Provider);
        Assert.Null(result.Title);
        Assert.Null(result.Price);
        Assert.Null(result.Currency);
    }

    [Fact]
    public async Task Clamps_long_title_and_drops_long_image()
    {
        var longTitle = new string('a', 350);
        var longImage = "https://x/" + new string('b', 1200);
        var ozon = new FakeResolver(Marketplace.Ozon, () => new ProductInfo(longTitle, longImage, null, null));

        var result = await Build(ozon).ResolveAsync(Marketplace.Ozon, "1", new Uri("https://www.ozon.ru/product/x-1/"), default);

        Assert.Equal(300, result.Title!.Length);
        Assert.Null(result.ImageUrl);
    }

    [Fact]
    public async Task Caches_result_within_ttl()
    {
        var wb = new FakeResolver(Marketplace.Wildberries, () => new ProductInfo("T", null, 1m, "RUB"));
        var resolver = Build(wb);
        var uri = new Uri("https://www.wildberries.ru/catalog/1/detail.aspx");

        await resolver.ResolveAsync(Marketplace.Wildberries, "1", uri, default);
        await resolver.ResolveAsync(Marketplace.Wildberries, "1", uri, default);

        Assert.Equal(1, wb.Calls);
    }

    [Fact]
    public async Task Fetches_canonical_host_for_mobile_source()
    {
        var avito = new FakeResolver(Marketplace.Avito, () => new ProductInfo("T", null, 1m, "RUB"));
        var resolver = Build(avito);

        await resolver.ResolveAsync(Marketplace.Avito, "1", new Uri("https://m.avito.ru/moskva/x_1"), default);

        Assert.Equal("www.avito.ru", avito.LastSource!.Host);
    }

    [Fact]
    public async Task Mobile_and_desktop_urls_share_cache()
    {
        var avito = new FakeResolver(Marketplace.Avito, () => new ProductInfo("T", null, 1m, "RUB"));
        var resolver = Build(avito);

        await resolver.ResolveAsync(Marketplace.Avito, "1", new Uri("https://m.avito.ru/moskva/x_1"), default);
        await resolver.ResolveAsync(Marketplace.Avito, "1", new Uri("https://www.avito.ru/moskva/x_1"), default);

        Assert.Equal(1, avito.Calls);
    }

    [Fact]
    public async Task Different_source_urls_with_same_product_id_do_not_share_cache()
    {
        // Ozon short links both parse to productId "0" (last digit group). Distinct source
        // URLs must not collide in the cache, or one product's data is served for another.
        var ozon = new FakeResolver(Marketplace.Ozon, () => new ProductInfo("T", null, 1m, "RUB"));
        var resolver = Build(ozon);

        await resolver.ResolveAsync(Marketplace.Ozon, "0", new Uri("https://ozon.ru/t/9ic0TPk"), default);
        await resolver.ResolveAsync(Marketplace.Ozon, "0", new Uri("https://ozon.ru/t/Abc0"), default);

        Assert.Equal(2, ozon.Calls);
    }

    [Fact]
    public async Task Missing_resolver_for_marketplace_returns_resolved_false()
    {
        var result = await Build().ResolveAsync(Marketplace.Ozon, "1", new Uri("https://www.ozon.ru/product/x-1/"), default);
        Assert.False(result.Resolved);
    }

    [Fact]
    public async Task Caller_cancellation_is_rethrown_and_not_cached_as_failure()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var resolver = Build(new CancellingResolver(Marketplace.Ozon));

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => resolver.ResolveAsync(Marketplace.Ozon, "1", new Uri("https://www.ozon.ru/product/x-1/"), cts.Token));
    }

    [Fact]
    public async Task Rehosts_image_on_allowlisted_host()
    {
        var store = new FakeImageStore { Result = "/uploads/2026/12/a.jpg" };
        var ozon = new FakeResolver(Marketplace.Ozon, () => new ProductInfo("T", "https://www.ozon.ru/og-image/1/x.jpg", null, null));
        var resolver = Build(store, ozon);

        var result = await resolver.ResolveAsync(Marketplace.Ozon, "1", new Uri("https://www.ozon.ru/product/x-1/"), default);

        Assert.Equal("/uploads/2026/12/a.jpg", result.ImageUrl);
        Assert.Equal(new Uri("https://www.ozon.ru/og-image/1/x.jpg"), store.LastUri);
        Assert.Equal("test", store.LastUserAgent);
    }

    [Fact]
    public async Task Rehosts_avito_image_on_allowlisted_host()
    {
        var store = new FakeImageStore { Result = "/uploads/2026/12/a.jpg" };
        var avito = new FakeResolver(Marketplace.Avito, () => new ProductInfo("T", "https://www.avito.ru/img/share/auto/1", null, null));
        var resolver = Build(store, avito);

        var result = await resolver.ResolveAsync(Marketplace.Avito, "1", new Uri("https://www.avito.ru/moskva/x_1"), default);

        Assert.Equal("/uploads/2026/12/a.jpg", result.ImageUrl);
        Assert.True(store.Called);
    }

    [Fact]
    public async Task Keeps_external_image_on_non_allowlisted_host()
    {
        var store = new FakeImageStore { Result = "/uploads/nope.jpg" };
        var wb = new FakeResolver(Marketplace.Wildberries, () => new ProductInfo("T", "https://basket-43.wbbasket.ru/vol/x.webp", null, null));
        var resolver = Build(store, wb);

        var result = await resolver.ResolveAsync(Marketplace.Wildberries, "1", new Uri("https://www.wildberries.ru/catalog/1/detail.aspx"), default);

        Assert.Equal("https://basket-43.wbbasket.ru/vol/x.webp", result.ImageUrl);
        Assert.False(store.Called);
    }

    [Fact]
    public async Task Keeps_original_image_when_rehost_returns_null()
    {
        var store = new FakeImageStore { Result = null };
        var ozon = new FakeResolver(Marketplace.Ozon, () => new ProductInfo("T", "https://www.ozon.ru/og-image/1/x.jpg", null, null));
        var resolver = Build(store, ozon);

        var result = await resolver.ResolveAsync(Marketplace.Ozon, "1", new Uri("https://www.ozon.ru/product/x-1/"), default);

        Assert.Equal("https://www.ozon.ru/og-image/1/x.jpg", result.ImageUrl);
    }

    [Fact]
    public async Task Returns_original_image_when_store_throws()
    {
        var store = new FakeImageStore { Throw = new InvalidOperationException("boom") };
        var ozon = new FakeResolver(Marketplace.Ozon, () => new ProductInfo("T", "https://www.ozon.ru/og-image/1/x.jpg", null, null));
        var resolver = Build(store, ozon);

        var result = await resolver.ResolveAsync(Marketplace.Ozon, "1", new Uri("https://www.ozon.ru/product/x-1/"), default);

        Assert.Equal("https://www.ozon.ru/og-image/1/x.jpg", result.ImageUrl);
        Assert.True(result.Resolved);
    }

    [Fact]
    public async Task Keeps_relative_image_untouched()
    {
        var store = new FakeImageStore { Result = "/uploads/nope.jpg" };
        var ozon = new FakeResolver(Marketplace.Ozon, () => new ProductInfo("T", "/relative.jpg", null, null));
        var resolver = Build(store, ozon);

        var result = await resolver.ResolveAsync(Marketplace.Ozon, "1", new Uri("https://www.ozon.ru/product/x-1/"), default);

        Assert.Equal("/relative.jpg", result.ImageUrl);
        Assert.False(store.Called);
    }
}
