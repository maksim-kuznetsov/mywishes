using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using MyWishes.Api.Common;
using MyWishes.Api.Domain;

namespace MyWishes.Api.Features.Auth;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        // Выдаёт antiforgery-токен (и ставит cookie). Клиент шлёт его в X-CSRF-TOKEN.
        group.MapGet("/csrf", (HttpContext context, IAntiforgery antiforgery) =>
        {
            var tokens = antiforgery.GetAndStoreTokens(context);
            return Results.Ok(new { token = tokens.RequestToken });
        }).AllowAnonymous();

        group.MapPost("/register", RegisterAsync)
            .AddEndpointFilter<ValidationFilter<RegisterRequest>>()
            .AddEndpointFilter<AntiforgeryEndpointFilter>()
            .RequireRateLimiting("auth")
            .AllowAnonymous();

        group.MapPost("/login", LoginAsync)
            .AddEndpointFilter<ValidationFilter<LoginRequest>>()
            .AddEndpointFilter<AntiforgeryEndpointFilter>()
            .RequireRateLimiting("auth")
            .AllowAnonymous();

        group.MapPost("/logout", LogoutAsync)
            .AddEndpointFilter<AntiforgeryEndpointFilter>();

        group.MapGet("/me", MeAsync).RequireAuthorization();

        return app;
    }

    private static async Task<IResult> RegisterAsync(
        RegisterRequest request,
        UserManager<AppUser> users,
        SignInManager<AppUser> signIn)
    {
        var user = new AppUser
        {
            Email = request.Email,
            UserName = request.Email,
            DisplayName = request.DisplayName,
        };

        var result = await users.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            var code = result.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.DuplicateEmail))
                ? "email_taken"
                : "registration_failed";

            return ApiError.Of(
                StatusCodes.Status400BadRequest,
                code,
                string.Join("; ", result.Errors.Select(error => error.Description)));
        }

        await signIn.SignInAsync(user, isPersistent: false);
        return Results.Created("/api/auth/me", UserResponse.From(user));
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest request,
        UserManager<AppUser> users,
        SignInManager<AppUser> signIn)
    {
        var user = await users.FindByEmailAsync(request.Email);
        if (user is null)
        {
            return ApiError.Of(StatusCodes.Status401Unauthorized, "invalid_credentials", "Invalid email or password.");
        }

        var result = await signIn.PasswordSignInAsync(
            user,
            request.Password,
            isPersistent: true,
            lockoutOnFailure: true);

        if (result.IsLockedOut)
        {
            return ApiError.Of(StatusCodes.Status423Locked, "locked_out", "Account is temporarily locked out.");
        }

        if (!result.Succeeded)
        {
            return ApiError.Of(StatusCodes.Status401Unauthorized, "invalid_credentials", "Invalid email or password.");
        }

        return Results.Ok(UserResponse.From(user));
    }

    private static async Task<IResult> LogoutAsync(SignInManager<AppUser> signIn)
    {
        await signIn.SignOutAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> MeAsync(HttpContext context, UserManager<AppUser> users)
    {
        var user = await users.GetUserAsync(context.User);
        return user is null ? Results.Unauthorized() : Results.Ok(UserResponse.From(user));
    }
}
