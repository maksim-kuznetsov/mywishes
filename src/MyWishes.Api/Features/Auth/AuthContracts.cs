using MyWishes.Api.Domain;

namespace MyWishes.Api.Features.Auth;

public record RegisterRequest(string Email, string DisplayName, string Password);

public record LoginRequest(string Email, string Password);

public record UserResponse(Guid Id, string Email, string DisplayName)
{
    public static UserResponse From(AppUser user) =>
        new(user.Id, user.Email ?? string.Empty, user.DisplayName);
}
