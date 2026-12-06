using FluentValidation;

namespace MyWishes.Api.Features.Products;

/// <summary>
/// Валидация запроса на резолвинг товара: ссылка обязательна, абсолютная http(s) и
/// не длиннее лимита поля URL у желания (2000). Схема проверяется до allowlist-разбора,
/// чтобы мусорный ввод не доходил до сети.
/// </summary>
public sealed class ResolveProductRequestValidator : AbstractValidator<ResolveProductRequest>
{
    public ResolveProductRequestValidator()
    {
        RuleFor(x => x.Url)
            .NotEmpty()
            .MaximumLength(2000)
            .Must(IsAbsoluteHttpUrl)
            .WithMessage("Url must be an absolute http(s) URL.");
    }

    private static bool IsAbsoluteHttpUrl(string? value) =>
        value is not null
        && Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
