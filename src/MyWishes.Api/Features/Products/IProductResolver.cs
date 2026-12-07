namespace MyWishes.Api.Features.Products;

/// <summary>
/// Разрешает данные о товаре по id и ссылке-источнику для конкретного маркетплейса.
/// Реализации не бросают <see cref="HttpRequestException"/>/<see cref="TaskCanceledException"/>:
/// при любой сетевой ошибке или отсутствии данных возвращается <c>null</c>.
/// </summary>
public interface IProductResolver
{
    /// <summary>Маркетплейс, который обслуживает эта реализация.</summary>
    Marketplace Marketplace { get; }

    /// <summary>Краулерный User-Agent, которым рынкет отдаёт контент (и картинку товара).</summary>
    string UserAgent { get; }

    /// <summary>
    /// Загружает и разбирает данные о товаре. Возвращает <c>null</c>, если данные
    /// получить не удалось (captcha, не-2xx, отсутствие метаданных, сеть).
    /// </summary>
    Task<ProductInfo?> ResolveAsync(string productId, Uri source, CancellationToken ct);
}
