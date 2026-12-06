namespace MyWishes.Api.Domain;

public class WishItem
{
    public Guid Id { get; set; }

    public Guid WishlistId { get; set; }
    public Wishlist? Wishlist { get; set; }

    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Url { get; set; }
    public string? ImageUrl { get; set; }
    public decimal? Price { get; set; }
    public string Currency { get; set; } = "RUB";

    public Priority Priority { get; set; } = Priority.Medium;
    public int SortOrder { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Активная резервация (0 или 1). Скрыта от владельца списка.</summary>
    public Reservation? Reservation { get; set; }
}
