namespace MyWishes.Api.Features.Products;

/// <summary>Скачивает внешнюю картинку товара и складывает её в наше хранилище.</summary>
public interface IProductImageStore
{
    /// <summary>
    /// Скачивает <paramref name="imageUrl"/> под указанным <paramref name="userAgent"/> и
    /// возвращает локальный путь <c>/uploads/…</c>, либо <c>null</c>, если не удалось
    /// (не-2xx, не картинка, перелимит, сеть).
    /// </summary>
    Task<string?> RehostAsync(Uri imageUrl, string userAgent, CancellationToken ct);
}
