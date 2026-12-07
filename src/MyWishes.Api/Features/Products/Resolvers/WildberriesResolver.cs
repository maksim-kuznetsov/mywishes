using MyWishes.Api.Features.Products.Http;

namespace MyWishes.Api.Features.Products.Resolvers;

/// <summary>
/// Резолвер Wildberries. Основной путь — страница товара: WB отдаёт её с OpenGraph
/// (og:title/og:image) только «краулерным» клиентам — так же делают превью в мессенджерах, —
/// поэтому запрос идёт с crawler User-Agent (браузерный UA получает 498 antibot). Публичное
/// card-API (<c>card.wb.ru</c>) заблокировано антиботом и оставлено резервным путём.
/// </summary>
public sealed class WildberriesResolver(HttpClient http) : IProductResolver
{
    private const int MaxBytes = 2 * 1024 * 1024;
    private static readonly TimeSpan BodyTimeout = TimeSpan.FromSeconds(5);

    // WB пускает к OG-версии страницы известные link-preview-боты; браузерный UA → 498.
    private const string CrawlerUserAgent = "WhatsApp/2.19.81 A";

    public Marketplace Marketplace => Marketplace.Wildberries;

    public string UserAgent => CrawlerUserAgent;

    public async Task<ProductInfo?> ResolveAsync(string productId, Uri source, CancellationToken ct)
    {
        // Страница по ссылке — рабочий путь (WB отдаёт OpenGraph краулерному UA).
        var fromPage = await TryPageAsync(source, ct);
        if (fromPage is not null)
        {
            return fromPage;
        }

        // Резерв: card-API принимает только числовой nm; нечисловой id пропускаем.
        return IsNumeric(productId) ? await TryCardApiAsync(productId, ct) : null;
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
            using var request = new HttpRequestMessage(HttpMethod.Get, source);
            request.Headers.TryAddWithoutValidation("User-Agent", CrawlerUserAgent);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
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
