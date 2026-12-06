using MyWishes.Api.Domain;

namespace MyWishes.Api.Features.Wishlists;

public record CreateWishlistRequest(
    string Title,
    string? Description,
    OccasionType OccasionType,
    DateOnly? BirthdayDate,
    Visibility Visibility,
    string ThemePreset);

public record UpdateWishlistRequest(
    string Title,
    string? Description,
    OccasionType OccasionType,
    DateOnly? BirthdayDate,
    Visibility Visibility,
    string ThemePreset,
    bool HideReservationsFromOwner);

public record WishlistSummaryResponse(
    Guid Id,
    string Title,
    string? Description,
    OccasionType OccasionType,
    DateOnly? BirthdayDate,
    string Slug,
    Visibility Visibility,
    string ThemePreset,
    bool HideReservationsFromOwner,
    int ItemCount,
    int ReservedCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public record WishItemResponse(
    Guid Id,
    string Title,
    string? Description,
    string? Url,
    string? ImageUrl,
    decimal? Price,
    string Currency,
    Priority Priority,
    int SortOrder,
    bool IsReserved,
    DateTimeOffset CreatedAt);

public record WishlistDetailResponse(
    Guid Id,
    string Title,
    string? Description,
    OccasionType OccasionType,
    DateOnly? BirthdayDate,
    string Slug,
    Visibility Visibility,
    string ThemePreset,
    bool HideReservationsFromOwner,
    int ItemCount,
    int ReservedCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<WishItemResponse> Items);

public record CreateWishItemRequest(
    string Title,
    string? Description,
    string? Url,
    string? ImageUrl,
    decimal? Price,
    string? Currency,
    Priority Priority);

public record UpdateWishItemRequest(
    string Title,
    string? Description,
    string? Url,
    string? ImageUrl,
    decimal? Price,
    string? Currency,
    Priority Priority);

public record ReorderItemsRequest(IReadOnlyList<Guid> ItemIds);

public record SlugResponse(string Slug);
