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
        RuleFor(x => x.Url).MaximumLength(2000);
        RuleFor(x => x.ImageUrl).MaximumLength(1000);
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0).When(x => x.Price.HasValue);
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
        RuleFor(x => x.Url).MaximumLength(2000);
        RuleFor(x => x.ImageUrl).MaximumLength(1000);
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0).When(x => x.Price.HasValue);
        RuleFor(x => x.Currency).MaximumLength(3).When(x => !string.IsNullOrEmpty(x.Currency));
        RuleFor(x => x.Priority).IsInEnum();
    }
}

public sealed class ReorderItemsRequestValidator : AbstractValidator<ReorderItemsRequest>
{
    public ReorderItemsRequestValidator()
    {
        RuleFor(x => x.ItemIds).NotNull();
    }
}
