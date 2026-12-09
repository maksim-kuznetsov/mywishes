using System.Text.RegularExpressions;

namespace MyWishes.Api.Features.Products;

/// <summary>
/// Allowlist маркетплейсов и разбор ссылок на товар. Чистая логика без сети.
/// </summary>
public static partial class MarketplaceHosts
{
    /// <summary>Разрешённые домены. Тег boundary — отдельная DNS-метка, не подстрока.</summary>
    public static readonly IReadOnlyList<string> Allowed =
    [
        "wildberries.ru",
        "wb.ru",
        "ozon.ru",
        "market.yandex.ru",
        "avito.ru",
    ];

    private const string WildberriesDomain = "wildberries.ru";
    private const string WildberriesAltDomain = "wb.ru";
    private const string OzonDomain = "ozon.ru";
    private const string YandexMarketDomain = "market.yandex.ru";
    private const string AvitoDomain = "avito.ru";

    /// <summary>
    /// true только если <paramref name="host"/> равен разрешённому домену или является
    /// его поддоменом (host == domain или host.EndsWith("." + domain)).
    /// </summary>
    public static bool IsAllowedHost(string host)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return false;
        }

        var normalized = NormalizeHost(host);
        foreach (var domain in Allowed)
        {
            if (IsDomainOrSubdomain(normalized, domain))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Разбирает URL товара. Успех только для абсолютного https URL, чей хост в allowlist,
    /// и в пути которого найден цифровой id товара. http намеренно не принимается: allowlist
    /// маркетплейсов существует, чтобы бэкенд не стал открытым прокси (spec §5.3, §10.4).
    /// </summary>
    public static bool TryParse(string url, out Marketplace marketplace, out string productId)
    {
        marketplace = default;
        productId = string.Empty;

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        // Spec §5.3: без user-info; порт только 443 (или отсутствует). Схема уже https-only,
        // поэтому 80 здесь невалиден: explicit не-443 порт отклоняем.
        if (!string.IsNullOrEmpty(uri.UserInfo) || !uri.IsDefaultPort)
        {
            return false;
        }

        if (!IsAllowedHost(uri.Host))
        {
            return false;
        }

        var host = NormalizeHost(uri.Host);
        var path = uri.AbsolutePath;

        if (IsDomainOrSubdomain(host, WildberriesDomain)
            || IsDomainOrSubdomain(host, WildberriesAltDomain))
        {
            // Wildberries: первый цифровой сегмент сразу после /catalog/.
            var match = WildberriesIdRegex().Match(path);
            if (!match.Success)
            {
                return false;
            }

            marketplace = Marketplace.Wildberries;
            productId = match.Groups[1].Value;
            return true;
        }

        if (IsDomainOrSubdomain(host, OzonDomain))
        {
            // Короткая ссылка Ozon /t/{code}: у кода может не быть цифр, поэтому
            // распознаём её до общего поиска цифр и берём код как id.
            var shortLink = OzonShortLinkRegex().Match(path);
            if (shortLink.Success)
            {
                marketplace = Marketplace.Ozon;
                productId = shortLink.Groups[1].Value;
                return true;
            }

            // Ozon: последняя группа цифр в пути (/product/{slug}-{id}/).
            var matches = DigitsRegex().Matches(path);
            if (matches.Count == 0)
            {
                return false;
            }

            marketplace = Marketplace.Ozon;
            productId = matches[^1].Value;
            return true;
        }

        if (IsDomainOrSubdomain(host, YandexMarketDomain))
        {
            // Яндекс.Маркет: последний целиком цифровой сегмент пути (/product--{slug}/{id}).
            var matches = NumericSegmentRegex().Matches(path);
            if (matches.Count == 0)
            {
                return false;
            }

            marketplace = Marketplace.YandexMarket;
            productId = matches[^1].Groups[1].Value;
            return true;
        }

        if (IsDomainOrSubdomain(host, AvitoDomain))
        {
            // Авито: id объявления — хвостовой `_<цифры>` последнего сегмента пути.
            var match = AvitoIdRegex().Match(path);
            if (!match.Success)
            {
                return false;
            }

            marketplace = Marketplace.Avito;
            productId = match.Groups[1].Value;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Канонический хост маркетплейса. Мобильные поддомены и apex-хосты редиректят,
    /// а резолверы редиректы не проходят, поэтому фетч идёт по каноническому хосту.
    /// </summary>
    public static string CanonicalHost(Marketplace marketplace) => marketplace switch
    {
        Marketplace.Wildberries => "www.wildberries.ru",
        Marketplace.Ozon => "www.ozon.ru",
        Marketplace.YandexMarket => "market.yandex.ru",
        Marketplace.Avito => "www.avito.ru",
        _ => throw new ArgumentOutOfRangeException(nameof(marketplace), marketplace, "Unknown marketplace."),
    };

    /// <summary>
    /// Возвращает ссылку с каноническим хостом маркетплейса. Меняется только хост;
    /// схема, путь и query сохраняются. Канонический хост — из allowlist, периметр не расширяется.
    /// </summary>
    public static Uri Canonicalize(Uri source, Marketplace marketplace)
    {
        var host = CanonicalHost(marketplace);
        if (string.Equals(NormalizeHost(source.Host), host, StringComparison.Ordinal))
        {
            return source;
        }

        return new UriBuilder(source) { Host = host }.Uri;
    }

    private static string NormalizeHost(string host) =>
        host.Trim().TrimEnd('.').ToLowerInvariant();

    private static bool IsDomainOrSubdomain(string host, string domain) =>
        host == domain
        || host.EndsWith("." + domain, StringComparison.Ordinal);

    [GeneratedRegex(@"^/catalog/(\d+)(?:/|$)", RegexOptions.CultureInvariant)]
    private static partial Regex WildberriesIdRegex();

    [GeneratedRegex(@"\d+", RegexOptions.CultureInvariant)]
    private static partial Regex DigitsRegex();

    // Короткая ссылка Ozon: /t/{code}, код — непустой сегмент пути.
    [GeneratedRegex(@"^/t/([^/]+)", RegexOptions.CultureInvariant)]
    private static partial Regex OzonShortLinkRegex();

    // Совпадение только для сегмента пути, состоящего целиком из цифр.
    [GeneratedRegex(@"/(\d+)(?=/|$)", RegexOptions.CultureInvariant)]
    private static partial Regex NumericSegmentRegex();

    // Авито: id объявления — хвостовой `_<цифры>` последнего сегмента пути.
    [GeneratedRegex(@"_(\d+)/?$", RegexOptions.CultureInvariant)]
    private static partial Regex AvitoIdRegex();
}
