using Microsoft.EntityFrameworkCore;
using MyWishes.Api.Common;
using MyWishes.Api.Data;
using MyWishes.Api.Domain;
using Npgsql;

namespace MyWishes.Api.Features.Reservations;

public static class ReservationEndpoints
{
    public static IEndpointRouteBuilder MapReservationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/public")
            .WithTags("Reservations")
            .AllowAnonymous()
            .RequireRateLimiting("public");

        group.MapPost("/items/{itemId:guid}/reservations", CreateAsync)
            .AddEndpointFilter<ValidationFilter<CreateReservationRequest>>()
            .AddEndpointFilter<AntiforgeryEndpointFilter>();

        group.MapGet("/reservations/{token}", GetAsync);

        group.MapPatch("/reservations/{token}", UpdateAsync)
            .AddEndpointFilter<ValidationFilter<UpdateReservationRequest>>()
            .AddEndpointFilter<AntiforgeryEndpointFilter>();

        group.MapDelete("/reservations/{token}", DeleteAsync)
            .AddEndpointFilter<AntiforgeryEndpointFilter>();

        return app;
    }

    private static async Task<IResult> CreateAsync(
        Guid itemId,
        CreateReservationRequest request,
        HttpContext http,
        AppDbContext db,
        ILogger<Program> logger)
    {
        var itemExists = await db.WishItems
            .AnyAsync(item => item.Id == itemId, http.RequestAborted);

        if (!itemExists)
        {
            return ApiError.Of(StatusCodes.Status404NotFound, "not_found", "Wish item not found.");
        }

        var alreadyReserved = await db.Reservations
            .AnyAsync(reservation => reservation.WishItemId == itemId, http.RequestAborted);

        if (alreadyReserved)
        {
            return AlreadyReserved();
        }

        // Владелец тоже может зарезервировать своё, но бронь хранится обезличенно.
        var reservation = new Reservation
        {
            Id = Guid.NewGuid(),
            WishItemId = itemId,
            ReserverName = request.Name.Trim(),
            ReserverEmail = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
            Status = ReservationStatus.Reserved,
            ManageToken = ManageTokenGenerator.Generate(),
            CreatedAt = DateTimeOffset.UtcNow,
        };

        db.Reservations.Add(reservation);

        try
        {
            await db.SaveChangesAsync(http.RequestAborted);
        }
        catch (DbUpdateException exception) when (IsDuplicateReservationViolation(exception))
        {
            // Гонка: уникальный индекс на WishItemId.
            return AlreadyReserved();
        }
        catch (DbUpdateException exception)
        {
            logger.LogError(exception, "Failed to create a reservation for wish item {ItemId}.", itemId);
            throw;
        }

        return Results.Created(
            $"/api/public/reservations/{reservation.ManageToken}",
            new CreatedReservationResponse(reservation.ManageToken));
    }

    private static async Task<IResult> GetAsync(string token, HttpContext http, AppDbContext db)
    {
        var reservation = await FindByTokenAsync(db, token, http.RequestAborted);
        return reservation is null ? NotFound() : Results.Ok(ToDetail(reservation));
    }

    private static async Task<IResult> UpdateAsync(
        string token,
        UpdateReservationRequest request,
        HttpContext http,
        AppDbContext db)
    {
        var reservation = await FindByTokenAsync(db, token, http.RequestAborted);
        if (reservation is null)
        {
            return NotFound();
        }

        reservation.Status = request.Status;
        reservation.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(http.RequestAborted);

        return Results.Ok(ToDetail(reservation));
    }

    private static async Task<IResult> DeleteAsync(string token, HttpContext http, AppDbContext db)
    {
        var reservation = await FindByTokenAsync(db, token, http.RequestAborted);
        if (reservation is null)
        {
            return NotFound();
        }

        db.Reservations.Remove(reservation);
        await db.SaveChangesAsync(http.RequestAborted);
        return Results.NoContent();
    }

    private static Task<Reservation?> FindByTokenAsync(
        AppDbContext db,
        string token,
        CancellationToken cancellationToken) =>
        db.Reservations
            .Include(reservation => reservation.WishItem!)
            .ThenInclude(item => item.Wishlist!)
            .FirstOrDefaultAsync(reservation => reservation.ManageToken == token, cancellationToken);

    private static ReservationDetailResponse ToDetail(Reservation reservation) => new(
        reservation.Id,
        reservation.WishItemId,
        reservation.WishItem?.Title ?? string.Empty,
        reservation.WishItem?.Wishlist?.Title ?? string.Empty,
        reservation.ReserverName,
        reservation.Note,
        reservation.Status,
        reservation.CreatedAt,
        reservation.UpdatedAt);

    private static IResult AlreadyReserved() =>
        ApiError.Of(StatusCodes.Status409Conflict, "already_reserved", "This item is already reserved.");

    /// <summary>Нарушение уникальности именно <c>WishItemId</c> (гонка на бронь), а не любая ошибка БД.</summary>
    public static bool IsDuplicateReservationViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } postgres
        && IsWishItemIdUniqueViolation(postgres.ConstraintName);

    /// <summary>Именно индекс <c>IX_Reservations_WishItemId</c>, а не <c>ManageToken</c> или PK.</summary>
    public static bool IsWishItemIdUniqueViolation(string? constraintName) =>
        constraintName == "IX_Reservations_WishItemId";

    private static IResult NotFound() =>
        ApiError.Of(StatusCodes.Status404NotFound, "not_found", "Reservation not found.");
}
