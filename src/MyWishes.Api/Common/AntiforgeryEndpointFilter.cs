using Microsoft.AspNetCore.Antiforgery;

namespace MyWishes.Api.Common;

/// <summary>Проверяет antiforgery-токен для небезопасных методов (POST/PUT/PATCH/DELETE).</summary>
public sealed class AntiforgeryEndpointFilter(IAntiforgery antiforgery) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        try
        {
            await antiforgery.ValidateRequestAsync(context.HttpContext);
        }
        catch (AntiforgeryValidationException)
        {
            return ApiError.Of(
                StatusCodes.Status400BadRequest,
                "antiforgery_failed",
                "Invalid or missing antiforgery token.");
        }

        return await next(context);
    }
}
