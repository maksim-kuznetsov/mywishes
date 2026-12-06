using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using MyWishes.Api.Domain;

namespace MyWishes.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Wishlist> Wishlists => Set<Wishlist>();
    public DbSet<WishItem> WishItems => Set<WishItem>();
    public DbSet<Reservation> Reservations => Set<Reservation>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<AppUser>(e =>
        {
            e.Property(u => u.DisplayName).HasMaxLength(100).IsRequired();
        });

        builder.Entity<Wishlist>(e =>
        {
            e.Property(w => w.Title).HasMaxLength(200).IsRequired();
            e.Property(w => w.Description).HasMaxLength(2000);
            e.Property(w => w.Slug).HasMaxLength(32).IsRequired();
            e.HasIndex(w => w.Slug).IsUnique();
            e.Property(w => w.ThemePreset).HasMaxLength(50).IsRequired();

            e.HasOne(w => w.Owner)
                .WithMany(u => u.Wishlists)
                .HasForeignKey(w => w.OwnerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<WishItem>(e =>
        {
            e.Property(i => i.Title).HasMaxLength(300).IsRequired();
            e.Property(i => i.Description).HasMaxLength(4000);
            e.Property(i => i.Url).HasMaxLength(2000);
            e.Property(i => i.ImageUrl).HasMaxLength(1000);
            e.Property(i => i.Currency).HasMaxLength(3).IsRequired();
            e.Property(i => i.Price).HasPrecision(12, 2);
            e.HasIndex(i => new { i.WishlistId, i.SortOrder });

            e.HasOne(i => i.Wishlist)
                .WithMany(w => w.Items)
                .HasForeignKey(i => i.WishlistId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Reservation>(e =>
        {
            e.Property(r => r.ReserverName).HasMaxLength(100).IsRequired();
            e.Property(r => r.ReserverEmail).HasMaxLength(256);
            e.Property(r => r.Note).HasMaxLength(1000);
            e.Property(r => r.ManageToken).HasMaxLength(128).IsRequired();
            e.HasIndex(r => r.ManageToken).IsUnique();

            // Один подарок — один даритель.
            e.HasIndex(r => r.WishItemId).IsUnique();

            e.HasOne(r => r.WishItem)
                .WithOne(i => i.Reservation)
                .HasForeignKey<Reservation>(r => r.WishItemId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
