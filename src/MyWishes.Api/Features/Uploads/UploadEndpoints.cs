using Microsoft.AspNetCore.RateLimiting;
using MyWishes.Api.Common;

namespace MyWishes.Api.Features.Uploads;

public record UploadResponse(string Url);

public static class UploadEndpoints
{
    private const long MaxBytes = 5 * 1024 * 1024;

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] RiffSignature = "RIFF"u8.ToArray();
    private static readonly byte[] WebpSignature = "WEBP"u8.ToArray();
    private static readonly byte[] GifSignature = "GIF8"u8.ToArray();

    public static IEndpointRouteBuilder MapUploadEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/uploads").WithTags("Uploads").RequireAuthorization().RequireRateLimiting("uploads");

        group.MapPost("/images", UploadImageAsync)
            .DisableAntiforgery()
            .AddEndpointFilter<AntiforgeryEndpointFilter>();

        return group;
    }

    private static async Task<IResult> UploadImageAsync(
        IFormFile? file,
        IWebHostEnvironment environment,
        HttpContext http)
    {
        if (file is null || file.Length == 0)
        {
            return ApiError.Of(StatusCodes.Status400BadRequest, "file_required", "Image file is required.");
        }

        if (file.Length > MaxBytes)
        {
            return ApiError.Of(StatusCodes.Status400BadRequest, "file_too_large", "Image must be at most 5 MB.");
        }

        var bytes = new byte[file.Length];
        await using (var stream = file.OpenReadStream())
        {
            await stream.ReadExactlyAsync(bytes, http.RequestAborted);
        }

        if (!TryDetectExtension(bytes, out var extension))
        {
            return ApiError.Of(
                StatusCodes.Status400BadRequest,
                "invalid_image",
                "Unsupported or corrupt image. Allowed: JPEG, PNG, WebP, GIF.");
        }

        var now = DateTimeOffset.UtcNow;
        var folder = Path.Combine(environment.ContentRootPath, "storage", "uploads", $"{now:yyyy}", $"{now:MM}");
        Directory.CreateDirectory(folder);

        var fileName = $"{Guid.NewGuid():N}{extension}";
        await File.WriteAllBytesAsync(Path.Combine(folder, fileName), bytes, http.RequestAborted);

        var url = $"/uploads/{now:yyyy}/{now:MM}/{fileName}";
        return Results.Ok(new UploadResponse(url));
    }

    /// <summary>Определяет тип изображения по сигнатуре файла (магическим байтам).</summary>
    private static bool TryDetectExtension(ReadOnlySpan<byte> data, out string extension)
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
