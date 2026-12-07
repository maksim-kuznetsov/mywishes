using Microsoft.AspNetCore.RateLimiting;
using MyWishes.Api.Common;

namespace MyWishes.Api.Features.Uploads;

public record UploadResponse(string Url);

public static class UploadEndpoints
{
    private const long MaxBytes = 5 * 1024 * 1024;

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

        if (!ImageSignature.TryDetectExtension(bytes, out var extension))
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
}
