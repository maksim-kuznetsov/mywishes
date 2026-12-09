# Avito Wish Import Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Добавить Авито (`avito.ru`) четвёртым маркетплейсом в импорт желаний: распознавать ссылку на объявление и подтягивать название/картинку/цену тем же путём, что WB/Ozon.

**Architecture:** Авито отдаёт OpenGraph и JSON-LD `Product` link-preview-краулеру — значит, переиспользуем существующий конвейер: allowlist + разбор id в `MarketplaceHosts`, новый `AvitoResolver` (копия `OzonResolver`), разбор общим `OpenGraphReader`. Оркестратор `MarketplaceResolver` и фронтенд не меняются.

**Tech Stack:** .NET 10 Minimal API, xUnit. SPA не затрагивается.

**Spec:** `docs/superpowers/specs/2026-12-06-marketplace-wish-import-design.md` (§11)

## Global Constraints

- Allowlist хостов — только https, совпадение по границе DNS-метки (уже в `MarketplaceHosts`).
- `productId` — часть пути, в исходящие URL не подставляется (в запрос идёт только `source`).
- Резолвер не бросает исключений: не-2xx / таймаут / сетевая ошибка → `null` (контракт `IProductResolver`).
- Таймаут тела 5 c, лимит 2 МБ (`LimitedRead`) — как у существующих резолверов.
- `provider` для Авито — строка `"avito"`.

## Review Focus

- Каталог/поиск/бренд-страница Авито (без хвостового `_<цифры>`) → `400 unsupported_marketplace`, а не «поддерживается» (Task 1).
- Ссылка с `?context=…` / якорем / хвостовым `/` → id берётся из пути, query игнорируется (Task 1).
- Страница объявления отдаёт `429`/антибот → `resolved:false`, без исключения (Task 2).
- `og:image` Авито на `avito.ru` (в allowlist) → пере-хостинг в `/uploads/…` (Task 2).
- Очень длинные `og:title` / `og:image` → кламп до 300 / отбрасывание >1000 — уже покрыто существующими тестами `MarketplaceResolverTests`.

---

### Task 1: Распознавание ссылок Авито

**Files:**
- Modify: `src/MyWishes.Api/Features/Products/Marketplace.cs`
- Modify: `src/MyWishes.Api/Features/Products/MarketplaceHosts.cs`
- Test: `tests/MyWishes.Api.Tests/MarketplaceUrlTests.cs`

**Interfaces:**
- Produces: `Marketplace.Avito`; `MarketplaceExtensions.ToProvider()` → `"avito"`; `MarketplaceHosts.TryParse` возвращает `(Marketplace.Avito, productId)` для ссылок вида `…/<slug>_<цифры>`.

- [ ] **Step 1: Написать падающие тесты** — в `MarketplaceUrlTests`:
  - в `TryParse_extracts_marketplace_and_id`:
    ```csharp
    [InlineData("https://www.avito.ru/chelyabinsk/akvarium/akvarium_dlya_rybok_malenkiy_45l_8580821513", Marketplace.Avito, "8580821513")]
    [InlineData("https://www.avito.ru/moskva/telefony/iphone_15_pro_1234567890?context=abc", Marketplace.Avito, "1234567890")]
    [InlineData("https://www.avito.ru/moskva/telefony/iphone_15_1234567890/", Marketplace.Avito, "1234567890")]
    ```
  - в `TryParse_rejects_non_marketplace_or_missing_id`:
    ```csharp
    [InlineData("https://www.avito.ru/moskva/noutbuki")]
    [InlineData("https://www.avito.ru/brands/apple_moscow")]
    ```
  - в `IsAllowedHost_is_label_boundary_safe`:
    ```csharp
    [InlineData("www.avito.ru", true)]
    [InlineData("avito.ru", true)]
    [InlineData("avito.ru.evil.com", false)]
    ```

- [ ] **Step 2: Запустить и убедиться, что падает**

Run: `dotnet test tests/MyWishes.Api.Tests --filter "FullyQualifiedName~MarketplaceUrlTests"`
Expected: FAIL — `Marketplace.Avito` не существует (ошибка компиляции).

- [ ] **Step 3: Реализовать**

`Marketplace.cs` — добавить `Avito` в enum и ветку в `ToProvider`:
```csharp
Marketplace.Avito => "avito",
```

`MarketplaceHosts.cs`:
- в `Allowed` добавить `"avito.ru"`;
- добавить `private const string AvitoDomain = "avito.ru";`
- перед финальным `return false;` в `TryParse` добавить ветку:
```csharp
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
```
- добавить генератор рядом с остальными:
```csharp
[GeneratedRegex(@"_(\d+)/?$", RegexOptions.CultureInvariant)]
private static partial Regex AvitoIdRegex();
```

- [ ] **Step 4: Запустить тесты**

Run: `dotnet test tests/MyWishes.Api.Tests --filter "FullyQualifiedName~MarketplaceUrlTests"`
Expected: PASS.

- [ ] **Step 5: Коммит**
```bash
git add src/MyWishes.Api/Features/Products/Marketplace.cs src/MyWishes.Api/Features/Products/MarketplaceHosts.cs tests/MyWishes.Api.Tests/MarketplaceUrlTests.cs
git commit -m "feat(products): recognize Avito product links"
```

### Task 2: Резолвер Авито

**Files:**
- Create: `src/MyWishes.Api/Features/Products/Resolvers/AvitoResolver.cs`
- Modify: `src/MyWishes.Api/Program.cs`
- Test: `tests/MyWishes.Api.Tests/ProductResolverTests.cs`, `tests/MyWishes.Api.Tests/ProductParsingTests.cs`, `tests/MyWishes.Api.Tests/MarketplaceResolverTests.cs`

**Interfaces:**
- Consumes: `Marketplace.Avito` (Task 1).
- Produces: `AvitoResolver(HttpClient)` — `Marketplace => Marketplace.Avito`, `UserAgent` = crawler-UA; зарегистрирован в DI.

- [ ] **Step 1: Написать падающие тесты**

`ProductParsingTests.cs` — фикстура реального JSON-LD Авито (`@graph`) и тест:
```csharp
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
```

`ProductResolverTests.cs` — тест на crawler-UA, тест на антибот и правка `Resolvers_report_their_marketplace`:
```csharp
[Fact]
public async Task Avito_fetches_page_with_crawler_ua_and_parses_opengraph()
{
    var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
    {
        Content = new StringContent("<meta property=\"og:title\" content=\"Аквариум\">")
    });
    var client = Client(handler);
    client.DefaultRequestHeaders.UserAgent.ParseAdd(
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
    var resolver = new AvitoResolver(client);

    var info = await resolver.ResolveAsync("8580821513", new Uri("https://www.avito.ru/chelyabinsk/akvarium/akvarium_dlya_rybok_malenkiy_45l_8580821513"), default);

    Assert.NotNull(info);
    Assert.Equal("Аквариум", info!.Title);
    // Авито отдаёт OpenGraph краулерному UA; браузерный → 429.
    Assert.Contains("WhatsApp", handler.LastUserAgent!, StringComparison.OrdinalIgnoreCase);
    Assert.DoesNotContain("Mozilla", handler.LastUserAgent!, StringComparison.OrdinalIgnoreCase);
}

[Fact]
public async Task Avito_returns_null_on_antibot_status()
{
    var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests)
    {
        Content = new StringContent("blocked")
    });
    var resolver = new AvitoResolver(Client(handler));

    Assert.Null(await resolver.ResolveAsync("1", new Uri("https://www.avito.ru/moskva/x_1"), default));
}
```
в `Resolvers_report_their_marketplace` добавить:
```csharp
Assert.Equal(Marketplace.Avito, new AvitoResolver(http).Marketplace);
```

`MarketplaceResolverTests.cs` — пере-хостинг картинки Авито (хост в allowlist):
```csharp
[Fact]
public async Task Rehosts_avito_image_on_allowlisted_host()
{
    var store = new FakeImageStore { Result = "/uploads/2026/12/a.jpg" };
    var avito = new FakeResolver(Marketplace.Avito, () => new ProductInfo("T", "https://www.avito.ru/img/share/auto/1", null, null));
    var resolver = Build(store, avito);

    var result = await resolver.ResolveAsync(Marketplace.Avito, "1", new Uri("https://www.avito.ru/moskva/x_1"), default);

    Assert.Equal("/uploads/2026/12/a.jpg", result.ImageUrl);
    Assert.True(store.Called);
}
```

- [ ] **Step 2: Запустить и убедиться, что падает**

Run: `dotnet test tests/MyWishes.Api.Tests --filter "FullyQualifiedName~ProductResolverTests|FullyQualifiedName~ProductParsingTests|FullyQualifiedName~MarketplaceResolverTests"`
Expected: FAIL — `AvitoResolver` не существует.

- [ ] **Step 3: Создать `Resolvers/AvitoResolver.cs`** — копия `OzonResolver.cs` с заменами: класс `AvitoResolver`, `Marketplace => Marketplace.Avito`, `CrawlerUserAgent = "WhatsApp/2.23.20.0"` (проверено на живых данных: Авито отдаёт `200` + OpenGraph). XML-doc: страница объявления отдаётся только краулерному UA, браузерный → `429`.

- [ ] **Step 4: Зарегистрировать в `Program.cs`** после `YandexMarketResolver`:
```csharp
builder.Services.AddSingleton<IProductResolver>(sp =>
    new AvitoResolver(sp.GetRequiredService<IHttpClientFactory>().CreateClient("products")));
```

- [ ] **Step 5: Запустить тесты**

Run: `dotnet test tests/MyWishes.Api.Tests`
Expected: PASS.

- [ ] **Step 6: Коммит**
```bash
git add src/MyWishes.Api/Features/Products/Resolvers/AvitoResolver.cs src/MyWishes.Api/Program.cs tests/MyWishes.Api.Tests/ProductResolverTests.cs tests/MyWishes.Api.Tests/ProductParsingTests.cs tests/MyWishes.Api.Tests/MarketplaceResolverTests.cs
git commit -m "feat(products): resolve Avito product page via crawler UA"
```

### Task 3: Спека

**Files:**
- Modify: `docs/superpowers/specs/2026-12-06-marketplace-wish-import-design.md`

**Interfaces:** — (документация)

- [ ] **Step 1: Дописать в §11** (черновик уже в файле) короткие хэши коммитов Task 1–2 в скобках, как в §10. Если черновик отсутствует — восстановить: решение (домен `avito.ru`, id `_<цифры>`, `AvitoResolver` на crawler UA), наблюдения с живых данных и явную запись, что DNS и AliExpress рассмотрены и **не** добавлены (Qrator / Alibaba-антибот).
- [ ] **Step 2: Коммит** (спека + план — по AGENTS.md не оставляем untracked)
```bash
git add docs/superpowers/specs/2026-12-06-marketplace-wish-import-design.md docs/superpowers/plans/2026-12-09-avito-wish-import.md
git commit -m "docs(spec): note Avito wish import and plan"
```
