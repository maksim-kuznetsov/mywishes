using MyWishes.Api.Features.Products;
using MyWishes.Api.Features.Products.Resolvers;

namespace MyWishes.Api.Tests;

public class ProductParsingTests
{
    private const string OzonHtml = """
        <html><head>
        <meta property="og:title" content="Наушники Sony WH-1000XM5">
        <meta property="og:image" content="https://ir.ozone.ru/s3/multimedia-1/123.jpg">
        <script type="application/ld+json">
        {"@type":"Product","name":"Наушники Sony","image":"https://ir.ozone.ru/x.jpg",
         "offers":{"price":"29990","priceCurrency":"RUB"}}
        </script>
        </head></html>
        """;

    [Fact]
    public void OpenGraph_parses_og_and_jsonld()
    {
        var info = OpenGraphReader.Parse(OzonHtml);
        Assert.NotNull(info);
        Assert.Equal("Наушники Sony WH-1000XM5", info!.Title);       // og:title приоритетнее
        Assert.Equal("https://ir.ozone.ru/s3/multimedia-1/123.jpg", info.ImageUrl);
        Assert.Equal(29990m, info.Price);
        Assert.Equal("RUB", info.Currency);
    }

    [Fact]
    public void OpenGraph_returns_null_on_captcha_page_without_metadata()
        => Assert.Null(OpenGraphReader.Parse("<html><body>Доступ ограничен</body></html>"));

    private const string WbJson = """
        {"data":{"products":[{"name":"Кроссовки Nike","brand":"Nike",
         "sizes":[{"price":{"product":4999000,"total":9990000}}]}]}}
        """;

    [Fact]
    public void Wildberries_parses_name_price_and_currency()
    {
        var info = WildberriesParser.Parse(WbJson);
        Assert.NotNull(info);
        Assert.Contains("Nike", info!.Title);
        Assert.Equal(49990m, info.Price);   // product/100 (копейки)
        Assert.Equal("RUB", info.Currency);
    }

    [Fact]
    public void Wildberries_returns_null_on_empty_payload()
        => Assert.Null(WildberriesParser.Parse("""{"data":{"products":[]}}"""));

    [Fact]
    public void Wildberries_image_url_uses_basket_formula()
        => Assert.Equal(
            "https://basket-10.wbbasket.ru/vol1501/part150129/150129790/images/big/1.webp",
            WildberriesParser.BuildImageUrl(150129790));

    private const string AvitoHtml = """
        <html><head>
        <meta property="og:title" content="Аквариум для рыбок 4,5л">
        <meta property="og:image" content="https://www.avito.ru/img/share/auto/60187995490">
        <script type="application/ld+json">
        {"@context":"https://schema.org","@graph":[{"@type":"Product","name":"Аквариум для рыбок 4,5л","sku":"8580821513",
         "offers":{"@type":"Offer","price":"1400","priceCurrency":"RUB"},
         "image":["https://www.avito.ru/img/share/auto/60187995490"]}]}
        </script>
        </head></html>
        """;

    [Fact]
    public void Avito_parses_graph_jsonld()
    {
        var info = OpenGraphReader.Parse(AvitoHtml);
        Assert.NotNull(info);
        Assert.Equal("Аквариум для рыбок 4,5л", info!.Title);
        Assert.Equal("https://www.avito.ru/img/share/auto/60187995490", info.ImageUrl);
        Assert.Equal(1400m, info.Price);
        Assert.Equal("RUB", info.Currency);
    }
}
