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
        public Task<ProductInfo?> ResolveAsync(string id, Uri source, CancellationToken ct)
        {
            Calls++;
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

    private static MarketplaceResolver Build(params IProductResolver[] resolvers) =>
        new(resolvers, new MemoryCache(new MemoryCacheOptions()), NullLogger<MarketplaceResolver>.Instance);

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
}
