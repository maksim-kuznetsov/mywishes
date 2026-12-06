using System.Security.Cryptography;

namespace MyWishes.Api.Common;

/// <summary>
/// Криптостойкий секрет, по которому гость управляет своей бронью без входа.
/// 32 байта -> 64 символа hex.
/// </summary>
public static class ManageTokenGenerator
{
    public static string Generate() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
}
