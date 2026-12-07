using MyWishes.Api.Features.Products.Http;
using MyWishes.Api.Features.Uploads;

namespace MyWishes.Api.Features.Products;

/// <summary>
/// Пере-хостинг картинки товара: скачивает внешний URL клиентом <c>"products"</c>
/// (SSRF-защита, таймауты) под краулерным UA рынкета и кладёт файл в
/// <c>storage/uploads/{yyyy}/{MM}</c> (как <see cref="Uploads.UploadEndpoints"/>),
/// возвращая путь <c>/uploads/…</c>. Любая неудача — <c>null</c>.
/// </summary>
public sealed class ProductImageStore(IHttpClientFactory httpFactory, IWebHostEnvironment environment)
    : IProductImageStore
{
    private const int MaxBytes = 5 * 1024 * 1024;
    private static readonly TimeSpan BodyTimeout = TimeSpan.FromSeconds(5);

    public async Task<string?> RehostAsync(Uri imageUrl, string userAgent, CancellationToken ct)
    {
        // HttpClient.Timeout с ResponseHeadersRead покрывает только заголовки; связываем
        // таймаут с чтением тела, чтобы зависший ответ не держал запрос.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(BodyTimeout);
        var token = timeout.Token;

        try
        {
            var http = httpFactory.CreateClient("products");
            using var request = new HttpRequestMessage(HttpMethod.Get, imageUrl);
            request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var bytes = await LimitedRead.AsBytesAsync(response.Content, MaxBytes, token);
            if (bytes is null || !ImageSignature.TryDetectExtension(bytes, out var extension))
            {
                return null;
            }

            var now = DateTimeOffset.UtcNow;
            var folder = Path.Combine(environment.ContentRootPath, "storage", "uploads", $"{now:yyyy}", $"{now:MM}");
            Directory.CreateDirectory(folder);

            var fileName = $"{Guid.NewGuid():N}{extension}";
            await File.WriteAllBytesAsync(Path.Combine(folder, fileName), bytes, token);

            return $"/uploads/{now:yyyy}/{now:MM}/{fileName}";
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (IOException)
        {
            // Обрыв на середине тела (HttpIOException) или сбой записи файла — не ошибка разбора.
            return null;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // Таймаут — не ошибка резолвинга; реальная отмена вызывающей стороны пробрасывается.
            return null;
        }
    }
}
