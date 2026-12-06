using MyWishes.Api.Domain;

namespace MyWishes.Api.Features.Reservations;

public record CreateReservationRequest(string Name, string? Email, string? Note);

public record CreatedReservationResponse(string ManageToken);

public record UpdateReservationRequest(ReservationStatus Status);

public record ReservationDetailResponse(
    Guid Id,
    Guid WishItemId,
    string ItemTitle,
    string WishlistTitle,
    string ReserverName,
    string? Note,
    ReservationStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);
