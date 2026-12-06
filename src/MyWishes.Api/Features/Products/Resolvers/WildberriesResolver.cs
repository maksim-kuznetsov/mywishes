using MyWishes.Api.Features.Products.Http;

namespace MyWishes.Api.Features.Products.Resolvers;

/// <summary>
/// Резолвер Wildberries: сначала пробует публичное card-API (<c>card.wb.ru</c>) по цифровому
/// id, при неудаче падает обратно на разбор HTML страницы-источника (OpenGraph/JSON-LD).
/// </summary>
public sealed class WildberriesResolver(HttpClient http) : IProductResolver
{
    private const int MaxBytes = 2 * 1024 * 1024;
    private static readonly TimeSpan BodyTimeout = TimeSpan.FromSeconds(5);

    public Marketplace Marketplace => Marketplace.Wildberries;

    public async Task<ProductInfo?> ResolveAsync(string productId, Uri source, CancellationToken ct)
    {
        // card-API принимает только числовой nm; нечисловой id — сразу null.
        if (!IsNumeric(productId))
        {
            return null;
        }

        var fromApi = await TryCardApiAsync(productId, ct);
        if (fromApi is not null)
        {
            return fromApi;
        }

        return await TryPageAsync(source, ct);
    }

    private async Task<ProductInfo?> TryCardApiAsync(string productId, CancellationToken ct)
    {
        var uri = new Uri(
            $"https://card.wb.ru/cards/v2/detail?appType=1&curr=rub&spp=30&dest=-1257786&nm={productId}");

        // HttpClient.Timeout с ResponseHeadersRead покрывает только заголовки; связываем
        // таймаут с чтением тела, чтобы зависший ответ не держал запрос.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(BodyTimeout);
        var token = timeout.Token;

        try
        {
            using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var json = await LimitedRead.AsStringAsync(response.Content, MaxBytes, token);
            return WildberriesParser.Parse(json);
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

    private async Task<ProductInfo?> TryPageAsync(Uri source, CancellationToken ct)
    {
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

    private static bool IsNumeric(string value) =>
        value.Length > 0 && value.All(char.IsAsciiDigit);
}
