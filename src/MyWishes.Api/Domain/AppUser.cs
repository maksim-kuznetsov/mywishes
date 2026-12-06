using Microsoft.AspNetCore.Identity;

namespace MyWishes.Api.Domain;

public class AppUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<Wishlist> Wishlists { get; set; } = new List<Wishlist>();
}
