namespace MyWishes.Api.Domain;

/// <summary>Отметка «я дарю». Скрыта от владельца списка.</summary>
public class Reservation
{
    public Guid Id { get; set; }

    public Guid WishItemId { get; set; }
    public WishItem? WishItem { get; set; }

    public string ReserverName { get; set; } = string.Empty;
    public string? ReserverEmail { get; set; }
    public string? Note { get; set; }

    public ReservationStatus Status { get; set; } = ReservationStatus.Reserved;

    /// <summary>Секрет, по которому гость управляет своей бронью без входа.</summary>
    public string ManageToken { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAt { get; set; }
}
