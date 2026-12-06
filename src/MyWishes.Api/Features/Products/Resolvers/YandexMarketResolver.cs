using MyWishes.Api.Features.Products.Http;

namespace MyWishes.Api.Features.Products.Resolvers;

/// <summary>
/// Резолвер Яндекс.Маркета: загружает страницу товара и извлекает OpenGraph/JSON-LD.
/// Captcha-заглушки и не-2xx ответы дают <c>null</c>; сетевые ошибки не пробрасываются.
/// </summary>
public sealed class YandexMarketResolver(HttpClient http) : IProductResolver
{
    private const int MaxBytes = 2 * 1024 * 1024;
    private static readonly TimeSpan BodyTimeout = TimeSpan.FromSeconds(5);

    public Marketplace Marketplace => Marketplace.YandexMarket;

    public async Task<ProductInfo?> ResolveAsync(string productId, Uri source, CancellationToken ct)
    {
        // HttpClient.Timeout с ResponseHeadersRead покрывает только заголовки; связываем
        // таймаут с чтением тела, чтобы зависший ответ не держал запрос.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(BodyTimeout);
        var token = timeout.Token;

        try
        {
            using var response = await http.GetAsync(source, HttpCompletionOption.ResponseHeadersRead, token);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var html = await LimitedRead.AsStringAsync(response.Content, MaxBytes, token);
            return OpenGraphReader.Parse(html);
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // Таймаут (HttpClient или linked-CTS) — не ошибка резолвинга; реальная отмена пробрасывается.
            return null;
        }
    }
}
