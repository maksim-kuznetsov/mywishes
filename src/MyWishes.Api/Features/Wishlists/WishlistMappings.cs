using MyWishes.Api.Common;
using MyWishes.Api.Domain;

namespace MyWishes.Api.Features.Wishlists;

public static class WishlistMappings
{
    /// <summary>
    /// Ответ по желанию для владельца. При <paramref name="hideReservations"/> брони
    /// маскируются: владелец не видит, что позиция занята. Имя/заметку дарителя не отдаём никогда.
    /// </summary>
    public static WishItemResponse ToResponse(this WishItem item, bool hideReservations) => new(
        item.Id,
        item.Title,
        item.Description,
        item.Url,
        item.ImageUrl,
        item.Price,
        item.Currency,
        item.Priority,
        item.SortOrder,
        !hideReservations && item.Reservation is not null,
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
        wishlist.HideReservationsFromOwner ? 0 : wishlist.Items.Count(item => item.Reservation is not null),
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
        wishlist.HideReservationsFromOwner ? 0 : wishlist.Items.Count(item => item.Reservation is not null),
        wishlist.CreatedAt,
        wishlist.UpdatedAt,
        wishlist.Items.OrderBy(item => item.SortOrder)
            .Select(item => item.ToResponse(wishlist.HideReservationsFromOwner))
            .ToList());
}
