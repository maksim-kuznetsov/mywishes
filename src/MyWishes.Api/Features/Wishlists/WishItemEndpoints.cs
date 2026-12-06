using Microsoft.EntityFrameworkCore;
using MyWishes.Api.Common;
using MyWishes.Api.Data;
using MyWishes.Api.Domain;

namespace MyWishes.Api.Features.Wishlists;

public static class WishItemEndpoints
{
    public static IEndpointRouteBuilder MapWishItemEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/items").WithTags("WishItems").RequireAuthorization();

        group.MapPut("/{itemId:guid}", UpdateAsync)
            .AddEndpointFilter<ValidationFilter<UpdateWishItemRequest>>()
            .AddEndpointFilter<AntiforgeryEndpointFilter>();
        group.MapDelete("/{itemId:guid}", DeleteAsync)
            .AddEndpointFilter<AntiforgeryEndpointFilter>();

        return app;
    }

    private static async Task<IResult> UpdateAsync(
        Guid itemId,
        UpdateWishItemRequest request,
        HttpContext http,
        AppDbContext db)
    {
        var item = await FindOwnedAsync(db, itemId, http.User.GetUserId());
        if (item is null)
        {
            return NotFound();
        }

        item.Title = request.Title.Trim();
        item.Description = request.Description?.Trim();
        item.Url = request.Url?.Trim();
        item.ImageUrl = request.ImageUrl?.Trim();
        item.Price = request.Price;
        if (!string.IsNullOrWhiteSpace(request.Currency))
        {
            item.Currency = request.Currency.ToUpperInvariant();
        }
        item.Priority = request.Priority;

        await db.SaveChangesAsync(http.RequestAborted);
        return Results.Ok(item.ToResponse(item.Wishlist!.HideReservationsFromOwner));
    }

    private static async Task<IResult> DeleteAsync(Guid itemId, HttpContext http, AppDbContext db)
    {
        var item = await FindOwnedAsync(db, itemId, http.User.GetUserId());
        if (item is null)
        {
            return NotFound();
        }

        db.WishItems.Remove(item);
        await db.SaveChangesAsync(http.RequestAborted);
        return Results.NoContent();
    }

    private static Task<WishItem?> FindOwnedAsync(AppDbContext db, Guid itemId, Guid userId) =>
        db.WishItems
            .Include(item => item.Wishlist)
            .Include(item => item.Reservation)
            .FirstOrDefaultAsync(item => item.Id == itemId && item.Wishlist!.OwnerId == userId);

    private static IResult NotFound() =>
        ApiError.Of(StatusCodes.Status404NotFound, "not_found", "Wish item not found.");
}
