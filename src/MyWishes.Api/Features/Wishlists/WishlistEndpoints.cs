using Microsoft.EntityFrameworkCore;
using MyWishes.Api.Common;
using MyWishes.Api.Data;
using MyWishes.Api.Domain;

namespace MyWishes.Api.Features.Wishlists;

public static class WishlistEndpoints
{
    private const string DefaultCurrency = "RUB";

    public static IEndpointRouteBuilder MapWishlistEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/wishlists").WithTags("Wishlists").RequireAuthorization();

        group.MapGet("", ListAsync);
        group.MapPost("", CreateAsync)
            .AddEndpointFilter<ValidationFilter<CreateWishlistRequest>>()
            .AddEndpointFilter<AntiforgeryEndpointFilter>();
        group.MapGet("/{id:guid}", GetAsync);
        group.MapPut("/{id:guid}", UpdateAsync)
            .AddEndpointFilter<ValidationFilter<UpdateWishlistRequest>>()
            .AddEndpointFilter<AntiforgeryEndpointFilter>();
        group.MapDelete("/{id:guid}", DeleteAsync)
            .AddEndpointFilter<AntiforgeryEndpointFilter>();
        group.MapPost("/{id:guid}/regenerate-slug", RegenerateSlugAsync)
            .AddEndpointFilter<AntiforgeryEndpointFilter>();

        group.MapGet("/{id:guid}/items", ListItemsAsync);
        group.MapPost("/{id:guid}/items", CreateItemAsync)
            .AddEndpointFilter<ValidationFilter<CreateWishItemRequest>>()
            .AddEndpointFilter<AntiforgeryEndpointFilter>();
        group.MapPut("/{id:guid}/items/order", ReorderAsync)
            .AddEndpointFilter<ValidationFilter<ReorderItemsRequest>>()
            .AddEndpointFilter<AntiforgeryEndpointFilter>();

        return app;
    }

    private static async Task<IResult> ListAsync(HttpContext http, AppDbContext db)
    {
        var userId = http.User.GetUserId();

        var summaries = await db.Wishlists
            .Where(wishlist => wishlist.OwnerId == userId)
            .OrderByDescending(wishlist => wishlist.CreatedAt)
            .Select(wishlist => new WishlistSummaryResponse(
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
                wishlist.Items.Count(item => item.Reservation != null),
                wishlist.CreatedAt,
                wishlist.UpdatedAt))
            .ToListAsync();

        return Results.Ok(summaries);
    }

    private static async Task<IResult> CreateAsync(
        CreateWishlistRequest request,
        HttpContext http,
        AppDbContext db)
    {
        var now = DateTimeOffset.UtcNow;
        var wishlist = new Wishlist
        {
            Id = Guid.NewGuid(),
            OwnerId = http.User.GetUserId(),
            Title = request.Title.Trim(),
            Description = request.Description?.Trim(),
            OccasionType = request.OccasionType,
            BirthdayDate = request.BirthdayDate,
            Visibility = request.Visibility,
            ThemePreset = request.ThemePreset,
            HideReservationsFromOwner = true,
            Slug = await SlugGenerator.GenerateUniqueAsync(db, http.RequestAborted),
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.Wishlists.Add(wishlist);
        await db.SaveChangesAsync(http.RequestAborted);

        return Results.Created($"/api/wishlists/{wishlist.Id}", wishlist.ToDetail());
    }

    private static async Task<IResult> GetAsync(Guid id, HttpContext http, AppDbContext db)
    {
        var wishlist = await FindOwnedAsync(db, id, http.User.GetUserId(), includeItems: true);
        return wishlist is null ? NotFound() : Results.Ok(wishlist.ToDetail());
    }

    private static async Task<IResult> UpdateAsync(
        Guid id,
        UpdateWishlistRequest request,
        HttpContext http,
        AppDbContext db)
    {
        var wishlist = await FindOwnedAsync(db, id, http.User.GetUserId(), includeItems: true);
        if (wishlist is null)
        {
            return NotFound();
        }

        wishlist.Title = request.Title.Trim();
        wishlist.Description = request.Description?.Trim();
        wishlist.OccasionType = request.OccasionType;
        wishlist.BirthdayDate = request.BirthdayDate;
        wishlist.Visibility = request.Visibility;
        wishlist.ThemePreset = request.ThemePreset;
        wishlist.HideReservationsFromOwner = request.HideReservationsFromOwner;
        wishlist.UpdatedAt = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(http.RequestAborted);
        return Results.Ok(wishlist.ToDetail());
    }

    private static async Task<IResult> DeleteAsync(Guid id, HttpContext http, AppDbContext db)
    {
        var wishlist = await FindOwnedAsync(db, id, http.User.GetUserId(), includeItems: false);
        if (wishlist is null)
        {
            return NotFound();
        }

        db.Wishlists.Remove(wishlist);
        await db.SaveChangesAsync(http.RequestAborted);
        return Results.NoContent();
    }

    private static async Task<IResult> RegenerateSlugAsync(Guid id, HttpContext http, AppDbContext db)
    {
        var wishlist = await FindOwnedAsync(db, id, http.User.GetUserId(), includeItems: false);
        if (wishlist is null)
        {
            return NotFound();
        }

        wishlist.Slug = await SlugGenerator.GenerateUniqueAsync(db, http.RequestAborted);
        wishlist.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(http.RequestAborted);

        return Results.Ok(new SlugResponse(wishlist.Slug));
    }

    private static async Task<IResult> ListItemsAsync(Guid id, HttpContext http, AppDbContext db)
    {
        var userId = http.User.GetUserId();
        var owned = await db.Wishlists.AnyAsync(wishlist => wishlist.Id == id && wishlist.OwnerId == userId);
        if (!owned)
        {
            return NotFound();
        }

        var items = await db.WishItems
            .Where(item => item.WishlistId == id)
            .Include(item => item.Reservation)
            .OrderBy(item => item.SortOrder)
            .ToListAsync();

        return Results.Ok(items.Select(item => item.ToResponse()).ToList());
    }

    private static async Task<IResult> CreateItemAsync(
        Guid id,
        CreateWishItemRequest request,
        HttpContext http,
        AppDbContext db)
    {
        var userId = http.User.GetUserId();
        var owned = await db.Wishlists.AnyAsync(wishlist => wishlist.Id == id && wishlist.OwnerId == userId);
        if (!owned)
        {
            return NotFound();
        }

        var nextOrder = await db.WishItems
            .Where(item => item.WishlistId == id)
            .Select(item => (int?)item.SortOrder)
            .MaxAsync() ?? -1;

        var item = new WishItem
        {
            Id = Guid.NewGuid(),
            WishlistId = id,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim(),
            Url = request.Url?.Trim(),
            ImageUrl = request.ImageUrl?.Trim(),
            Price = request.Price,
            Currency = string.IsNullOrWhiteSpace(request.Currency) ? DefaultCurrency : request.Currency.ToUpperInvariant(),
            Priority = request.Priority,
            SortOrder = nextOrder + 1,
            CreatedAt = DateTimeOffset.UtcNow,
        };

        db.WishItems.Add(item);
        await db.SaveChangesAsync(http.RequestAborted);

        return Results.Created($"/api/items/{item.Id}", item.ToResponse());
    }

    private static async Task<IResult> ReorderAsync(
        Guid id,
        ReorderItemsRequest request,
        HttpContext http,
        AppDbContext db)
    {
        var wishlist = await FindOwnedAsync(db, id, http.User.GetUserId(), includeItems: true);
        if (wishlist is null)
        {
            return NotFound();
        }

        if (request.ItemIds.Any(id => wishlist.Items.All(item => item.Id != id)))
        {
            return ApiError.Of(StatusCodes.Status400BadRequest, "validation_failed", "Unknown wish item id.");
        }

        for (var index = 0; index < request.ItemIds.Count; index++)
        {
            wishlist.Items.First(item => item.Id == request.ItemIds[index]).SortOrder = index;
        }

        var nextOrder = request.ItemIds.Count;
        foreach (var item in wishlist.Items
                     .Where(item => !request.ItemIds.Contains(item.Id))
                     .OrderBy(item => item.SortOrder))
        {
            item.SortOrder = nextOrder++;
        }

        wishlist.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(http.RequestAborted);

        return Results.Ok(wishlist.Items.OrderBy(item => item.SortOrder).Select(item => item.ToResponse()).ToList());
    }

    private static Task<Wishlist?> FindOwnedAsync(AppDbContext db, Guid id, Guid userId, bool includeItems)
    {
        var query = db.Wishlists.Where(wishlist => wishlist.Id == id && wishlist.OwnerId == userId);
        if (includeItems)
        {
            query = query
                .Include(wishlist => wishlist.Items)
                .ThenInclude(item => item.Reservation);
        }

        return query.FirstOrDefaultAsync();
    }

    private static IResult NotFound() => ApiError.Of(StatusCodes.Status404NotFound, "not_found", "Wishlist not found.");
}
