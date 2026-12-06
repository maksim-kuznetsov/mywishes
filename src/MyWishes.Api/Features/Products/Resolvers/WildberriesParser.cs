using System.Text.Json;

namespace MyWishes.Api.Features.Products.Resolvers;

/// <summary>
/// Разбирает JSON публичного API Wildberries (v2/v4) и собирает ссылку на изображение
/// по значению <c>nm</c> (id товара). Чистая логика без сети и DI.
/// </summary>
public static class WildberriesParser
{
    // Границы vol → номер basket-хоста (Wildberries CDN).
    private static readonly (long MaxVol, int Host)[] HostBands =
    [
        (143, 1), (287, 2), (431, 3), (719, 4), (1007, 5), (1061, 6),
        (1115, 7), (1169, 8), (1313, 9), (1601, 10), (1655, 11), (1919, 12),
        (2045, 13), (2189, 14), (2405, 15), (2621, 16), (2837, 17), (3053, 18),
        (3269, 19), (3485, 20),
    ];

    /// <summary>
    /// Разбирает ответ Wildberries и возвращает <see cref="ProductInfo"/> или <c>null</c>,
    /// если список <c>data.products</c> пуст либо товар не содержит полезных данных.
    /// Цена приходит в копейках и делится на 100.
    /// </summary>
    public static ProductInfo? Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }

        using (document)
        {
            if (!document.RootElement.TryGetProperty("data", out var data)
                || !data.TryGetProperty("products", out var products)
                || products.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var product = products.EnumerateArray().FirstOrDefault();
            if (product.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var name = ReadString(product, "name");
            var brand = ReadString(product, "brand");

            string? title = name;
            if (name is not null && brand is not null
                && !name.Contains(brand, StringComparison.OrdinalIgnoreCase))
            {
                title = $"{name} {brand}";
            }

            title ??= brand;

            var price = ReadKopeckPrice(product);

            var nm = ReadLong(product, "id") ?? ReadLong(product, "root");
            var imageUrl = nm is { } value ? BuildImageUrl(value) : null;

            if (title is null && imageUrl is null && price is null)
            {
                return null;
            }

            return new ProductInfo(title, imageUrl, price, "RUB");
        }
    }

    /// <summary>
    /// Собирает URL изображения товара по его <paramref name="nm"/> (id).
    /// </summary>
    public static string BuildImageUrl(long nm)
    {
        var vol = nm / 100000;
        var part = nm / 1000;
        var host = ResolveBasket(vol);

        return $"https://basket-{host:D2}.wbbasket.ru/vol{vol}/part{part}/{nm}/images/big/1.webp";
    }

    private static int ResolveBasket(long vol)
    {
        foreach (var (maxVol, host) in HostBands)
        {
            if (vol <= maxVol)
            {
                return host;
            }
        }

        return 21;
    }

    private static decimal? ReadKopeckPrice(JsonElement product)
    {
        if (product.TryGetProperty("sizes", out var sizes) && sizes.ValueKind == JsonValueKind.Array)
        {
            foreach (var size in sizes.EnumerateArray())
            {
                if (size.TryGetProperty("price", out var price)
                    && price.ValueKind == JsonValueKind.Object
                    && ReadLong(price, "product") is { } kopecks)
                {
                    return kopecks / 100m;
                }
            }
        }

        var fallback = ReadLong(product, "salePriceU") ?? ReadLong(product, "priceU");
        return fallback is { } value ? value / 100m : null;
    }

    private static string? ReadString(JsonElement node, string property)
    {
        if (!node.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var text = value.GetString();
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    private static long? ReadLong(JsonElement node, string property)
    {
        if (!node.TryGetProperty(property, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number))
        {
            return number;
        }

        return null;
    }
}
