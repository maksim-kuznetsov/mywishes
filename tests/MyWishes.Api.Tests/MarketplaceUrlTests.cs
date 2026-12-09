using System.Net;
using MyWishes.Api.Features.Products;

namespace MyWishes.Api.Tests;

public class MarketplaceUrlTests
{
    [Theory]
    [InlineData("https://www.wildberries.ru/catalog/150129790/detail.aspx", Marketplace.Wildberries, "150129790")]
    [InlineData("https://wb.ru/catalog/150129790/detail.aspx", Marketplace.Wildberries, "150129790")]
    [InlineData("https://www.ozon.ru/product/naushniki-1234567890/", Marketplace.Ozon, "1234567890")]
    [InlineData("https://www.ozon.ru:443/product/x-1/", Marketplace.Ozon, "1")]
    [InlineData("https://ozon.ru/t/9ic0TPk", Marketplace.Ozon, "9ic0TPk")]
    [InlineData("https://ozon.ru/t/AbCdEf", Marketplace.Ozon, "AbCdEf")]
    [InlineData("https://market.yandex.ru/product--naushniki/1728212345", Marketplace.YandexMarket, "1728212345")]
    [InlineData("https://market.yandex.ru/card/pylesos-pioneer-vc460s/102326853843", Marketplace.YandexMarket, "102326853843")]
    [InlineData("https://www.avito.ru/chelyabinsk/akvarium/akvarium_dlya_rybok_malenkiy_45l_8580821513", Marketplace.Avito, "8580821513")]
    [InlineData("https://www.avito.ru/moskva/telefony/iphone_15_pro_1234567890?context=abc", Marketplace.Avito, "1234567890")]
    [InlineData("https://www.avito.ru/moskva/telefony/iphone_15_1234567890/", Marketplace.Avito, "1234567890")]
    public void TryParse_extracts_marketplace_and_id(string url, Marketplace expected, string id)
    {
        Assert.True(MarketplaceHosts.TryParse(url, out var marketplace, out var productId));
        Assert.Equal(expected, marketplace);
        Assert.Equal(id, productId);
    }

    [Theory]
    [InlineData("https://evilwildberries.ru/catalog/1/detail.aspx")]
    [InlineData("https://wildberries.ru.evil.com/catalog/1/detail.aspx")]
    [InlineData("https://example.com/product/1")]
    [InlineData("https://www.ozon.ru/category/telefony/")]
    [InlineData("https://user:pass@www.wildberries.ru/catalog/1/detail.aspx")]
    [InlineData("https://www.ozon.ru:8443/product/x-1/")]
    [InlineData("http://www.wildberries.ru/catalog/150129790/detail.aspx")]
    [InlineData("https://www.avito.ru/moskva/noutbuki")]
    [InlineData("https://www.avito.ru/brands/apple_moscow")]
    public void TryParse_rejects_non_marketplace_or_missing_id(string url)
        => Assert.False(MarketplaceHosts.TryParse(url, out _, out _));

    [Theory]
    [InlineData("evilwildberries.ru", false)]
    [InlineData("wildberries.ru.evil.com", false)]
    [InlineData("www.wildberries.ru", true)]
    [InlineData("wildberries.ru", true)]
    [InlineData("market.yandex.ru", true)]
    [InlineData("www.avito.ru", true)]
    [InlineData("avito.ru", true)]
    [InlineData("avito.ru.evil.com", false)]
    public void IsAllowedHost_is_label_boundary_safe(string host, bool expected)
        => Assert.Equal(expected, MarketplaceHosts.IsAllowedHost(host));

    [Theory]
    [InlineData("https://m.avito.ru/moskva/x_123", Marketplace.Avito, "https://www.avito.ru/moskva/x_123")]
    [InlineData("https://avito.ru/moskva/x_123", Marketplace.Avito, "https://www.avito.ru/moskva/x_123")]
    [InlineData("https://www.avito.ru/moskva/x_123", Marketplace.Avito, "https://www.avito.ru/moskva/x_123")]
    [InlineData("https://m.ozon.ru/product/x-1/", Marketplace.Ozon, "https://www.ozon.ru/product/x-1/")]
    [InlineData("https://ozon.ru/product/x-1/?a=1", Marketplace.Ozon, "https://www.ozon.ru/product/x-1/?a=1")]
    [InlineData("https://m.market.yandex.ru/product--x/1", Marketplace.YandexMarket, "https://market.yandex.ru/product--x/1")]
    [InlineData("https://wb.ru/catalog/1/detail.aspx", Marketplace.Wildberries, "https://www.wildberries.ru/catalog/1/detail.aspx")]
    [InlineData("https://m.wildberries.ru/catalog/1/detail.aspx", Marketplace.Wildberries, "https://www.wildberries.ru/catalog/1/detail.aspx")]
    public void Canonicalize_maps_mobile_and_apex_to_canonical_host(string url, Marketplace marketplace, string expected)
        => Assert.Equal(expected, MarketplaceHosts.Canonicalize(new Uri(url), marketplace).AbsoluteUri);

    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("10.0.0.5", true)]
    [InlineData("192.168.1.1", true)]
    [InlineData("169.254.169.254", true)]
    [InlineData("100.64.0.1", true)]
    [InlineData("8.8.8.8", false)]
    [InlineData("151.101.1.1", false)]
    public void NetworkGuard_blocks_private_and_reserved(string ip, bool blocked)
        => Assert.Equal(blocked, NetworkGuard.IsPrivateOrReserved(IPAddress.Parse(ip)));

    [Fact]
    public void NetworkGuard_blocks_ipv6_loopback_and_ula()
    {
        Assert.True(NetworkGuard.IsPrivateOrReserved(IPAddress.Parse("::1")));
        Assert.True(NetworkGuard.IsPrivateOrReserved(IPAddress.Parse("fc00::1")));
        Assert.False(NetworkGuard.IsPrivateOrReserved(IPAddress.Parse("2606:4700:4700::1111")));
    }
}
