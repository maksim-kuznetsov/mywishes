namespace MyWishes.Api.Features.Products;

/// <summary>
/// Нормализованные данные о товаре, собранные из страницы маркетплейса или его API.
/// Любое поле может быть <c>null</c>, если источник его не предоставил.
/// </summary>
public sealed record ProductInfo(string? Title, string? ImageUrl, decimal? Price, string? Currency);
