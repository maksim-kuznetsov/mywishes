using System.Globalization;
using System.Text.Json;
using AngleSharp.Html.Parser;

namespace MyWishes.Api.Features.Products.Resolvers;

/// <summary>
/// Извлекает данные о товаре из HTML страницы маркетплейса: сначала OpenGraph
/// (<c>og:title</c>/<c>og:image</c>), затем JSON-LD <c>Product</c>.
/// <c>og:*</c> имеет приоритет над JSON-LD. Чистая функция без сети и DI.
/// </summary>
public static class OpenGraphReader
{
    /// <summary>
    /// Разбирает HTML и возвращает <see cref="ProductInfo"/> или <c>null</c>, если не найдено
    /// ни заголовка, ни картинки, ни цены.
    /// </summary>
    public static ProductInfo? Parse(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        var document = new HtmlParser().ParseDocument(html);

        var title = MetaContent(document, "og:title");
        var image = MetaContent(document, "og:image");

        string? ldName = null;
        string? ldImage = null;
        decimal? ldPrice = null;
        string? ldCurrency = null;

        foreach (var script in document.QuerySelectorAll("script[type='application/ld+json']"))
        {
            if (string.IsNullOrWhiteSpace(script.TextContent))
            {
                continue;
            }

            JsonDocument json;
            try
            {
                json = JsonDocument.Parse(script.TextContent);
            }
            catch (JsonException)
            {
                // Некорректный JSON-LD не должен ломать разбор остальной страницы.
                continue;
            }

            using (json)
            {
                foreach (var product in EnumerateProducts(json.RootElement))
                {
                    ldName ??= ReadString(product, "name");
                    ldImage ??= ReadImage(product);

                    if (ldPrice is null
                        && product.TryGetProperty("offers", out var offers)
                        && FirstOffer(offers) is { } offer)
                    {
                        ldPrice ??= ReadDecimal(offer, "price");
                        ldCurrency ??= ReadString(offer, "priceCurrency");
                    }
                }
            }
        }

        title ??= ldName;
        image ??= ldImage;

        if (title is null && image is null && ldPrice is null)
        {
            return null;
        }

        return new ProductInfo(title, image, ldPrice, ldCurrency);
    }

    private static string? MetaContent(AngleSharp.Dom.IDocument document, string property)
    {
        var element = document.QuerySelector($"meta[property='{property}']")
            ?? document.QuerySelector($"meta[name='{property}']");

        var content = element?.GetAttribute("content");
        return string.IsNullOrWhiteSpace(content) ? null : content.Trim();
    }

    private static IEnumerable<JsonElement> EnumerateProducts(JsonElement node)
    {
        switch (node.ValueKind)
        {
            case JsonValueKind.Array:
                foreach (var item in node.EnumerateArray())
                {
                    foreach (var product in EnumerateProducts(item))
                    {
                        yield return product;
                    }
                }

                break;

            case JsonValueKind.Object:
                if (node.TryGetProperty("@graph", out var graph) && graph.ValueKind == JsonValueKind.Array)
                {
                    foreach (var product in EnumerateProducts(graph))
                    {
                        yield return product;
                    }
                }
                else if (IsProduct(node))
                {
                    yield return node;
                }

                break;
        }
    }

    private static bool IsProduct(JsonElement node)
    {
        if (!node.TryGetProperty("@type", out var type))
        {
            return false;
        }

        return type.ValueKind switch
        {
            JsonValueKind.String => IsProductType(type.GetString()),
            JsonValueKind.Array => type.EnumerateArray().Any(
                t => t.ValueKind == JsonValueKind.String && IsProductType(t.GetString())),
            _ => false,
        };
    }

    private static bool IsProductType(string? value) =>
        string.Equals(value, "Product", StringComparison.OrdinalIgnoreCase);

    private static JsonElement? FirstOffer(JsonElement offers)
    {
        switch (offers.ValueKind)
        {
            case JsonValueKind.Array:
                foreach (var item in offers.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.Object)
                    {
                        return item;
                    }
                }

                return null;

            case JsonValueKind.Object:
                return offers;

            default:
                return null;
        }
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

    private static decimal? ReadDecimal(JsonElement node, string property)
    {
        if (!node.TryGetProperty(property, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number))
        {
            return number;
        }

        if (value.ValueKind == JsonValueKind.String
            && decimal.TryParse(value.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }

        return null;
    }

    private static string? ReadImage(JsonElement node)
    {
        if (!node.TryGetProperty("image", out var image))
        {
            return null;
        }

        return image.ValueKind switch
        {
            JsonValueKind.String => NormalizeUrl(image.GetString()),
            JsonValueKind.Array => image.EnumerateArray()
                .Where(i => i.ValueKind == JsonValueKind.String)
                .Select(i => NormalizeUrl(i.GetString()))
                .FirstOrDefault(url => url is not null),
            JsonValueKind.Object => ReadString(image, "url"),
            _ => null,
        };
    }

    private static string? NormalizeUrl(string? url) =>
        string.IsNullOrWhiteSpace(url) ? null : url.Trim();
}
