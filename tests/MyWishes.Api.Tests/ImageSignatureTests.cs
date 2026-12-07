using MyWishes.Api.Features.Uploads;

namespace MyWishes.Api.Tests;

public class ImageSignatureTests
{
    [Fact]
    public void Detects_jpeg()
    {
        Assert.True(ImageSignature.TryDetectExtension([0xFF, 0xD8, 0xFF, 0xE0], out var ext));
        Assert.Equal(".jpg", ext);
    }

    [Fact]
    public void Detects_png_gif_webp()
    {
        Assert.True(ImageSignature.TryDetectExtension([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], out var png));
        Assert.Equal(".png", png);

        Assert.True(ImageSignature.TryDetectExtension("GIF89a"u8.ToArray(), out var gif));
        Assert.Equal(".gif", gif);

        var webp = new byte[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F', 0, 0, 0, 0, (byte)'W', (byte)'E', (byte)'B', (byte)'P' };
        Assert.True(ImageSignature.TryDetectExtension(webp, out var wp));
        Assert.Equal(".webp", wp);
    }

    [Fact]
    public void Rejects_junk()
    {
        Assert.False(ImageSignature.TryDetectExtension("<html>"u8.ToArray(), out _));
        Assert.False(ImageSignature.TryDetectExtension([], out _));
    }
}
