using FluentValidation;
using MyWishes.Api.Domain;

namespace MyWishes.Api.Features.Wishlists;

public sealed class CreateWishlistRequestValidator : AbstractValidator<CreateWishlistRequest>
{
    public CreateWishlistRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.OccasionType).IsInEnum();
        RuleFor(x => x.Visibility).IsInEnum();
        RuleFor(x => x.ThemePreset)
            .NotEmpty()
            .Must(ThemePresets.IsValid)
            .WithMessage($"ThemePreset must be one of: {string.Join(", ", ThemePresets.All)}.");
    }
}

public sealed class UpdateWishlistRequestValidator : AbstractValidator<UpdateWishlistRequest>
{
    public UpdateWishlistRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.OccasionType).IsInEnum();
        RuleFor(x => x.Visibility).IsInEnum();
        RuleFor(x => x.ThemePreset)
            .NotEmpty()
            .Must(ThemePresets.IsValid)
            .WithMessage($"ThemePreset must be one of: {string.Join(", ", ThemePresets.All)}.");
    }
}

public sealed class CreateWishItemRequestValidator : AbstractValidator<CreateWishItemRequest>
{
    public CreateWishItemRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(300);
        RuleFor(x => x.Description).MaximumLength(4000);
        RuleFor(x => x.Url)
            .MaximumLength(2000)
            .Must(ItemUrlValidation.IsAbsoluteHttpUrl)
            .When(x => !string.IsNullOrWhiteSpace(x.Url))
            .WithMessage("Url must be an absolute http(s) URL.");
        RuleFor(x => x.ImageUrl)
            .MaximumLength(1000)
            .Must(ItemUrlValidation.IsHttpOrRelativePath)
            .When(x => !string.IsNullOrWhiteSpace(x.ImageUrl))
            .WithMessage("ImageUrl must be an http(s) URL or a relative path.");
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0).When(x => x.Price.HasValue);
        RuleFor(x => x.Price).LessThanOrEqualTo(9_999_999_999.99m).When(x => x.Price.HasValue);
        RuleFor(x => x.Currency).MaximumLength(3).When(x => !string.IsNullOrEmpty(x.Currency));
        RuleFor(x => x.Priority).IsInEnum();
    }
}

public sealed class UpdateWishItemRequestValidator : AbstractValidator<UpdateWishItemRequest>
{
    public UpdateWishItemRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(300);
        RuleFor(x => x.Description).MaximumLength(4000);
        RuleFor(x => x.Url)
            .MaximumLength(2000)
            .Must(ItemUrlValidation.IsAbsoluteHttpUrl)
            .When(x => !string.IsNullOrWhiteSpace(x.Url))
            .WithMessage("Url must be an absolute http(s) URL.");
        RuleFor(x => x.ImageUrl)
            .MaximumLength(1000)
            .Must(ItemUrlValidation.IsHttpOrRelativePath)
            .When(x => !string.IsNullOrWhiteSpace(x.ImageUrl))
            .WithMessage("ImageUrl must be an http(s) URL or a relative path.");
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0).When(x => x.Price.HasValue);
        RuleFor(x => x.Price).LessThanOrEqualTo(9_999_999_999.99m).When(x => x.Price.HasValue);
        RuleFor(x => x.Currency).MaximumLength(3).When(x => !string.IsNullOrEmpty(x.Currency));
        RuleFor(x => x.Priority).IsInEnum();
    }
}

public sealed class ReorderItemsRequestValidator : AbstractValidator<ReorderItemsRequest>
{
    public ReorderItemsRequestValidator()
    {
        RuleFor(x => x.ItemIds).NotNull().NotEmpty();
        RuleFor(x => x.ItemIds)
            .Must(ids => ids.Distinct().Count() == ids.Count)
            .When(x => x.ItemIds is not null)
            .WithMessage("ItemIds must be unique.");
    }
}

/// <summary>Проверки схем ссылок для желаний (защита от javascript:/data: XSS).</summary>
file static class ItemUrlValidation
{
    public static bool IsAbsoluteHttpUrl(string? value) =>
        value is null
        || (Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps));

    public static bool IsHttpOrRelativePath(string? value)
    {
        if (value is null)
        {
            return true;
        }

        // Отклоняем протокол-относительные (//host) и варианты с обратным слешем (\\host).
        if (value.Contains('\\') || value.StartsWith("//", StringComparison.Ordinal))
        {
            return false;
        }

        if (value.StartsWith('/') && Uri.TryCreate(value, UriKind.Relative, out _))
        {
            return true;
        }

        return Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }
}
