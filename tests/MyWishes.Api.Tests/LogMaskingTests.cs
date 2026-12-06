using Microsoft.AspNetCore.Http;

namespace MyWishes.Api.Tests;

public class LogMaskingTests
{
    [Theory]
    [InlineData("/api/public/reservations/abc123", "/api/public/reservations/***")]
    [InlineData("/api/public/reservations/ABC-123_xyz", "/api/public/reservations/***")]
    [InlineData("/API/Public/Reservations/abc123", "/api/public/reservations/***")]
    [InlineData("/api/wishlists/1", "/api/wishlists/1")]
    [InlineData("/api/public/wishlists/slug", "/api/public/wishlists/slug")]
    [InlineData("/", "/")]
    public void Mask_hides_reservation_token(string input, string expected)
    {
        Assert.Equal(expected, Program.MaskRequestPath(new PathString(input)));
    }
}
