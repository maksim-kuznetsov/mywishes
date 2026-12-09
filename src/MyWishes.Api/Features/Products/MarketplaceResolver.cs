using Microsoft.Extensions.Caching.Memory;

namespace MyWishes.Api.Features.Products;

/// <summary>
/// Оркестратор резолвинга товара: выбирает подходящий <see cref="IProductResolver"/> по
/// маркетплейсу, приводит данные к лимитам формы и кэширует результат в памяти.
/// Успехи и неудачи кэшируются одинаково (TTL 10 минут), чтобы не долбить маркетплейсы.
/// </summary>
public sealed class MarketplaceResolver(
    IEnumerable<IProductResolver> resolvers,
    IMemoryCache cache,
    IProductImageStore imageStore,
    ILogger<MarketplaceResolver> logger)
{
    private const int MaxTitleLength = 300;
    private const int MaxImageUrlLength = 1000;
    private const string DefaultCurrency = "RUB";

    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Возвращает данные о товаре для указанного маркетплейса. Никогда не бросает исключений
    /// резолвера: при отсутствии адаптера, его ошибке или <c>null</c> возвращается
    /// <see cref="ResolvedProductResponse"/> с <c>Resolved=false</c> и пустыми полями.
    /// </summary>
    public async Task<ResolvedProductResponse> ResolveAsync(
        Marketplace marketplace,
        string productId,
        Uri source,
        CancellationToken ct)
    {
        // Мобильные/apex-хосты редиректят, а резолверы редиректы не проходят — фетчим канонический хост.
        source = MarketplaceHosts.Canonicalize(source, marketplace);

        // Ключ — нормализованный source URL, а не productId: у коротких ссылок Ozon
        // (/t/{code}) id общего вида, и разные ссылки давали бы коллизии (§5.3).
        var cacheKey = $"{marketplace}:{source.AbsoluteUri}";
        if (cache.TryGetValue(cacheKey, out ResolvedProductResponse? cached) && cached is not null)
        {
            return cached;
        }

        var response = await ProduceAsync(marketplace, productId, source, ct);
        cache.Set(cacheKey, response, CacheTtl);
        return response;
    }

    private async Task<ResolvedProductResponse> ProduceAsync(
        Marketplace marketplace,
        string productId,
        Uri source,
        CancellationToken ct)
    {
        var provider = marketplace.ToProvider();

        var resolver = resolvers.FirstOrDefault(r => r.Marketplace == marketplace);
        if (resolver is null)
        {
            logger.LogWarning("No product resolver registered for marketplace {Marketplace}.", marketplace);
            return new ResolvedProductResponse(provider, false, null, null, null, null);
        }

        ProductInfo? info;
        try
        {
            info = await resolver.ResolveAsync(productId, source, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Реальная отмена вызывающей стороны не является ошибкой резолвинга.
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Product resolver {Provider} threw for {ProductId}.", provider, productId);
            info = null;
        }

        if (info is null)
        {
            return new ResolvedProductResponse(provider, false, null, null, null, null);
        }

        var title = Clamp(info.Title, MaxTitleLength);
        var imageUrl = DropIfLonger(await RehostImageAsync(info.ImageUrl, resolver.UserAgent, ct), MaxImageUrlLength);
        var price = info.Price;
        var currency = price is null ? null : info.Currency ?? DefaultCurrency;
        var resolved = title is not null || imageUrl is not null || price is not null;

        return new ResolvedProductResponse(provider, resolved, title, imageUrl, price, currency);
    }

    // Хост картинки в allowlist = защищённый домен рынкета (Ozon og-image отдаётся только
    // краулерному UA); публичные CDN (WB/Яндекс) в списке и остаются внешним URL.
    private async Task<string?> RehostImageAsync(string? imageUrl, string userAgent, CancellationToken ct)
    {
        if (imageUrl is null || !Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri))
        {
            return imageUrl;
        }

        if ((uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || !MarketplaceHosts.IsAllowedHost(uri.Host))
        {
            return imageUrl;
        }

        try
        {
            return await imageStore.RehostAsync(uri, userAgent, ct) ?? imageUrl;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Пере-хостинг — best-effort: любая ошибка не должна ломать разбор (спека §2).
            return imageUrl;
        }
    }

    private static string? Clamp(string? value, int maxLength) =>
        value is not null && value.Length > maxLength ? value[..maxLength] : value;

    private static string? DropIfLonger(string? value, int maxLength) =>
        value is not null && value.Length > maxLength ? null : value;
}
