using MyWishes.Api.Common;

namespace MyWishes.Api.Features.Products;

/// <summary>
/// Эндпоинт импорта желаний из маркетплейсов. Разбирает ссылку в allowlist и делегирует
/// загрузку данных <see cref="MarketplaceResolver"/>. Неудача извлечения — не ошибка:
/// возвращается <c>200 { resolved: false }</c>, чтобы не ломать ручной ввод в форме.
/// </summary>
public static class ProductEndpoints
{
    public static IEndpointRouteBuilder MapProductEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/products").WithTags("Products").RequireAuthorization();

        group.MapPost("/resolve", ResolveAsync)
            .AddEndpointFilter<ValidationFilter<ResolveProductRequest>>()
            .AddEndpointFilter<AntiforgeryEndpointFilter>()
            .RequireRateLimiting("products");

        return app;
    }

    private static async Task<IResult> ResolveAsync(
        ResolveProductRequest request,
        HttpContext http,
        MarketplaceResolver resolver)
    {
        if (!MarketplaceHosts.TryParse(request.Url, out var marketplace, out var productId))
        {
            // Хост не в allowlist (или http, или нет id товара) — это про ввод пользователя.
            return ApiError.Of(
                StatusCodes.Status400BadRequest,
                "unsupported_marketplace",
                "Marketplace is not supported.");
        }

        var response = await resolver.ResolveAsync(
            marketplace,
            productId,
            new Uri(request.Url, UriKind.Absolute),
            http.RequestAborted);

        return Results.Ok(response);
    }
}
