using MyWishes.Api.Common;
using MyWishes.Api.Domain;

namespace MyWishes.Api.Features.Wishlists;

public static class WishlistMappings
{
    public static WishItemResponse ToResponse(this WishItem item) => new(
        item.Id,
        item.Title,
        item.Description,
        item.Url,
        item.ImageUrl,
        item.Price,
        item.Currency,
        item.Priority,
        item.SortOrder,
        item.Reservation is not null,
        item.CreatedAt);

    public static WishlistSummaryResponse ToSummary(this Wishlist wishlist) => new(
        wishlist.Id,
        wishlist.Title,
        wishlist.Description,
        wishlist.OccasionType,
        wishlist.BirthdayDate,
        wishlist.Slug,
        wishlist.Visibility,
        wishlist.ThemePreset,
        wishlist.HideReservationsFromOwner,
        wishlist.Items.Count,
        wishlist.Items.Count(item => item.Reservation is not null),
        wishlist.CreatedAt,
        wishlist.UpdatedAt);

    public static WishlistDetailResponse ToDetail(this Wishlist wishlist) => new(
        wishlist.Id,
        wishlist.Title,
        wishlist.Description,
        wishlist.OccasionType,
        wishlist.BirthdayDate,
        wishlist.Slug,
        wishlist.Visibility,
        wishlist.ThemePreset,
        wishlist.HideReservationsFromOwner,
        wishlist.Items.Count,
        wishlist.Items.Count(item => item.Reservation is not null),
        wishlist.CreatedAt,
        wishlist.UpdatedAt,
        wishlist.Items.OrderBy(item => item.SortOrder).Select(ToResponse).ToList());
}
