# Marketplace Canonical Host Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Приводить хост исходной ссылки к каноническому хосту маркетплейса перед фетчем, чтобы мобильные (`m.*`) и apex-ссылки резолвились, а не отдавали `resolved:false`.

**Architecture:** Чистая функция `MarketplaceHosts.Canonicalize(Uri, Marketplace)` меняет только хост (схема/путь/query сохраняются). Вызов — в начале `MarketplaceResolver.ResolveAsync`, тогда и ключ кэша, и фетч идут по каноническому URL. Резолверы и фронтенд не меняются.

**Tech Stack:** .NET 10 Minimal API, xUnit.

**Spec:** `docs/superpowers/specs/2026-12-06-marketplace-wish-import-design.md` (§12)

## Global Constraints

- Меняется только хост; схема, путь и query сохраняются.
- Канонические хосты — из allowlist (`www.wildberries.ru`, `www.ozon.ru`, `market.yandex.ru`, `www.avito.ru`); SSRF-периметр не расширяется.
- `Canonicalize` вызывается только для ссылок, уже прошедших `TryParse` (https, без user-info, дефолтный порт).

## Review Focus

- Мобильные (`m.*`) и apex-хосты (`ozon.ru`, `avito.ru`, `wb.ru`) → канонический (Task 1).
- Уже-канонический хост → без изменений (no-op) (Task 1).
- Путь и query сохраняются при смене хоста (Task 1).
- Резолвер получает канонический хост, и мобильная/десктопная ссылки делят кэш (Task 2).
- Не-allowlisted хост до `Canonicalize` не доходит — `TryParse` отсекает раньше (by construction; `Canonicalize` принимает только известный `Marketplace`).

---

### Task 1: `Canonicalize` в `MarketplaceHosts`

**Files:**
- Modify: `src/MyWishes.Api/Features/Products/MarketplaceHosts.cs`
- Test: `tests/MyWishes.Api.Tests/MarketplaceUrlTests.cs`

**Interfaces:**
- Produces: `MarketplaceHosts.Canonicalize(Uri source, Marketplace marketplace) -> Uri`.

- [ ] **Step 1: Написать падающий тест**

```csharp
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
```

- [ ] **Step 2: Запустить и убедиться, что падает**

Run: `dotnet test tests/MyWishes.Api.Tests --filter "FullyQualifiedName~MarketplaceUrlTests"`
Expected: FAIL — `Canonicalize` не существует (ошибка компиляции).

- [ ] **Step 3: Реализовать**

В `MarketplaceHosts.cs` (рядом с `TryParse`):
```csharp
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
```

- [ ] **Step 4: Запустить тесты**

Run: `dotnet test tests/MyWishes.Api.Tests --filter "FullyQualifiedName~MarketplaceUrlTests"`
Expected: PASS.

- [ ] **Step 5: Коммит**
```bash
git add src/MyWishes.Api/Features/Products/MarketplaceHosts.cs tests/MyWishes.Api.Tests/MarketplaceUrlTests.cs
git commit -m "feat(products): canonicalize marketplace source host"
```

### Task 2: Применить в `MarketplaceResolver`

**Files:**
- Modify: `src/MyWishes.Api/Features/Products/MarketplaceResolver.cs`
- Test: `tests/MyWishes.Api.Tests/MarketplaceResolverTests.cs`

**Interfaces:**
- Consumes: `MarketplaceHosts.Canonicalize` (Task 1).
- Produces: `MarketplaceResolver.ResolveAsync` фетчит и кэширует по каноническому URL.

- [ ] **Step 1: Написать падающие тесты**

В `MarketplaceResolverTests`: в `FakeResolver` добавить `public Uri? LastSource;` и присваивать его в `ResolveAsync` перед `return`; затем добавить тесты:
```csharp
[Fact]
public async Task Fetches_canonical_host_for_mobile_source()
{
    var avito = new FakeResolver(Marketplace.Avito, () => new ProductInfo("T", null, 1m, "RUB"));
    var resolver = Build(avito);

    await resolver.ResolveAsync(Marketplace.Avito, "1", new Uri("https://m.avito.ru/moskva/x_1"), default);

    Assert.Equal("www.avito.ru", avito.LastSource!.Host);
}

[Fact]
public async Task Mobile_and_desktop_urls_share_cache()
{
    var avito = new FakeResolver(Marketplace.Avito, () => new ProductInfo("T", null, 1m, "RUB"));
    var resolver = Build(avito);

    await resolver.ResolveAsync(Marketplace.Avito, "1", new Uri("https://m.avito.ru/moskva/x_1"), default);
    await resolver.ResolveAsync(Marketplace.Avito, "1", new Uri("https://www.avito.ru/moskva/x_1"), default);

    Assert.Equal(1, avito.Calls);
}
```

- [ ] **Step 2: Запустить и убедиться, что падает**

Run: `dotnet test tests/MyWishes.Api.Tests --filter "FullyQualifiedName~MarketplaceResolverTests"`
Expected: FAIL — `Fetches_canonical_host_for_mobile_source` получает `m.avito.ru`; `Mobile_and_desktop_urls_share_cache` получает 2 вызова.

- [ ] **Step 3: Реализовать**

В начале `MarketplaceResolver.ResolveAsync` (до расчёта `cacheKey`):
```csharp
// Мобильные/apex-хосты редиректят, а резолверы редиректы не проходят — фетчим канонический хост.
source = MarketplaceHosts.Canonicalize(source, marketplace);
```

- [ ] **Step 4: Запустить тесты**

Run: `dotnet test tests/MyWishes.Api.Tests --filter "FullyQualifiedName~MarketplaceResolverTests"`
Expected: PASS.

- [ ] **Step 5: Коммит**
```bash
git add src/MyWishes.Api/Features/Products/MarketplaceResolver.cs tests/MyWishes.Api.Tests/MarketplaceResolverTests.cs
git commit -m "feat(products): fetch canonical marketplace host"
```

### Task 3: Спека

**Files:**
- Modify: `docs/superpowers/specs/2026-12-06-marketplace-wish-import-design.md`

**Interfaces:** — (документация)

- [ ] **Step 1: Дописать в §12** (черновик уже в файле) короткие хэши коммитов Task 1–2 в скобках, как в §11.
- [ ] **Step 2: Коммит** (спека + план)
```bash
git add docs/superpowers/specs/2026-12-06-marketplace-wish-import-design.md docs/superpowers/plans/2026-12-09-marketplace-canonical-host.md
git commit -m "docs(spec): note marketplace canonical host normalization and plan"
```
