# Пере-хостинг картинок товаров маркетплейсов (design)

Дата: 2026-12-07
Статус: черновик на утверждение
Объём: небольшое изменение (только бэкенд)

## 1. Зачем

При импорте желания с маркетплейса `imageUrl` — внешний URL магазина
(`MarketplaceResolver` возвращает `og:image` как есть). У Ozon `og:image`
(`https://www.ozon.ru/og-image/{id}/…jpg`) — **не CDN, а антибот-эндпоинт**:
краулерному UA (`WhatsApp/…`) отдаёт `200 image/jpeg`, а браузеру/`<img>` —
`307` в петлю `?__rr=1→…→50` и обрыв. Поэтому у дарящего картинка Ozon не
грузится. У WB картинка — публичный CDN (`basket-*.wbbasket.ru`, `200` без UA),
поэтому там всё хорошо.

Это ровно тот случай, который оговорён в §5.1 спеки импорта: «если картинки
начнут отдавать 403/биться — вернёмся к пере-хостингу». Возвращаемся.

## 2. Цели / не-цели / анти-цели

**Цели**
- Импортированное желание показывает рабочую картинку: бэкенд скачивает её
  краулерным UA и кладёт в наш `/uploads`, в `imageUrl` пишется наш путь.
- Универсально: лечит любую хотлинк-защищённую картинку, не только Ozon.
- Не ломает деградацию: если скачать не удалось — остаётся исходный URL
  (лучше, чем ничего).

**Не-цели**
- Пере-хостить публичные CDN (WB `*.wbbasket.ru`, Яндекс `*.yandex.net`) —
  оставляем как есть.
- Прокси-эндпоинт, правки фронта, переписывание уже сохранённых `imageUrl`.
- Ресайз/оптимизация картинок (`DESIGN.md §7`, вне объёма).

**Анти-цели** (провал, даже если «технически работает»)
- SSRF: качаем **только** URL, чей хост в allowlist маркетплейсов
  (`MarketplaceHosts.IsAllowedHost`). Произвольный URL не тянем.
- Ручное добавление и деградация «резолвер недоступен» не ломаются.
- Не качаем на каждый запрос: пере-хостинг до кэша, результат кэшируется.

## 3. Констрейнты

- Только бэкенд `src/MyWishes.Api`; `web/` не трогаем.
- Хранилище — как в `POST /api/uploads/images`: `storage/uploads/{yyyy}/{MM}/
  {guid}.{ext}`, тип по магическим байтам (jpeg/png/webp/gif), URL
  `/uploads/{yyyy}/{MM}/{file}`.
- HTTP-клиент — существующий именованный `"products"` (с `NetworkGuard` по
  приватным IP и таймаутами).
- Резолвер — синглтон; `IWebHostEnvironment` — синглтон, ок.
- Лимит размера картинки — как у upload (5 МБ).

## 4. Рассмотренные подходы

- **(A) Пере-хостинг в момент разбора — ВЫБРАНО.** Бэкенд качает `og:image`
  рынкета и отдаёт локальный путь. Фронт не трогаем; универсально.
- **(B) Прокси-эндпоинт** `/api/products/image?url=…` с allowlist. Отвергнуто:
  SSRF-поверхность, выборка на каждый рендер, переписывание `<img>` в двух
  местах фронта.
- **(C) Публичный CDN Ozon через composer-API.** Отвергнуто: на странице товара
  главная картинка в JS-состоянии, а в JSON-LD только `rp-photo` (фото из
  отзывов); хрупко и Ozon-специфично.

## 5. Дизайн

**`Features/Uploads/ImageSignature.cs` (новый, public static)**
- `TryDetectExtension(ReadOnlySpan<byte> data, out string extension)` — вынести
  существующую приватную проверку из `UploadEndpoints` (DRY); `UploadEndpoints`
  начинает использовать её же.

**`Features/Products/ProductImageStore.cs` (новый, синглтон)**
- Зависимости: `IHttpClientFactory`, `IWebHostEnvironment`.
- `Task<string?> RehostAsync(Uri imageUrl, string userAgent, CancellationToken ct)`:
  `GET` клиентом `"products"` с заданным `User-Agent` и
  `HttpCompletionOption.ResponseHeadersRead`; не-2xx/ошибка → `null`; читаем тело
  с лимитом 5 МБ; `ImageSignature.TryDetectExtension` → иначе `null`; пишем в
  `storage/uploads/{yyyy}/{MM}/{guid}.{ext}`; возвращаем `/uploads/...`.

**`Features/Products/IProductResolver.cs`**
- Добавить `string UserAgent { get; }` — каждый резолвер отдаёт свой краулерный
  UA (`OzonResolver`/`WildberriesResolver` берут константу, `YandexMarketResolver`
  — свою). Используется пере-хостингом.

**`Features/Products/MarketplaceResolver.cs`**
- Инжектим `ProductImageStore`.
- После успешного `info` (в `ProduceAsync`, до кэша): если `info.ImageUrl` задан и
  его хост проходит `MarketplaceHosts.IsAllowedHost` (значит — защищённый домен
  рынкета), вызвать `RehostAsync(imageUrl, resolver.UserAgent, ct)`; при успехе
  подставить локальный путь, при `null`/ошибке — оставить исходный.

**`Program.cs`**
- `AddSingleton<ProductImageStore>()`; обновить конструктор `MarketplaceResolver`.

## 6. Верификация

- `dotnet test MyWishes.slnx` — зелёные, без сети (стаб-`HttpMessageHandler`).
- Ручная: разбор ссылки Ozon из репорта → в ответе `imageUrl` = `/uploads/...`,
  картинка открывается в браузере; разбор WB → `imageUrl` = `basket-*.wbbasket.ru`
  (без изменений).

## 7. Тесты

- `ImageSignature`: определяет jpeg/png/webp/gif, отвергает мусор.
- `ProductImageStore` (стаб-хендлер): качает и сохраняет → `/uploads/...`; не-2xx
  → `null`; не-картинка (по байтам) → `null`; хост вне allowlist → наружу не
  ходим.
- `MarketplaceResolver`: картинка на allowlist-хосте пере-хостится; на
  не-allowlist (WB CDN) — без изменений.

## 8. Что оставлено builder'у

- Точная сигнатура `ProductImageStore` и имя `UserAgent` в интерфейсе — на его
  усмотрение.
- Спеку импорта дополнить датированной записью (§10) после реализации.
