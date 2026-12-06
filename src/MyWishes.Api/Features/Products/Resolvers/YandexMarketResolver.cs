using MyWishes.Api.Features.Products.Http;

namespace MyWishes.Api.Features.Products.Resolvers;

/// <summary>
/// Резолвер Яндекс.Маркета: загружает страницу товара и извлекает OpenGraph/JSON-LD.
/// Captcha-заглушки и не-2xx ответы дают <c>null</c>; сетевые ошибки не пробрасываются.
/// </summary>
public sealed class YandexMarketResolver(HttpClient http) : IProductResolver
{
    private const int MaxBytes = 2 * 1024 * 1024;

    public Marketplace Marketplace => Marketplace.YandexMarket;

    public async Task<ProductInfo?> ResolveAsync(string productId, Uri source, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(source, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var html = await LimitedRead.AsStringAsync(response.Content, MaxBytes, ct);
            return OpenGraphReader.Parse(html);
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // Таймаут HttpClient — не ошибка резолвинга; реальная отмена пробрасывается.
            return null;
        }
    }
}
