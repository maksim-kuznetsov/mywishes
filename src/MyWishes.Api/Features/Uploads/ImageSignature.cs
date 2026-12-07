namespace MyWishes.Api.Features.Uploads;

/// <summary>Определяет тип изображения по сигнатуре файла (магическим байтам).</summary>
public static class ImageSignature
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] RiffSignature = "RIFF"u8.ToArray();
    private static readonly byte[] WebpSignature = "WEBP"u8.ToArray();
    private static readonly byte[] GifSignature = "GIF8"u8.ToArray();

    public static bool TryDetectExtension(ReadOnlySpan<byte> data, out string extension)
    {
        if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
        {
            extension = ".jpg";
            return true;
        }

        if (data.Length >= PngSignature.Length && data[..PngSignature.Length].SequenceEqual(PngSignature))
        {
            extension = ".png";
            return true;
        }

        if (data.Length >= GifSignature.Length && data[..GifSignature.Length].SequenceEqual(GifSignature))
        {
            extension = ".gif";
            return true;
        }

        if (data.Length >= 12 &&
            data[..RiffSignature.Length].SequenceEqual(RiffSignature) &&
            data.Slice(8, WebpSignature.Length).SequenceEqual(WebpSignature))
        {
            extension = ".webp";
            return true;
        }

        extension = string.Empty;
        return false;
    }
}
