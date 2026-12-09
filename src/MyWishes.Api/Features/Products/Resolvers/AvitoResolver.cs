using MyWishes.Api.Features.Products.Http;

namespace MyWishes.Api.Features.Products.Resolvers;

/// <summary>
/// Резолвер Авито: загружает страницу объявления и извлекает OpenGraph/JSON-LD.
/// Авито отдаёт OpenGraph и JSON-LD только «краулерным» клиентам (как превью в
/// мессенджерах) — браузерный UA получает 429 (антибот-страница), поэтому запрос
/// идёт с crawler User-Agent. Не-2xx и капча дают <c>null</c>; сетевые ошибки не
/// пробрасываются.
/// </summary>
public sealed class AvitoResolver(HttpClient http) : IProductResolver
{
    private const int MaxBytes = 2 * 1024 * 1024;
    private static readonly TimeSpan BodyTimeout = TimeSpan.FromSeconds(5);

    // Авито пускает к OG-версии страницы link-preview-бота; браузерный UA → 429.
    private const string CrawlerUserAgent = "WhatsApp/2.23.20.0";

    public Marketplace Marketplace => Marketplace.Avito;

    public string UserAgent => CrawlerUserAgent;

    public async Task<ProductInfo?> ResolveAsync(string productId, Uri source, CancellationToken ct)
    {
        // HttpClient.Timeout с ResponseHeadersRead покрывает только заголовки; связываем
        // таймаут с чтением тела, чтобы зависший ответ не держал запрос.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(BodyTimeout);
        var token = timeout.Token;

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, source);
            // UA задаётся на запрос, чтобы перекрыть глобальный браузерный UA клиента.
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
}
