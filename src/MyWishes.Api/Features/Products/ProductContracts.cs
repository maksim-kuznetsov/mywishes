namespace MyWishes.Api.Features.Products;

/// <summary>
/// Результат работы <see cref="MarketplaceResolver"/> — нормализованные и проверенные
/// данные, готовые к записи в желание. При любой неудаче <see cref="Resolved"/> = <c>false</c>,
/// а все поля данных равны <c>null</c>; <see cref="Provider"/> при этом всегда заполнен.
/// </summary>
public sealed record ResolvedProductResponse(
    string? Provider,
    bool Resolved,
    string? Title,
    string? ImageUrl,
    decimal? Price,
    string? Currency);
