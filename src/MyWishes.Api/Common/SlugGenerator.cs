using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using MyWishes.Api.Data;

namespace MyWishes.Api.Common;

/// <summary>Неперебираемый публичный идентификатор вишлиста для ссылки /w/{slug}.</summary>
public static class SlugGenerator
{
    private const string Alphabet = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const int Length = 10;
    private const int MaxAttempts = 5;

    public static string Generate()
    {
        var bytes = RandomNumberGenerator.GetBytes(Length);
        var chars = new char[Length];
        for (var i = 0; i < Length; i++)
        {
            chars[i] = Alphabet[bytes[i] % Alphabet.Length];
        }

        return new string(chars);
    }

    public static async Task<string> GenerateUniqueAsync(AppDbContext db, CancellationToken cancellationToken = default)
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var slug = Generate();
            var exists = await db.Wishlists.AnyAsync(w => w.Slug == slug, cancellationToken);
            if (!exists)
            {
                return slug;
            }
        }

        throw new InvalidOperationException("Could not generate a unique slug.");
    }
}
