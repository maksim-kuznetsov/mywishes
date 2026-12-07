using System.Net;
using MyWishes.Api.Features.Products.Http;

namespace MyWishes.Api.Features.Products.Resolvers;

/// <summary>
/// Резолвер Яндекс.Маркета: загружает страницу товара и извлекает OpenGraph/JSON-LD.
/// Маркет отдаёт OpenGraph только link-preview-ботам (браузерный UA → SmartCaptcha),
/// а старый формат ссылки <c>/product--{slug}/{id}</c> редиректит на <c>/card/…</c>,
/// поэтому запрос идёт с crawler User-Agent и один редирект проходится вручную
/// (авто-редиректы в клиенте выключены ради SSRF). Не-2xx, капча и сетевые ошибки → <c>null</c>.
/// </summary>
public sealed class YandexMarketResolver(HttpClient http) : IProductResolver
{
    private const int MaxBytes = 2 * 1024 * 1024;
    private static readonly TimeSpan BodyTimeout = TimeSpan.FromSeconds(5);

    // Маркет пускает к OG-версии страницы link-preview-бота; иначе — SmartCaptcha.
    private const string CrawlerUserAgent = "TelegramBot (like TwitterBot)";

    public Marketplace Marketplace => Marketplace.YandexMarket;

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
            var html = await FetchHtmlAsync(source, token);
            return html is null ? null : OpenGraphReader.Parse(html);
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

    private async Task<string?> FetchHtmlAsync(Uri source, CancellationToken token)
    {
        using var response = await SendAsync(source, token);

        // /product--{slug}/{id} редиректит на /card/… — проходим один хоп. Хост из Location
        // повторно проверяем по allowlist: иначе редирект увёл бы за его пределы.
        if (IsRedirect(response.StatusCode) && response.Headers.Location is { } location)
        {
            var target = ResolveRedirect(source, location);
            if (target is null)
            {
                return null;
            }

            using var redirected = await SendAsync(target, token);
            return await ReadBodyAsync(redirected, token);
        }

        return await ReadBodyAsync(response, token);
    }

    private async Task<HttpResponseMessage> SendAsync(Uri uri, CancellationToken token)
    {
        // UA задаётся на запрос, чтобы перекрыть глобальный браузерный UA клиента.
        // await обязателен: без него using успел бы освободить запрос до отправки.
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.TryAddWithoutValidation("User-Agent", CrawlerUserAgent);
        return await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
    }

    private static async Task<string?> ReadBodyAsync(HttpResponseMessage response, CancellationToken token)
    {
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        return await LimitedRead.AsStringAsync(response.Content, MaxBytes, token);
    }

    private static bool IsRedirect(HttpStatusCode status) => (int)status is >= 300 and < 400;

    private static Uri? ResolveRedirect(Uri source, Uri location)
    {
        var target = location.IsAbsoluteUri ? location : new Uri(source, location);
        return target.Scheme == Uri.UriSchemeHttps && MarketplaceHosts.IsAllowedHost(target.Host)
            ? target
            : null;
    }
}
