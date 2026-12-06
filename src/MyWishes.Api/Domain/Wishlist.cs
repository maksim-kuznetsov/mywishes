namespace MyWishes.Api.Domain;

public class Wishlist
{
    public Guid Id { get; set; }

    public Guid OwnerId { get; set; }
    public AppUser? Owner { get; set; }

    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }

    public OccasionType OccasionType { get; set; } = OccasionType.Birthday;
    public DateOnly? BirthdayDate { get; set; }

    /// <summary>Публичный идентификатор в ссылке: /w/{Slug}.</summary>
    public string Slug { get; set; } = string.Empty;
    public Visibility Visibility { get; set; } = Visibility.Unlisted;

    public string ThemePreset { get; set; } = ThemePresets.Minimalism;

    /// <summary>Скрывать от владельца, кто зарезервировал подарки. По умолчанию true.</summary>
    public bool HideReservationsFromOwner { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<WishItem> Items { get; set; } = new List<WishItem>();
}
