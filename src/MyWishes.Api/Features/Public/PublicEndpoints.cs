using Microsoft.EntityFrameworkCore;
using MyWishes.Api.Common;
using MyWishes.Api.Data;
using MyWishes.Api.Domain;

namespace MyWishes.Api.Features.Public;

public static class PublicEndpoints
{
    public static IEndpointRouteBuilder MapPublicEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/public")
            .WithTags("Public")
            .AllowAnonymous()
            .RequireRateLimiting("public");

        group.MapGet("/wishlists/{slug}", GetWishlistAsync);

        return app;
    }

    private static async Task<IResult> GetWishlistAsync(string slug, HttpContext http, AppDbContext db)
    {
        var wishlist = await db.Wishlists
            .Include(w => w.Owner)
            .Include(w => w.Items)
            .ThenInclude(item => item.Reservation)
            .AsNoTracking()
            .FirstOrDefaultAsync(w => w.Slug == slug, http.RequestAborted);

        if (wishlist is null)
        {
            return ApiError.Of(StatusCodes.Status404NotFound, "not_found", "Wishlist not found.");
        }

        // Unlisted не индексируем; Public разрешён к индексации.
        if (wishlist.Visibility == Visibility.Unlisted)
        {
            http.Response.Headers["X-Robots-Tag"] = "noindex";
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        int? daysUntil = wishlist.BirthdayDate is { } date ? date.DayNumber - today.DayNumber : null;

        var response = new PublicWishlistResponse(
            wishlist.Title,
            wishlist.Owner?.DisplayName ?? string.Empty,
            wishlist.OccasionType,
            wishlist.BirthdayDate,
            daysUntil,
            wishlist.ThemePreset,
            wishlist.Visibility,
            wishlist.Items.Count,
            wishlist.Items.Count(item => item.Reservation is not null),
            wishlist.Items
                .OrderBy(item => item.SortOrder)
                .Select(item => new PublicWishItemResponse(
                    item.Id,
                    item.Title,
                    item.Description,
                    item.Url,
                    item.ImageUrl,
                    item.Price,
                    item.Currency,
                    item.Priority,
                    item.Reservation is not null))
                .ToList());

        return Results.Ok(response);
    }
}
