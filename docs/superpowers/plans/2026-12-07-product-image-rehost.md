# Пере-хостинг картинок товаров (Implementation Plan)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** При импорте желания с маркетплейса картинки, отдаваемые только краулерному UA (Ozon `og-image`), скачиваются на бэкенде и кладутся в `/uploads`, чтобы дарящий их видел.

**Architecture:** Backend-only. `MarketplaceResolver` (оркестратор) после разбора и **до кэша** пере-хостит `imageUrl`, если его хост в allowlist маркетплейсов (защищённый домен рынкета = Ozon; WB/Яндекс CDN — вне allowlist и не трогаются). Скачивание — новый `ProductImageStore` тем же `"products"`-клиентом (с `SsrfGuard`) под краулерным UA рынкета; запись — как в `POST /api/uploads/images`.

**Tech Stack:** .NET 10 Minimal API, `IHttpClientFactory`, `IWebHostEnvironment`; xUnit.

**Spec:** `docs/superpowers/specs/2026-12-07-product-image-rehost-design.md`

## Global Constraints

- Только бэкенд `src/MyWishes.Api`; `web/` не трогаем.
- Хранилище как в `UploadEndpoints`: `storage/uploads/{yyyy}/{MM}/{guid}.{ext}`, тип по магическим байтам (jpeg/png/webp/gif), URL `/uploads/{yyyy}/{MM}/{file}`.
- Лимит картинки — 5 МБ (как у upload).
- Качаем **только** хосты, проходящие `MarketplaceHosts.IsAllowedHost`; клиент `"products"` (`SsrfGuard`, таймауты).
- Пере-хостинг — до кэша; при любой неудаче остаётся исходный `imageUrl` (деградация мягкая).
- Тесты — без сети (стаб-`HttpMessageHandler`). Команда: `dotnet test MyWishes.slnx`.

## Review Focus

Входные данные и режимы отказа, которые спека подразумевает, но обычные проверки не покрывают. Тест прикреплён к задаче, владеющей кодом.

1. `imageUrl` — относительный/битый/не-http(s) → пере-хостинг пропускается, исходное значение не теряется, без исключений. → тест Task 4.
2. `imageUrl` на публичном CDN (WB `*.wbbasket.ru`, Яндекс) → наружу не ходим, значение без изменений. → тест Task 4.
3. Скачивание отдало не-2xx/таймаут/сеть → остаётся исходный URL. → тест Task 2 + Task 4.
4. Тело скачанного — не картинка (HTML/заглушка) → отбраковывается по сигнатуре, остаётся исходный URL. → тест Task 2.
5. Тело больше лимита (5 МБ) → отбраковывается целиком (не усечено в битый файл). → тест Task 2.

---

## Task 1: Общие хелперы — `ImageSignature` и `LimitedRead.AsBytesAsync`

**Files:**
- Create: `src/MyWishes.Api/Features/Uploads/ImageSignature.cs`
- Modify: `src/MyWishes.Api/Features/Uploads/UploadEndpoints.cs`
- Modify: `src/MyWishes.Api/Features/Products/Http/LimitedRead.cs`
- Test: `tests/MyWishes.Api.Tests/ImageSignatureTests.cs`, `tests/MyWishes.Api.Tests/LimitedReadTests.cs`

**Interfaces:**
- Produces: `ImageSignature.TryDetectExtension(System.ReadOnlySpan<byte> data, out string extension): bool`; `LimitedRead.AsBytesAsync(System.Net.Http.HttpContent content, int maxBytes, CancellationToken ct): Task<byte[]?>` (null, если тело больше лимита).

- [ ] **Step 1: Write the failing tests**

`tests/MyWishes.Api.Tests/ImageSignatureTests.cs`:

```csharp
using MyWishes.Api.Features.Uploads;

namespace MyWishes.Api.Tests;

public class ImageSignatureTests
{
    [Fact]
    public void Detects_jpeg()
    {
        Assert.True(ImageSignature.TryDetectExtension([0xFF, 0xD8, 0xFF, 0xE0], out var ext));
        Assert.Equal(".jpg", ext);
    }

    [Fact]
    public void Detects_png_gif_webp()
    {
        Assert.True(ImageSignature.TryDetectExtension([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], out var png));
        Assert.Equal(".png", png);
        Assert.True(ImageSignature.TryDetectExtension("GIF89a"u8.ToArray(), out var gif));
        Assert.Equal(".gif", gif);
        var webp = new byte[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F', 0, 0, 0, 0, (byte)'W', (byte)'E', (byte)'B', (byte)'P' };
        Assert.True(ImageSignature.TryDetectExtension(webp, out var wp));
        Assert.Equal(".webp", wp);
    }

    [Fact]
    public void Rejects_junk()
    {
        Assert.False(ImageSignature.TryDetectExtension("<html>"u8.ToArray(), out _));
        Assert.False(ImageSignature.TryDetectExtension([], out _));
    }
}
```

`tests/MyWishes.Api.Tests/LimitedReadTests.cs`:

```csharp
using System.Net.Http;
using System.Text;
using MyWishes.Api.Features.Products.Http;

namespace MyWishes.Api.Tests;

public class LimitedReadTests
{
    [Fact]
    public async Task Reads_body_up_to_limit()
    {
        using var content = new ByteArrayContent([1, 2, 3, 4]);
        Assert.Equal([1, 2, 3, 4], await LimitedRead.AsBytesAsync(content, 100, default));
    }

    [Fact]
    public async Task Returns_null_when_body_exceeds_limit()
    {
        using var content = new ByteArrayContent(new byte[200]);
        Assert.Null(await LimitedRead.AsBytesAsync(content, 100, default));
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test MyWishes.slnx --filter "FullyQualifiedName~ImageSignatureTests|FullyQualifiedName~LimitedReadTests"`
Expected: FAIL — `ImageSignature` и `LimitedRead.AsBytesAsync` не существуют.

- [ ] **Step 3: Create `ImageSignature.cs`**

Перенести `TryDetectExtension` из `UploadEndpoints.TryDetectExtension` (строки 68–99) в public static `MyWishes.Api.Features.Uploads.ImageSignature` с теми же приватными сигнатурами (`PngSignature`, `RiffSignature`, `WebpSignature`, `GifSignature`) и логикой. В `UploadEndpoints.cs` удалить приватный метод и его сигнатуры, заменить вызов (строка 49) на `ImageSignature.TryDetectExtension(bytes, out var extension)`.

- [ ] **Step 4: Add `AsBytesAsync` to `LimitedRead.cs`**

Добавить рядом с `AsStringAsync` (тот же namespace/класс):

```csharp
/// <summary>
/// Читает не более <paramref name="maxBytes"/> байт тела. Тело длиннее лимита —
/// <c>null</c> (в отличие от <see cref="AsStringAsync"/>, усечение недопустимо).
/// </summary>
public static async Task<byte[]?> AsBytesAsync(HttpContent content, int maxBytes, CancellationToken ct)
{
    ArgumentNullException.ThrowIfNull(content);
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBytes);

    using var stream = await content.ReadAsStreamAsync(ct);
    using var captured = new MemoryStream();
    var buffer = new byte[Math.Min(DefaultBufferSize, maxBytes)];

    while (true)
    {
        var read = await stream.ReadAsync(buffer, ct);
        if (read == 0)
        {
            break;
        }

        if (captured.Length + read > maxBytes)
        {
            return null;
        }

        captured.Write(buffer, 0, read);
    }

    return captured.ToArray();
}
```

- [ ] **Step 5: Run tests to verify they pass**

Run: `dotnet test MyWishes.slnx --filter "FullyQualifiedName~ImageSignatureTests|FullyQualifiedName~LimitedReadTests"`
Expected: PASS.

- [ ] **Step 6: Commit**

```bash
git add src/MyWishes.Api/Features/Uploads/ImageSignature.cs src/MyWishes.Api/Features/Uploads/UploadEndpoints.cs src/MyWishes.Api/Features/Products/Http/LimitedRead.cs tests/MyWishes.Api.Tests/ImageSignatureTests.cs tests/MyWishes.Api.Tests/LimitedReadTests.cs
git commit -m "refactor(products): extract image-signature and bounded byte-read helpers"
```

---

## Task 2: `ProductImageStore`

**Files:**
- Create: `src/MyWishes.Api/Features/Products/IProductImageStore.cs`, `src/MyWishes.Api/Features/Products/ProductImageStore.cs`
- Test: `tests/MyWishes.Api.Tests/ProductImageStoreTests.cs`

**Interfaces:**
- Consumes: `ImageSignature`, `LimitedRead.AsBytesAsync` (Task 1).
- Produces: `IProductImageStore.RehostAsync(Uri imageUrl, string userAgent, CancellationToken ct): Task<string?>`; реализация `ProductImageStore(IHttpClientFactory, IWebHostEnvironment)`.

- [ ] **Step 1: Write the failing tests**

`tests/MyWishes.Api.Tests/ProductImageStoreTests.cs` — стаб-`HttpMessageHandler`, возвращающий заданный `HttpResponseMessage`; фейковый `IWebHostEnvironment` с `ContentRootPath` = временный каталог. Проверить:
- 200 + валидные JPEG-байты → результат `StartsWith("/uploads/")`, файл существует, а отправленный `User-Agent` == переданный.
- 403 → `null`.
- 200 + HTML-байты → `null`.
- 200 + тело длиннее лимита (`new byte[5*1024*1024 + 1]`) → `null`.

Имена тестов: `Stores_downloaded_image_and_returns_upload_path`, `Returns_null_on_non_success`, `Returns_null_when_body_is_not_an_image`, `Returns_null_when_body_exceeds_limit`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test MyWishes.slnx --filter FullyQualifiedName~ProductImageStoreTests`
Expected: FAIL — тип `ProductImageStore`/`IProductImageStore` не найден.

- [ ] **Step 3: Implement `IProductImageStore.cs` и `ProductImageStore.cs`**

`IProductImageStore` — интерфейс из Interfaces. `ProductImageStore(IHttpClientFactory httpFactory, IWebHostEnvironment environment)`:
- linked CTS с `CancelAfter(TimeSpan.FromSeconds(5))` (как резолверы);
- `httpFactory.CreateClient("products")`; `HttpRequestMessage(GET, imageUrl)` + `TryAddWithoutValidation("User-Agent", userAgent)`; `SendAsync(..., ResponseHeadersRead, token)`;
- не-2xx → `null`; `LimitedRead.AsBytesAsync(content, 5*1024*1024, token)` → `null` → `null`; `!ImageSignature.TryDetectExtension(bytes, out var ext)` → `null`;
- записать в `Path.Combine(environment.ContentRootPath, "storage", "uploads", $"{now:yyyy}", $"{now:MM}", $"{Guid.NewGuid():N}{ext}")` (`Directory.CreateDirectory` папки, `now = DateTimeOffset.UtcNow`), вернуть `/uploads/{yyyy}/{MM}/{file}`;
- `catch (HttpRequestException) { return null; }` и `catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return null; }`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test MyWishes.slnx --filter FullyQualifiedName~ProductImageStoreTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/MyWishes.Api/Features/Products/IProductImageStore.cs src/MyWishes.Api/Features/Products/ProductImageStore.cs tests/MyWishes.Api.Tests/ProductImageStoreTests.cs
git commit -m "feat(products): product image store (download marketplace image to /uploads)"
```

---

## Task 3: `IProductResolver.UserAgent`

**Files:**
- Modify: `src/MyWishes.Api/Features/Products/IProductResolver.cs`, `src/MyWishes.Api/Features/Products/Resolvers/WildberriesResolver.cs`, `.../OzonResolver.cs`, `.../YandexMarketResolver.cs`
- Modify: `tests/MyWishes.Api.Tests/MarketplaceResolverTests.cs`, `tests/MyWishes.Api.Tests/ProductEndpointsTests.cs`

**Interfaces:**
- Produces: `IProductResolver.UserAgent { get; }` — краулерный UA рынкета (используется Task 4).

- [ ] **Step 1: Extend the interface**

Добавить в `IProductResolver`:

```csharp
/// <summary>Краулерный User-Agent, которым рынкет отдаёт контент (и картинку).</summary>
string UserAgent { get; }
```

- [ ] **Step 2: Implement in the three resolvers**

В `WildberriesResolver` (`CrawlerUserAgent = "WhatsApp/2.19.81 A"`), `OzonResolver` (`"WhatsApp/2.23.20.0"`), `YandexMarketResolver` (`"TelegramBot (like TwitterBot)"`) добавить: `public string UserAgent => CrawlerUserAgent;`.

- [ ] **Step 3: Update test implementations**

В `MarketplaceResolverTests.FakeResolver`/`CancellingResolver` и `ProductEndpointsTests.StubResolver` добавить `public string UserAgent => "test";`.

- [ ] **Step 4: Build**

Run: `dotnet build MyWishes.slnx --nologo`
Expected: успешная сборка (и тесты компилируются).

- [ ] **Step 5: Commit**

```bash
git add src/MyWishes.Api/Features/Products/IProductResolver.cs src/MyWishes.Api/Features/Products/Resolvers tests/MyWishes.Api.Tests/MarketplaceResolverTests.cs tests/MyWishes.Api.Tests/ProductEndpointsTests.cs
git commit -m "refactor(products): expose resolver crawler user-agent"
```

---

## Task 4: Пере-хостинг в `MarketplaceResolver`

**Files:**
- Modify: `src/MyWishes.Api/Features/Products/MarketplaceResolver.cs`, `src/MyWishes.Api/Program.cs`
- Modify: `tests/MyWishes.Api.Tests/MarketplaceResolverTests.cs`
- Modify: `docs/superpowers/specs/2026-12-06-marketplace-wish-import-design.md`

**Interfaces:**
- Consumes: `IProductImageStore` (Task 2), `IProductResolver.UserAgent` (Task 3).
- Produces: — (поведение эндпоинта: `imageUrl` защищённых доменов = `/uploads/...`).

- [ ] **Step 1: Write the failing tests**

В `MarketplaceResolverTests` добавить фейковый стор и три теста:

```csharp
private sealed class FakeImageStore : IProductImageStore
{
    public string? Result { get; set; }
    public Task<string?> RehostAsync(Uri imageUrl, string userAgent, CancellationToken ct)
        => Task.FromResult(Result);
}
```

- `Rehosts_image_on_allowlisted_host`: `FakeResolver` возвращает `ProductInfo("T", "https://www.ozon.ru/og-image/1/x.jpg", null, null)`; стор с `Result = "/uploads/2026/12/a.jpg"`; ожидать `imageUrl == "/uploads/2026/12/a.jpg"`.
- `Keeps_external_image_on_non_allowlisted_host`: imageUrl `https://basket-43.wbbasket.ru/vol/x.webp`; стор с `Result = "/uploads/nope.jpg"`; ожидать, что `imageUrl` == исходный CDN (стор не вызван). Проверить через флаг «вызван» в `FakeImageStore`.
- `Keeps_original_image_when_rehost_returns_null`: imageUrl на `www.ozon.ru`, стор `Result = null`; ожидать исходный URL.
- `Keeps_relative_image_untouched`: `FakeResolver` возвращает `ProductInfo("T", "/relative.jpg", null, null)`; ожидать, что `imageUrl == "/relative.jpg"` и стор не вызван (Review Focus, п.1).

`Build` расширить: `FakeResolver`/`CancellingResolver` теперь с `UserAgent`; `Build(params IProductResolver[])` использует `new FakeImageStore()`, добавить перегрузку `Build(IProductImageStore store, params IProductResolver[] resolvers)`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test MyWishes.slnx --filter FullyQualifiedName~MarketplaceResolverTests`
Expected: FAIL — `MarketplaceResolver` не принимает `IProductImageStore` (или re-host не выполняется).

- [ ] **Step 3: Inject the store and re-host**

`MarketplaceResolver` — добавить параметр `IProductImageStore imageStore` в primary-конструктор (между `cache` и `logger`). В `ProduceAsync`, после получения `info` (перед `DropIfLonger`), заменить вычисление `imageUrl`:

```csharp
var imageUrl = await RehostImageAsync(info.ImageUrl, resolver.UserAgent, ct);
imageUrl = DropIfLonger(imageUrl, MaxImageUrlLength);
```

Добавить private-метод:

```csharp
// Хост в allowlist = защищённый домен рынкета (Ozon og-image); публичные CDN (WB/Яндекс) не в списке.
private async Task<string?> RehostImageAsync(string? imageUrl, string userAgent, CancellationToken ct)
{
    if (imageUrl is null || !Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri))
    {
        return imageUrl;
    }

    if ((uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        || !MarketplaceHosts.IsAllowedHost(uri.Host))
    {
        return imageUrl;
    }

    return await imageStore.RehostAsync(uri, userAgent, ct) ?? imageUrl;
}
```

`DropIfLonger`/`Clamp` не менять (уже терпят `string?`).

- [ ] **Step 4: Register in `Program.cs`**

Перед `builder.Services.AddSingleton<MarketplaceResolver>();` (строка ~150) добавить:

```csharp
builder.Services.AddSingleton<IProductImageStore, ProductImageStore>();
```

- [ ] **Step 5: Run tests to verify they pass**

Run: `dotnet test MyWishes.slnx --filter FullyQualifiedName~MarketplaceResolverTests`
Expected: PASS (включая существующие `Caches_result_within_ttl`, `Clamps_long_title_and_drops_long_image`).

- [ ] **Step 6: Полная сюита**

Run: `dotnet test MyWishes.slnx --nologo`
Expected: все зелёные.

- [ ] **Step 7: Commit**

```bash
git add src/MyWishes.Api/Features/Products/MarketplaceResolver.cs src/MyWishes.Api/Program.cs tests/MyWishes.Api.Tests/MarketplaceResolverTests.cs
git commit -m "feat(products): rehost protected marketplace images to /uploads"
```

Запомнить хеш (`git log -1 --format=%h`) — понадобится в Task 5.

---

## Task 5: Дополнить спеку импорта

**Files:**
- Modify: `docs/superpowers/specs/2026-12-06-marketplace-wish-import-design.md` (§5.1, §10)

**Interfaces:**
- Consumes: хеш коммита из Task 4.

- [ ] **Step 1: §5.1 — заменить обещание про картинки**

В §5.1, в блоке про картинку (абзац «Картинка. Возвращаем **внешний** URL…»), заменить упоминание отложенного пере-хостинга на датированный факт:

```
- **Картинка.** Публичные CDN (WB `*.wbbasket.ru`, Яндекс `*.yandex.net`) отдаём
  внешним URL как есть. Картинки на защищённых доменах рынкета (Ozon
  `og-image`, отдаётся только краулерному UA) бэкенд пере-хостит в
  `storage/uploads` и возвращает `/uploads/…` (`MarketplaceResolver` →
  `ProductImageStore`). *(2026-12-07, коммит <hash Task 4>)*
```

- [ ] **Step 2: §10 — новая запись**

Пунктом 19:

```
19. **Защищённые картинки пере-хостим на бэкенде** (уточнено 2026-12-07, коммит
    <hash Task 4>). `og:image` Ozon — антибот-эндпоинт (браузеру `307`-петля,
    контент только краулерному UA), поэтому картинка у дарящего не грузилась.
    `MarketplaceResolver` после разбора, до кэша, качает `imageUrl`, чей хост в
    allowlist маркетплейсов (`ProductImageStore`, UA рынкета, лимит 5 МБ), и
    подставляет `/uploads/…`; публичные CDN не в allowlist и не трогаются.
    При неудаче остаётся исходный URL.
```

- [ ] **Step 3: Commit**

```bash
git add docs/superpowers/specs/2026-12-06-marketplace-wish-import-design.md
git commit -m "docs(spec): rehost protected marketplace images"
```

---

## Self-Review

**Spec coverage:** §5 `ImageSignature` → Task 1; §5 `ProductImageStore` → Task 2; §5 `IProductResolver.UserAgent` → Task 3; §5 `MarketplaceResolver` + `Program.cs` → Task 4; §7 тесты → Tasks 1,2,4; §8 спека → Task 5. §2 не-цели (фронт/CDN/уже сохранённые) — не реализуются. Пробелов нет.

**Step scan:** каждая ступень — одна проверяемая правка; тела даны только для перенесённого разбора, `AsBytesAsync` и точной вставки в `MarketplaceResolver`. Никаких «decide-nothing» строк.

**Type consistency:** `ImageSignature.TryDetectExtension(ReadOnlySpan<byte>, out string)` и `LimitedRead.AsBytesAsync(HttpContent, int, CancellationToken) → Task<byte[]?>` совпадают между Task 1 и вызовами в Task 2. `IProductImageStore.RehostAsync(Uri, string, CancellationToken) → Task<string?>` одинаков в Tasks 2/4. `IProductResolver.UserAgent` — Task 3 → используется в Task 4.

**Review Focus:** п.1 → Task 4 `Keeps_relative_image_untouched`; п.2 → Task 4 `Keeps_external_image_on_non_allowlisted_host`; п.3 → Task 2 `Returns_null_on_non_success` + Task 4 `Keeps_original_image_when_rehost_returns_null`; п.4 → Task 2 `Returns_null_when_body_is_not_an_image`; п.5 → Task 2 `Returns_null_when_body_exceeds_limit`.

**Proportion:** план сопоставим со спекой; тела в шагах — перенос существующего кода, один маленький хелпер и точная вставка, без транскрипта.
