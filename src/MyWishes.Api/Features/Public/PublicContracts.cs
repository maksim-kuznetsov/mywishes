using MyWishes.Api.Domain;

namespace MyWishes.Api.Features.Public;

/// <summary>
/// Обезличенный публичный вид вишлиста. Не содержит никаких данных о дарителях —
/// только признак занятости позиции.
/// </summary>
public record PublicWishlistResponse(
    string Title,
    string OwnerName,
    OccasionType OccasionType,
    DateOnly? BirthdayDate,
    int? DaysUntil,
    string ThemePreset,
    Visibility Visibility,
    int ItemCount,
    int ReservedCount,
    IReadOnlyList<PublicWishItemResponse> Items);

public record PublicWishItemResponse(
    Guid Id,
    string Title,
    string? Description,
    string? Url,
    string? ImageUrl,
    decimal? Price,
    string Currency,
    Priority Priority,
    bool IsReserved);
