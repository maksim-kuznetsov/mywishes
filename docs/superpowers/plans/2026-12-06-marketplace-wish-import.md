# MyWishes — Marketplace wish import Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Дать владельцу добавлять желание по ссылке с маркетплейса: бэкенд подтягивает название/картинку/цену (WB через JSON, Ozon/Яндекс.Маркет через OpenGraph/JSON-LD), фронт заполняет форму.

**Architecture:** Новый feature-folder `Features/Products`: эндпоинт `POST /api/products/resolve` → оркестратор `MarketplaceResolver` выбирает адаптер `IProductResolver` по allowlist-домену, клампит значения под лимиты формы, кэширует и на любой неудаче отдаёт `200 resolved:false`. Наружу ходит только через `HttpClient` с SSRF-харденингом (allowlist по границе метки, без редиректов, блок приватных IP, таймаут/лимит размера). Фронт — модуль `features/products` + кнопка в `WishItemForm`.

**Tech Stack:** .NET 10 Minimal API, FluentValidation, `IHttpClientFactory`, `IMemoryCache`, AngleSharp (HTML/JSON-LD), xUnit + `WebApplicationFactory` + Testcontainers; React 19 + TanStack Query + react-hook-form/zod + i18next + Vitest.

**Spec:** `docs/superpowers/specs/2026-12-06-marketplace-wish-import-design.md`

## Global Constraints

- Тесты бэкенда: `dotnet test MyWishes.slnx` (точечно — `--filter "FullyQualifiedName~<Class>"`). Тест-окружение — `Development`.
- **Никаких сетевых запросов в тестах:** адаптеры тестируются через подставной `HttpMessageHandler`; интеграционные — через подставной `IProductResolver`.
- Ошибки API — формат `{ error: { code, message, fields? } }` (`ApiError`).
- Владелец-only: `RequireAuthorization()` + `AntiforgeryEndpointFilter` (POST).
- Контракт ответа: `provider`, `resolved`, `title`, `imageUrl`, `price`, `currency` (все nullable, кроме `resolved`).
- `resolved = title != null || imageUrl != null || price != null` (`currency` в счёт не идёт).
- При неудаче — `200`, все data-поля `null`.
- Кламп: `title` ≤ 300 символов (обрезаем), `imageUrl` ≤ 1000 (длиннее — отбрасываем). Лимиты `zod`/FluentValidation/EF **не** меняем.
- Не-RUB `price` в форму не подставляем.
- Allowlist v1 (совпадение по границе метки, только https): `wildberries.ru`, `wb.ru`, `ozon.ru`, `market.yandex.ru`.
- Флаг `Resolvers:Enabled` (дефолт `true`); при `false` эндпоинт не регистрируется → `404`.
- Фронтенд: `npm run lint`, `npm run build`, `npm run test` в `web/`.

## Review Focus

Входные классы/режимы, которые спека подразумевает, но никакая задача явно не тестирует; каждому ниже сопоставлен тест в задаче-владельце:

1. **Чужая валюта цены.** Ozon/Яндекс могут отдать USD/KZT; сохранение под видом RUB незаметно портит деньги → тест в Task 6 (`applyResolved` пропускает не-RUB цену).
2. **Слишком длинные значения.** Реальные `title`/`imageUrl` маркетплейса длиннее лимитов формы → сабмит молча блокируется → тест в Task 4 (кламп `title`/сброс `imageUrl`).
3. **Похожий хост.** `evilwildberries.ru` / `wildberries.ru.evil.com` не должны проходить allowlist (SSRF/фишинг) → тест в Task 1.
4. **Приватный/loopback URL.** `http://169.254.169.254/`, `http://localhost/` не должны фетчиться → тест в Task 1 (`NetworkGuard`).
5. **Капча-страница (200 без метаданных).** Маркетплейс вернул 200, но данных нет → не ошибка, а `resolved:false` → тест в Task 3 (адаптер возвращает `null`).

---

### Task 1: Allowlist, разбор ссылки и сетевой guard (чистая логика)

**Files:**
- Create: `src/MyWishes.Api/Features/Products/Marketplace.cs`
- Create: `src/MyWishes.Api/Features/Products/MarketplaceHosts.cs`
- Create: `src/MyWishes.Api/Features/Products/NetworkGuard.cs`
- Test: `tests/MyWishes.Api.Tests/MarketplaceUrlTests.cs`

**Interfaces:**
- Produces:
  - `public enum Marketplace { Wildberries, Ozon, YandexMarket }`
  - `public static class MarketplaceExtensions { public static string ToProvider(this Marketplace m); }` → `"wildberries"`/`"ozon"`/`"yandexmarket"`.
  - `public static class MarketplaceHosts { public static bool IsAllowedHost(string host); public static bool TryParse(string url, out Marketplace marketplace, out string productId); }`
  - `public static class NetworkGuard { public static bool IsPrivateOrReserved(System.Net.IPAddress address); }`

- [ ] **Step 1: Write failing tests**

```csharp
using System.Net;
using MyWishes.Api.Features.Products;

namespace MyWishes.Api.Tests;

public class MarketplaceUrlTests
{
    [Theory]
    [InlineData("https://www.wildberries.ru/catalog/150129790/detail.aspx", Marketplace.Wildberries, "150129790")]
    [InlineData("https://wb.ru/catalog/150129790/detail.aspx", Marketplace.Wildberries, "150129790")]
    [InlineData("https://www.ozon.ru/product/naushniki-1234567890/", Marketplace.Ozon, "1234567890")]
    [InlineData("https://market.yandex.ru/product--naushniki/1728212345", Marketplace.YandexMarket, "1728212345")]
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
    public void TryParse_rejects_non_marketplace_or_missing_id(string url)
        => Assert.False(MarketplaceHosts.TryParse(url, out _, out _));

    [Theory]
    [InlineData("evilwildberries.ru", false)]
    [InlineData("wildberries.ru.evil.com", false)]
    [InlineData("www.wildberries.ru", true)]
    [InlineData("wildberries.ru", true)]
    [InlineData("market.yandex.ru", true)]
    public void IsAllowedHost_is_label_boundary_safe(string host, bool expected)
        => Assert.Equal(expected, MarketplaceHosts.IsAllowedHost(host));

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
```

- [ ] **Step 2: Run tests, verify they fail**

Run: `dotnet test MyWishes.slnx --filter "FullyQualifiedName~MarketplaceUrlTests"`
Expected: FAIL (типы не найдены / не компилируется).

- [ ] **Step 3: Implement**

`Marketplace.cs`: enum + `ToProvider` switch.
`MarketplaceHosts.cs`:
- `Allowed = ["wildberries.ru","wb.ru","ozon.ru","market.yandex.ru"]`.
- `IsAllowedHost(host)`: нормализовать в нижний регистр; `true`, если `host == domain` или `host.EndsWith("." + domain, StringComparison.Ordinal)`.
- `TryParse(url, out marketplace, out productId)`: `Uri.TryCreate(url, Absolute)` → только `http`/`https`; если `!IsAllowedHost(uri.Host)` → `false`. Определить провайдер по суффиксу хоста (`wildberries.ru`/`wb.ru` → WB; `ozon.ru` → Ozon; `market.yandex.ru` → YM). Извлечь **только цифровой** id: WB — первый сегмент `\d+` после `/catalog/`; Ozon — последняя группа цифр в пути (`/product/{slug}-{id}/`); YM — последний цифровой сегмент (`/product--{slug}/{id}`). Если цифр нет → `false`. Использовать `[GeneratedRegex]`.
`NetworkGuard.cs`: `IsPrivateOrReserved(IPAddress)` — блокировать `IsLoopback`, `IsIPv6LinkLocal`/`fc00::/7`, IPv4 в `10/8`, `172.16/12`, `192.168/16`, `127/8`, `169.254/16`, `100.64/10`, multicast/broadcast, `0.0.0.0`, и IPv6 `::1`, `fe80::/10`, `fc00::/7`.

- [ ] **Step 4: Run tests, verify pass**

Run: `dotnet test MyWishes.slnx --filter "FullyQualifiedName~MarketplaceUrlTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/MyWishes.Api/Features/Products tests/MyWishes.Api.Tests/MarketplaceUrlTests.cs
git commit -m "feat(products): marketplace url allowlist + network guard"
```

---

### Task 2: Парсеры OpenGraph/JSON-LD и WB JSON

**Files:**
- Modify: `src/MyWishes.Api/MyWishes.Api.csproj` (add `AngleSharp`)
- Create: `src/MyWishes.Api/Features/Products/ProductInfo.cs`
- Create: `src/MyWishes.Api/Features/Products/Resolvers/OpenGraphReader.cs`
- Create: `src/MyWishes.Api/Features/Products/Resolvers/WildberriesParser.cs`
- Test: `tests/MyWishes.Api.Tests/ProductParsingTests.cs`

**Interfaces:**
- Consumes: `Marketplace` (Task 1).
- Produces:
  - `public sealed record ProductInfo(string? Title, string? ImageUrl, decimal? Price, string? Currency);`
  - `public static class OpenGraphReader { public static ProductInfo? Parse(string html); }` — берёт `og:title`/`og:image` и JSON-LD `Product` (`name`, `image`, `offers.price`, `offers.priceCurrency`); `og:*` приоритетнее.
  - `public static class WildberriesParser { public static ProductInfo? Parse(string json); public static string BuildImageUrl(long nm); }`

- [ ] **Step 1: Write failing tests**

```csharp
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
            "https://basket-17.wbbasket.ru/vol1501/part150129/150129790/images/big/1.webp",
            WildberriesParser.BuildImageUrl(150129790));
}
```

- [ ] **Step 2: Run tests, verify they fail**

Run: `dotnet test MyWishes.slnx --filter "FullyQualifiedName~ProductParsingTests"`
Expected: FAIL (типы не найдены).

- [ ] **Step 3: Add package + implement**

В `MyWishes.Api.csproj`:
```xml
<PackageReference Include="AngleSharp" Version="1.*" />
```
`OpenGraphReader.Parse(html)`: `new HtmlParser().ParseDocument(html)`; собрать `ProductInfo?` из `<meta property="og:title"|"og:image">`; если пусто — попробовать JSON-LD `<script type="application/ld+json">` (`@type == "Product"` или массив), взять `name`/`image`/`offers.price`/`offers.priceCurrency`. Вернуть `null`, если ни заголовка, ни картинки, ни цены нет. Парсинг JSON — `System.Text.Json`.
`WildberriesParser.Parse(json)`: `data.products[0]` → `name` (+ `brand` при наличии), `sizes[0].price.product` (копейки / 100 → `decimal`); `ImageUrl` собрать через `BuildImageUrl(nm)` — но `nm` в JSON есть (`id`/`root`); если `nm` нет — `ImageUrl = null`. `Currency = "RUB"`. `null`, если `products` пуст.
`BuildImageUrl(nm)`: `vol = nm/100000`, `part = nm/1000`, хост `basket-{NN}.wbbasket.ru` по таблице диапазонов `vol` (`<=143 → 01`, `<=287 → 02`, `<=431 → 03`, `<=719 → 04`, `<=1007 → 05`, `<=1061 → 06`, `<=1115 → 07`, `<=1169 → 08`, `<=1313 → 09`, `<=1601 → 10`, `<=1655 → 11`, `<=1919 → 12`, `<=2045 → 13`, `<=2189 → 14`, `<=2405 → 15`, `<=2621 → 16`, `<=2837 → 17`, `<=3053 → 18`, `<=3269 → 19`, `<=3485 → 20`, иначе `21`). Формат: `https://basket-{NN}.wbbasket.ru/vol{vol}/part{part}/{nm}/images/big/1.webp`. **Проверить формулу на 1 реальном id**; при расхождении — вернуть `ImageUrl = null` и положиться на фоллбэк.

- [ ] **Step 4: Run tests, verify pass**

Run: `dotnet test MyWishes.slnx --filter "FullyQualifiedName~ProductParsingTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/MyWishes.Api/MyWishes.Api.csproj src/MyWishes.Api/Features/Products/ProductInfo.cs src/MyWishes.Api/Features/Products/Resolvers tests/MyWishes.Api.Tests/ProductParsingTests.cs
git commit -m "feat(products): opengraph/jsonld and wildberries parsers"
```

---

### Task 3: HTTP-адаптеры маркетплейсов

**Files:**
- Create: `src/MyWishes.Api/Features/Products/IProductResolver.cs`
- Create: `src/MyWishes.Api/Features/Products/Resolvers/WildberriesResolver.cs`
- Create: `src/MyWishes.Api/Features/Products/Resolvers/OzonResolver.cs`
- Create: `src/MyWishes.Api/Features/Products/Resolvers/YandexMarketResolver.cs`
- Create: `src/MyWishes.Api/Features/Products/Http/LimitedRead.cs`
- Create: `src/MyWishes.Api/Features/Products/Http/SsrfGuardHandler.cs`
- Test: `tests/MyWishes.Api.Tests/ProductResolverTests.cs`

**Interfaces:**
- Consumes: `Marketplace` (Task 1), `ProductInfo`, `OpenGraphReader`, `WildberriesParser` (Task 2), `NetworkGuard` (Task 1).
- Produces:
  - `public interface IProductResolver { Marketplace Marketplace { get; } Task<ProductInfo?> ResolveAsync(string productId, Uri source, CancellationToken ct); }`
  - `public sealed class WildberriesResolver(HttpClient http) : IProductResolver`
  - `public sealed class OzonResolver(HttpClient http) : IProductResolver`
  - `public sealed class YandexMarketResolver(HttpClient http) : IProductResolver`
  - `public static class LimitedRead { public static Task<string> AsStringAsync(HttpContent content, int maxBytes, CancellationToken ct); }`
  - `public sealed class SsrfGuardHandler : DelegatingHandler { protected override Task<HttpResponseMessage> SendAsync(...); }`

- [ ] **Step 1: Write failing tests**

```csharp
using System.Net;
using MyWishes.Api.Features.Products;
using MyWishes.Api.Features.Products.Resolvers;

namespace MyWishes.Api.Tests;

public class ProductResolverTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public Uri? LastUri;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            LastUri = r.RequestUri;
            return Task.FromResult(responder(r));
        }
    }

    private static HttpClient Client(StubHandler handler) => new(handler);

    [Fact]
    public async Task Wildberries_hits_card_api_and_parses()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"data":{"products":[{"name":"Кроссовки Nike","id":150129790,"sizes":[{"price":{"product":4999000}}]}]}}""")
        });
        var resolver = new WildberriesResolver(Client(handler));

        var info = await resolver.ResolveAsync("150129790", new Uri("https://www.wildberries.ru/catalog/150129790/detail.aspx"), default);

        Assert.NotNull(info);
        Assert.Equal(49990m, info!.Price);
        Assert.Contains("card.wb.ru", handler.LastUri!.Host);
    }

    [Fact]
    public async Task Ozon_parses_opengraph_from_product_page()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<meta property=\"og:title\" content=\"Телефон\"><meta property=\"og:image\" content=\"https://ir.ozone.ru/x.jpg\">")
        });
        var resolver = new OzonResolver(Client(handler));

        var info = await resolver.ResolveAsync("1234567890", new Uri("https://www.ozon.ru/product/x-1234567890/"), default);

        Assert.NotNull(info);
        Assert.Equal("Телефон", info!.Title);
    }

    [Fact]
    public async Task Adapter_returns_null_on_captcha_status()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden)
        {
            Content = new StringContent("blocked")
        });
        var resolver = new OzonResolver(Client(handler));
        Assert.Null(await resolver.ResolveAsync("1", new Uri("https://www.ozon.ru/product/x-1/"), default));
    }

    [Fact]
    public async Task Ssrf_guard_blocks_loopback_host()
    {
        var inner = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var guarded = new HttpClient(new SsrfGuardHandler { InnerHandler = inner });
        await Assert.ThrowsAsync<HttpRequestException>(() => guarded.GetAsync("http://127.0.0.1/"));
    }
}
```

- [ ] **Step 2: Run tests, verify they fail**

Run: `dotnet test MyWishes.slnx --filter "FullyQualifiedName~ProductResolverTests"`
Expected: FAIL (типы не найдены).

- [ ] **Step 3: Implement**

- `LimitedRead.AsStringAsync`: читать `Stream`, копировать не более `maxBytes` (`byte[]` буфер), декодировать UTF-8; обрыв по лимиту — не ошибка.
- `WildberriesResolver`: **актуализировано 2026-12-07 — сначала** GET `source` (`HttpRequestMessage` с crawler `User-Agent`) → 2xx → `OpenGraphReader.Parse`; при `null` — **резерв** `https://card.wb.ru/cards/v2/detail?...&nm={productId}` (только цифры id; иначе `null`), `WildberriesParser.Parse`. UA задаётся на запрос, чтобы перекрыть глобальный браузерный UA. (Исходный порядок «card-API сначала» отменён — см. актуализацию в конце плана.)
- `OzonResolver` / `YandexMarketResolver`: GET `source` (браузерный UA ставится глобально в Program) с ограничением размера → 2xx → `OpenGraphReader.Parse`, иначе `null`. Оба ловят `HttpRequestException`/`TaskCanceledException` и возвращают `null`.
- `SsrfGuardHandler.SendAsync`: `request.RequestUri.Host` → `Dns.GetHostAddressesAsync`; если **любой** адрес `NetworkGuard.IsPrivateOrReserved` → `throw new HttpRequestException("blocked")`; схема обязана быть `https` (кроме тестов с `http`? — проверку схемы делаем на уровне эндпоинта/TryParse, в guard только IP). Пропускать запрос дальше через `base.SendAsync`.

- [ ] **Step 4: Run tests, verify pass**

Run: `dotnet test MyWishes.slnx --filter "FullyQualifiedName~ProductResolverTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/MyWishes.Api/Features/Products tests/MyWishes.Api.Tests/ProductResolverTests.cs
git commit -m "feat(products): marketplace http resolvers + ssrf guard"
```

---

### Task 4: Оркестратор, кламп и кэш

**Files:**
- Create: `src/MyWishes.Api/Features/Products/ProductContracts.cs`
- Create: `src/MyWishes.Api/Features/Products/MarketplaceResolver.cs`
- Test: `tests/MyWishes.Api.Tests/MarketplaceResolverTests.cs`

**Interfaces:**
- Consumes: `IProductResolver`, `ProductInfo` (Task 3/2), `Marketplace` + `ToProvider` (Task 1).
- Produces:
  - `public record ResolvedProductResponse(string? Provider, bool Resolved, string? Title, string? ImageUrl, decimal? Price, string? Currency);`
  - `public sealed class MarketplaceResolver(IEnumerable<IProductResolver> resolvers, IMemoryCache cache, ILogger<MarketplaceResolver> logger)` с `Task<ResolvedProductResponse> ResolveAsync(Marketplace marketplace, string productId, Uri source, CancellationToken ct);`

- [ ] **Step 1: Write failing tests**

```csharp
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using MyWishes.Api.Features.Products;

namespace MyWishes.Api.Tests;

public class MarketplaceResolverTests
{
    private sealed class FakeResolver(Marketplace marketplace, Func<ProductInfo?> produce) : IProductResolver
    {
        public Marketplace Marketplace => marketplace;
        public int Calls;
        public Task<ProductInfo?> ResolveAsync(string id, Uri source, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(produce());
        }
    }

    private static MarketplaceResolver Build(params IProductResolver[] resolvers) =>
        new(resolvers, new MemoryCache(new MemoryCacheOptions()), NullLogger<MarketplaceResolver>.Instance);

    [Fact]
    public async Task Picks_resolver_by_marketplace_and_sets_provider()
    {
        var wb = new FakeResolver(Marketplace.Wildberries, () => new ProductInfo("Krossovki", "https://x/1.webp", 49990m, "RUB"));
        var resolver = Build(wb);

        var result = await resolver.ResolveAsync(Marketplace.Wildberries, "1", new Uri("https://www.wildberries.ru/catalog/1/detail.aspx"), default);

        Assert.True(result.Resolved);
        Assert.Equal("wildberries", result.Provider);
        Assert.Equal("Krossovki", result.Title);
        Assert.Equal(49990m, result.Price);
    }

    [Fact]
    public async Task Failure_maps_to_resolved_false_with_all_nulls()
    {
        var ozon = new FakeResolver(Marketplace.Ozon, () => null);
        var result = await Build(ozon).ResolveAsync(Marketplace.Ozon, "1", new Uri("https://www.ozon.ru/product/x-1/"), default);

        Assert.False(result.Resolved);
        Assert.Equal("ozon", result.Provider);
        Assert.Null(result.Title);
        Assert.Null(result.Price);
        Assert.Null(result.Currency);
    }

    [Fact]
    public async Task Clamps_long_title_and_drops_long_image()
    {
        var longTitle = new string('a', 350);
        var longImage = "https://x/" + new string('b', 1200);
        var ozon = new FakeResolver(Marketplace.Ozon, () => new ProductInfo(longTitle, longImage, null, null));

        var result = await Build(ozon).ResolveAsync(Marketplace.Ozon, "1", new Uri("https://www.ozon.ru/product/x-1/"), default);

        Assert.Equal(300, result.Title!.Length);
        Assert.Null(result.ImageUrl);
    }

    [Fact]
    public async Task Caches_result_within_ttl()
    {
        var wb = new FakeResolver(Marketplace.Wildberries, () => new ProductInfo("T", null, 1m, "RUB"));
        var resolver = Build(wb);
        var uri = new Uri("https://www.wildberries.ru/catalog/1/detail.aspx");

        await resolver.ResolveAsync(Marketplace.Wildberries, "1", uri, default);
        await resolver.ResolveAsync(Marketplace.Wildberries, "1", uri, default);

        Assert.Equal(1, wb.Calls);
    }

    [Fact]
    public async Task Missing_resolver_for_marketplace_returns_resolved_false()
    {
        var result = await Build().ResolveAsync(Marketplace.Ozon, "1", new Uri("https://www.ozon.ru/product/x-1/"), default);
        Assert.False(result.Resolved);
    }
}
```

- [ ] **Step 2: Run tests, verify they fail**

Run: `dotnet test MyWishes.slnx --filter "FullyQualifiedName~MarketplaceResolverTests"`
Expected: FAIL.

- [ ] **Step 3: Implement**

`MarketplaceResolver.ResolveAsync`: ключ кэша `$"{marketplace}:{productId}"`; при наличии в `IMemoryCache` — вернуть. Иначе найти `resolvers.FirstOrDefault(r => r.Marketplace == marketplace)`; если нет — `ResolvedProductResponse(marketplace.ToProvider(), false, null,null,null,null)` (кэшировать). Вызвать `ResolveAsync` в try/catch (`logger.LogWarning` при исключении → `info=null`). Если `info` null → `resolved:false`, все поля null. Иначе: `Title = Clamp(info.Title, 300)`, `ImageUrl = DropIfLonger(info.ImageUrl, 1000)`, `Price = info.Price`, `Currency = info.Price is null ? null : (info.Currency ?? "RUB")`, `Resolved = Title != null || ImageUrl != null || Price != null`. Сохранить в кэш с `TimeSpan.FromMinutes(10)`. Вернуть.

- [ ] **Step 4: Run tests, verify pass**

Run: `dotnet test MyWishes.slnx --filter "FullyQualifiedName~MarketplaceResolverTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/MyWishes.Api/Features/Products/ProductContracts.cs src/MyWishes.Api/Features/Products/MarketplaceResolver.cs tests/MyWishes.Api.Tests/MarketplaceResolverTests.cs
git commit -m "feat(products): resolver orchestrator with clamping and cache"
```

---

### Task 5: Эндпоинт, DI, rate-limit и выключатель

**Files:**
- Create: `src/MyWishes.Api/Features/Products/ProductValidators.cs`
- Create: `src/MyWishes.Api/Features/Products/ProductEndpoints.cs`
- Modify: `src/MyWishes.Api/Program.cs`
- Test: `tests/MyWishes.Api.Tests/ProductEndpointsTests.cs`
- Modify: `tests/MyWishes.Api.Tests/Infrastructure/MyWishesApiFactory.cs` (добавить подкласс-фабрику с подставным `IProductResolver`)

**Interfaces:**
- Consumes: `MarketplaceResolver` (Task 4), `MarketplaceHosts` (Task 1), `ValidationFilter`, `AntiforgeryEndpointFilter`, `ApiError`.
- Produces:
  - `public record ResolveProductRequest(string Url);`
  - `public static class ProductEndpoints { public static IEndpointRouteBuilder MapProductEndpoints(this IEndpointRouteBuilder app); }`
  - Тестовая фабрика `StubProductApiFactory : MyWishesApiFactory` c `public static Func<string, Uri, ProductInfo?> Stub`.

- [ ] **Step 1: Write failing tests**

```csharp
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MyWishes.Api.Features.Products;
using MyWishes.Api.Tests.Infrastructure;

namespace MyWishes.Api.Tests;

public sealed class StubProductApiFactory : MyWishesApiFactory
{
    public static Func<string, Uri, ProductInfo?> Stub { get; set; } = (_, _) => null;

    private sealed class StubResolver : IProductResolver
    {
        public Marketplace Marketplace => Marketplace.Wildberries;
        public Task<ProductInfo?> ResolveAsync(string id, Uri source, CancellationToken ct)
            => Task.FromResult(Stub(id, source));
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IProductResolver>();
            services.AddSingleton<IProductResolver>(new StubResolver());
        });
    }
}

public class ProductEndpointsTests(StubProductApiFactory factory) : IClassFixture<StubProductApiFactory>
{
    private const string WbUrl = "https://www.wildberries.ru/catalog/150129790/detail.aspx";

    [Fact]
    public async Task Anonymous_is_unauthorized()
    {
        var res = await factory.CreateApiClient().PostJsonAsync("/api/products/resolve", new { url = WbUrl });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Invalid_url_is_validation_failed()
    {
        var owner = await factory.CreateAuthenticatedClientAsync();
        var res = await owner.PostJsonAsync("/api/products/resolve", new { url = "not a url" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("validation_failed", (await res.ReadJsonAsync()).GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task Unsupported_host_is_rejected()
    {
        var owner = await factory.CreateAuthenticatedClientAsync();
        var res = await owner.PostJsonAsync("/api/products/resolve", new { url = "https://example.com/product/1" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("unsupported_marketplace", (await res.ReadJsonAsync()).GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task Supported_host_returns_resolved_payload()
    {
        StubProductApiFactory.Stub = (_, _) => new ProductInfo("Krossovki", "https://x/1.webp", 49990m, "RUB");
        var owner = await factory.CreateAuthenticatedClientAsync();

        var res = await owner.PostJsonAsync("/api/products/resolve", new { url = WbUrl });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.ReadJsonAsync();
        Assert.True(body.GetProperty("resolved").GetBoolean());
        Assert.Equal("wildberries", body.GetProperty("provider").GetString());
        Assert.Equal("Krossovki", body.GetProperty("title").GetString());
        Assert.Equal(49990m, body.GetProperty("price").GetDecimal());
    }

    [Fact]
    public async Task Supported_host_failure_returns_200_resolved_false()
    {
        StubProductApiFactory.Stub = (_, _) => null;
        var owner = await factory.CreateAuthenticatedClientAsync();

        var res = await owner.PostJsonAsync("/api/products/resolve", new { url = WbUrl });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.ReadJsonAsync();
        Assert.False(body.GetProperty("resolved").GetBoolean());
        Assert.Equal("wildberries", body.GetProperty("provider").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, body.GetProperty("title").ValueKind);
    }
}
```

Kill-switch тест (отдельная фабрика с флагом):
```csharp
private sealed class DisabledResolverApiFactory : MyWishesApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Resolvers:Enabled", "false");
    }
}

[Fact]
public async Task Disabled_flag_registers_no_endpoint()
{
    await using var disabled = new DisabledResolverApiFactory();
    var owner = await disabled.CreateAuthenticatedClientAsync();
    var res = await owner.PostJsonAsync("/api/products/resolve", new { url = WbUrl });
    Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
}
```

- [ ] **Step 2: Run tests, verify they fail**

Run: `dotnet test MyWishes.slnx --filter "FullyQualifiedName~ProductEndpointsTests"`
Expected: FAIL (эндпоинт не зарегистрирован → 404 на всех).

- [ ] **Step 3: Implement**

- `ProductValidators.cs`: `ResolveProductRequestValidator` — `Url` `NotEmpty().MaximumLength(2000)` и `Must(IsAbsoluteHttpUrl)` (переиспользовать логику из `WishlistValidators` — вынести helper или продублировать локально).
- `ProductEndpoints.cs`: группа `/api/products`, `RequireAuthorization()`, `MapPost("/resolve", ...)` с фильтрами `ValidationFilter<ResolveProductRequest>` + `AntiforgeryEndpointFilter`. В хендлере: `MarketplaceHosts.TryParse(request.Url, out var m, out var id)`; если `false` → `ApiError.Of(400,"unsupported_marketplace","Marketplace is not supported.")`; иначе `Results.Ok(await resolver.ResolveAsync(m, id, new Uri(request.Url, UriKind.Absolute), http.RequestAborted))`.
- `Program.cs`:
  - `AddHttpClient("products", c => { c.Timeout = TimeSpan.FromSeconds(5); c.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36"); })` с `ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false })` и `.AddHttpMessageHandler<SsrfGuardHandler>()`;
  - `AddMemoryCache()`;
  - регистрация `IProductResolver` → `WildberriesResolver`/`OzonResolver`/`YandexMarketResolver` (получают `HttpClient` из фабрики: `AddHttpClient<IProductResolver, WildberriesResolver>(...)` конфликтует — вместо этого регистрировать фабрики `AddSingleton<IProductResolver>(sp => new WildberriesResolver(sp.GetRequiredService<IHttpClientFactory>().CreateClient("products")))`), и `AddSingleton<MarketplaceResolver>()`;
  - политика `products` в `AddRateLimiter` (~30/мин, в `Development` — `int.MaxValue`);
  - `if (app.Configuration.GetValue("Resolvers:Enabled", true)) app.MapProductEndpoints();`
  - на эндпоинте `.RequireRateLimiting("products")`.
- `MyWishesApiFactory`: сделать `ConfigureWebHost` доступным для override (`protected override` уже есть) — ничего не менять, кроме, при необходимости, `virtual`.

- [ ] **Step 4: Run tests, verify pass**

Run: `dotnet test MyWishes.slnx --filter "FullyQualifiedName~ProductEndpointsTests"`
Expected: PASS. Затем `dotnet test MyWishes.slnx` — всё зелёное.

- [ ] **Step 5: Commit**

```bash
git add src/MyWishes.Api/Features/Products/ProductValidators.cs src/MyWishes.Api/Features/Products/ProductEndpoints.cs src/MyWishes.Api/Program.cs tests/MyWishes.Api.Tests/ProductEndpointsTests.cs tests/MyWishes.Api.Tests/Infrastructure/MyWishesApiFactory.cs
git commit -m "feat(products): resolve endpoint, di, rate limit and kill switch"
```

---

### Task 6: Фронтенд-модуль `products` и логика заполнения

**Files:**
- Create: `web/src/features/products/types.ts`
- Create: `web/src/features/products/api.ts`
- Create: `web/src/features/products/queries.ts`
- Create: `web/src/features/products/fill.ts`
- Test: `web/src/features/products/fill.test.ts`

**Interfaces:**
- Consumes: `apiFetch` (`@/lib/apiClient`), `WishItemFormValues` (`@/features/wishlists/forms`).
- Produces:
  - `type ResolvedProduct = { provider: string | null; resolved: boolean; title: string | null; imageUrl: string | null; price: number | null; currency: string | null }`
  - `resolveProduct(url: string): Promise<ResolvedProduct>` → POST `/products/resolve`.
  - `useResolveProduct()` — TanStack mutation (`mutationFn: (url) => resolveProduct(url)`).
  - `applyResolved(values: WishItemFormValues, resolved: ResolvedProduct): { values: WishItemFormValues; currencySkipped: boolean }`

- [ ] **Step 1: Write failing test**

```ts
import { describe, expect, it } from 'vitest'
import type { WishItemFormValues } from '@/features/wishlists/forms'
import { applyResolved } from './fill'
import type { ResolvedProduct } from './types'

function values(overrides: Partial<WishItemFormValues> = {}): WishItemFormValues {
  return { title: '', description: '', url: '', imageUrl: '', price: '', priority: 'Medium', ...overrides }
}
function resolved(overrides: Partial<ResolvedProduct> = {}): ResolvedProduct {
  return { provider: 'wildberries', resolved: true, title: null, imageUrl: null, price: null, currency: null, ...overrides }
}

describe('applyResolved', () => {
  it('fills empty fields from resolved values', () => {
    const out = applyResolved(values(), resolved({ title: 'Naushniki', imageUrl: 'https://x/1.webp', price: 49990, currency: 'RUB' }))
    expect(out.values.title).toBe('Naushniki')
    expect(out.values.imageUrl).toBe('https://x/1.webp')
    expect(out.values.price).toBe('49990')
    expect(out.currencySkipped).toBe(false)
  })

  it('does not overwrite non-empty fields', () => {
    const out = applyResolved(values({ title: 'Mine' }), resolved({ title: 'Theirs' }))
    expect(out.values.title).toBe('Mine')
  })

  it('skips a non-RUB price and reports it', () => {
    const out = applyResolved(values(), resolved({ price: 100, currency: 'USD' }))
    expect(out.values.price).toBe('')
    expect(out.currencySkipped).toBe(true)
  })

  it('ignores null resolved values', () => {
    const out = applyResolved(values({ title: 'Mine' }), resolved())
    expect(out.values.title).toBe('Mine')
    expect(out.values.price).toBe('')
  })
})
```

- [ ] **Step 2: Run test, verify it fails**

Run: `cd web; npx vitest run src/features/products/fill.test.ts`
Expected: FAIL (модуль не найден).

- [ ] **Step 3: Implement**

- `types.ts` — `ResolvedProduct`.
- `api.ts` — `resolveProduct` через `apiFetch<ResolvedProduct>('/products/resolve', { method: 'POST', body: { url } })`.
- `queries.ts` — `useResolveProduct()` через `useMutation`.
- `fill.ts` — `applyResolved`: для `title`/`imageUrl` — заполнять, только если resolved-значение не пустое **и** текущее пустое/пробельное; для `price` — только если `currency` `null` или `'RUB'` (иначе `currencySkipped=true`), resolved.price не `null`, текущий price пуст. Вернуть новые `values` (копия) + флаг.

- [ ] **Step 4: Run test, verify it passes**

Run: `cd web; npx vitest run src/features/products/fill.test.ts`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add web/src/features/products
git commit -m "feat(web): products resolve api and fill logic"
```

---

### Task 7: Кнопка «Подтянуть» в форме желания + i18n

**Files:**
- Modify: `web/src/features/wishlists/WishItemForm.tsx`
- Modify: `web/src/locales/ru.json`
- Modify: `web/src/locales/en.json`

**Interfaces:**
- Consumes: `useResolveProduct`, `applyResolved` (Task 6), `apiErrorMessage` (`@/lib/errorText`), `ApiError` (`@/lib/apiClient`).

- [ ] **Step 1: Add i18n keys**

`items` в `ru.json` / `en.json`:
- `resolve` / `Fetch details`
- `resolving` / `Fetching…`
- `resolveEmpty` / `Couldn't fetch — fill in manually`
- `resolveUnsupported` / `Marketplace not supported`
- `resolveOtherCurrency` / `Price is in another currency — enter it manually`
(ru: «Подтянуть данные», «Подтягиваем…», «Не удалось подтянуть — заполните вручную», «Этот маркетплейс не поддерживается», «Цена указана в другой валюте — впишите вручную».)

- [ ] **Step 2: Implement the control in `WishItemForm.tsx`**

- `useResolveProduct()`; локальный стейт `resolving`, `resolveMessage: { kind: 'empty' | 'error' | 'otherCurrency'; text: string } | null`.
- рядом с полем `items.url` — кнопка `type="button"` `t('items.resolve')`; `disabled = resolving || isSubmitting`; активна, когда текущий `url` непустой.
- обработчик: `resolveProduct(url)` →
  - `resolved.resolved === true`: `const { values: next, currencySkipped } = applyResolved(getValues(), res)`; записать `setValue('title'|'imageUrl'|'price', ...)` для изменившихся полей (`shouldDirty: true`); при `currencySkipped` показать `t('items.resolveOtherCurrency')`.
  - `resolved.resolved === false`: показать `t('items.resolveEmpty')`.
  - ошибка: `ApiError.code === 'unsupported_marketplace'` → `t('items.resolveUnsupported')`, иначе `apiErrorMessage(err, t)`; при `status === 404` — спрятать кнопку (выключатель): стейт `hidden`.
- сообщение — под кнопкой, цвет как у существующих подсказок.
- не ломать существующий сабмит/загрузку картинки.

- [ ] **Step 3: Verify**

Run: `cd web; npm run lint; npm run build; npm run test`
Expected: PASS (build без ошибок типов, тесты зелёные).

- [ ] **Step 4: Manual smoke (нужен бэкенд + Postgres)**

Run: `dotnet run --project src/MyWishes.Api` и `cd web; npm run dev`.
Проверить: (а) реальная ссылка WB заполняет поля; (б) ссылка Ozon/Маркета при блоке даёт подсказку и не мешает ручному вводу; (в) `Resolvers:Enabled=false` → кнопка скрыта; (г) не-RUB цена не подставляется.
Expected: поведение по (а)–(г).

- [ ] **Step 5: Commit**

```bash
git add web/src/features/wishlists/WishItemForm.tsx web/src/locales
git commit -m "feat(web): fetch-details button in wish item form"
```

---

## Self-Review

**1. Spec coverage**

| Спека | Задача |
|---|---|
| §5.1 контракт, эндпоинт, файлы | Task 1–5 |
| §5.1 извлечение WB/Ozon/Маркет | Task 2–3 |
| §5.1 кламп под лимиты | Task 4 |
| §5.2 feature-module + кнопка + i18n | Task 6–7 |
| §5.2 не-RUB цена | Task 6 (fill) + Task 7 |
| §5.3 allowlist / приватные IP / без редиректов / таймаут / размер / UA / rate / кэш | Task 1, 3, 4, 5 |
| §5.4 юнит-парсеры + интеграционные | Task 1–5 |
| §5.5 выключатель | Task 5 (бэкенд) + Task 7 (скрытие кнопки) |

**2. Step scan** — шаги «написать тест / запустить (FAIL) / реализовать / запустить (PASS) / коммит»; сигнатуры и ассерты заданы, тела оставлены исполнителю (кроме таблицы WB-хостов и правил клампа — их не вывести из сигнатур).

**3. Type consistency** — `ProductInfo(Title, ImageUrl, Price, Currency)`, `IProductResolver.ResolveAsync(string, Uri, CancellationToken)`, `ResolvedProductResponse(Provider, Resolved, Title, ImageUrl, Price, Currency)`, `applyResolved(values, resolved)`, `Marketplace`/`ToProvider` — имена совпадают во всех задачах.

**4. Review Focus** — 5 позиций, у каждой тест в задаче-владельце (1/4/1/1/3).

**5. Proportion** — план опирается на спеку; код-блоки — тесты и сигнатуры, а не тела.

## Открытые замечания для исполнителя

- Формулу `BuildImageUrl` и эндпоинт `card.wb.ru` **проверить на реальных данных** (могут измениться); при расхождении адаптер должен деградировать в OpenGraph/`resolved:false`, а не падать.

> **Актуализация 2026-12-07 (коммит `99a268b`).** Проверка выполнена: `card.wb.ru` заблокирован WAF (`403`), а OpenGraph страницы товара WB отдаёт **только crawler-UA** (браузерный UA → `498`). Поэтому порядок в `WildberriesResolver` инвертирован относительно Task 3: сначала страница с crawler-UA (`og:title`/`og:image`), затем card-API по цифровому `nm` как резерв. Обновлены спека (§5.1, §5.3, §10 п.13) и тесты `ProductResolverTests`. Шаги Task 3 ниже оставлены как исторический план.
- Точный селектор id для Ozon/Яндекс.Маркета — уточнить на живых URL; в тестах используются синтетические id.
