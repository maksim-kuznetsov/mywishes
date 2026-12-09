namespace MyWishes.Api.Features.Products;

/// <summary>Поддерживаемые маркетплейсы для импорта желаний.</summary>
public enum Marketplace
{
    Wildberries,
    Ozon,
    YandexMarket,
    Avito,
}

public static class MarketplaceExtensions
{
    /// <summary>Стабильный машинный идентификатор провайдера для хранения в БД/коде.</summary>
    public static string ToProvider(this Marketplace marketplace) => marketplace switch
    {
        Marketplace.Wildberries => "wildberries",
        Marketplace.Ozon => "ozon",
        Marketplace.YandexMarket => "yandexmarket",
        Marketplace.Avito => "avito",
        _ => throw new ArgumentOutOfRangeException(
            nameof(marketplace), marketplace, "Unknown marketplace."),
    };
}
