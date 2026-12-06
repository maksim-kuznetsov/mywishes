# MyWishes — ремедиация по код-ревью (design)

Дата: 2026-12-06
Статус: черновик на утверждение

## 1. Зачем

Ревью (OCR native, диапазон `0cf94a4..HEAD`) и ручная проверка нашли набор
дефектов безопасности, корректности и UX в backend (ASP.NET Core Minimal API)
и frontend (React SPA), а также пробелы в тестовом покрытии. Цель — устранить
High/Medium-дефекты, не изменив заявленную в `DESIGN.md` модель «защиты
сюрприза», и закрыть наиболее важные пробелы покрытия тестами.

## 2. Цели / не-цели

**Цели**
- Устранить все High и Medium замечания ревью (список в §6).
- Сделать флаг `HideReservationsFromOwner` реально работающим (см. §5, вариант a).
- Поднять покрытие: новые интеграционные тесты на непокрытые ветки и
  негативные сценарии; минимальный Vitest-сетап для фронтенда.
- Не сломать локальный dev и e2e (Playwright ходит по `http://localhost`).

**Не-цели**
- Переписывание архитектуры, смена стека, редизайн UI.
- Low-замечания из ревью (перечислены в §8 как отложенные).
- Настоящий прод-деплой за TLS-прокси (настраиваем только код на будущее).

## 3. Констрейнты

- `DESIGN.md §3` и текущие тесты фиксируют: гость видит занятость, но не автора
  брони; владелец **никогда** не получает имя/заметку дарителя.
- e2e (`e2e/playwright.config.ts`) поднимает API через `dotnet run` в окружении
  `Development` и Vite на `http://localhost`. Любая HTTPS-редиректировка должна
  быть отключена в Development.
- `numeric(12,2)` в БД ограничивает цену сверху 9 999 999 999.99.
- Фронтенд использует TanStack Query, react-hook-form + zod, i18next (ru/en).
- SPA и API на одном origin; cookie-аутентификация + antiforgery.

## 4. Рассмотренные подходы

Основной вопрос дизайна — семантика `HideReservationsFromOwner`.

- **(a) Сделать флаг осмысленным — ВЫБРАНО.** `true` (дефолт): владелец не
  видит брони вообще (`isReserved=false`, `reservedCount=0`). `false`: видит
  количество, но **никогда** имена. Соответствует README («владелец этого не
  видит»). Плюс: сильная защита сюрприза, флаг не мёртвый. Минус: нужно
  поправить DESIGN, часть тестов и e2e.
- **(b) Убрать флаг/тумблер, оставить текущее поведение.** Плюс: минимум
  изменений. Минус: не соответствует README, фича «сюрприз» слабая.
- **(c) Прятать только бейдж, агрегат оставлять.** Компромисс, но семантика
  размытая, флаг всё равно частично мёртвый.

Выбран **(a)**.

## 5. Дизайн

### 5.1 Backend

**B1. Валидация схем URL (High, stored XSS).**
`CreateWishItemRequestValidator` и `UpdateWishItemRequestValidator`: `Url` при
наличии должен быть абсолютным `http`/`https` (иначе `validation_failed`);
`ImageUrl` — абсолютный `http(s)` **или** относительный путь, начинающийся с
`/` (upload-эндпоинт возвращает `/uploads/...`). Сообщения — про схемы.

**B2. Сброс description/currency при редактировании (High, потеря данных).**
Фронтенд-фикс в §5.2 (F2). На бэкенде поведение `WishItemEndpoints.UpdateAsync`
не меняется: клиент начнёт присылать реальные `description`/`currency`.

**B3. `Include(Reservation)` в `WishItemEndpoints.FindOwnedAsync` (Medium).**
Добавить `Include(item => item.Reservation)`. Это чинит **только** загрузку
связи: маскировка `isReserved` в ответе по-прежнему управляется флагом (B8).
То есть при дефолтном `hide=true` PUT законно вернёт `false`; при `hide=false`
— корректный `true`. Тест на это выставляет `hide=false` перед проверкой.

**B4. Верхняя граница цены (Medium).**
В оба item-валидатора: `.LessThanOrEqualTo(9_999_999_999.99m)` — согласовано с
`numeric(12,2)`, чтобы не ловить 500 из PostgreSQL.

**B5. Rate limiting на login/register и uploads (Medium).**
В `Program.cs`: политика `auth` (10/мин на IP) вешается **только** на
`POST /api/auth/login` и `POST /api/auth/register` (не на `/csrf`, `/me`,
`/logout` — их SPA дёргает постоянно, их был бы ложный 429); политика `uploads`
(20/мин) — на `/api/uploads`. Политика `public` (100/мин) остаётся. Rate
limiter целиком **не регистрируется в Development** (`!app.Environment.IsDevelopment()`),
поэтому локальный dev, e2e и интеграционные тесты (окружение `Development`)
не подвержены 429. Это осознанный компромисс: лимитер проверяется вручную/в
проде, автотестом не кроется.

**B6. Forwarded headers + HTTPS-харденинг (Medium), только вне Development.**
`app.UseForwardedHeaders(XForwardedFor | XForwardedProto)` до rate limiter и
auth; при `!IsDevelopment()` — `UseHttpsRedirection()` + `UseHsts()`. Cookie
остаётся `SameAsRequest`, но с корректным `X-Forwarded-Proto` получит `Secure`.
В Development ничего не меняется — e2e не ломается. По умолчанию доверяем
только loopback-прокси (стандартные `ForwardedHeadersOptions`); конфигурацию
`KnownProxies`/`KnownNetworks` под конкретную прод-топологию **осознанно не
изобретаем** (реальный прод-деплой — не-цель) и фиксируем это как известное
ограничение.

**B7. Узкая обработка `DbUpdateException` + логирование (Medium).**
В `ReservationEndpoints.CreateAsync` ловить только нарушение уникальности
(Postgres SQLSTATE `23505`) на `WishItemId` → 409; прочие исключения логировать
и пробрасывать. Пробросить `ILogger`.

**B8. Реализация `HideReservationsFromOwner` = вариант (a) (High, ядро).**
- Маппинги: `WishItem.ToResponse(this WishItem item, bool hideReservations)` →
  `IsReserved = !hideReservations && item.Reservation is not null`;
  `ToDetail`/`ToSummary`/`ListAsync`-проекция → `ReservedCount = hide ? 0 : count`.
- Флаг берётся из `wishlist.HideReservationsFromOwner` во всех owner-ответах
  (`ListAsync`, `GetAsync`, `ListItemsAsync`, `CreateItemAsync`, `ReorderAsync`,
  `WishItemEndpoints.UpdateAsync`).
- Публичные ответы (`PublicEndpoints`) **не меняются**: гость по-прежнему видит
  занятость, но не автора.
- `DESIGN.md §3` правило 2 переписать: при `true` владелец не видит броней; при
  `false` видит количество; имя/заметка не отдаются никогда.

**B9. Маскирование manage-токена в логах (Medium).**
Не менять API-контракт (токен остаётся в пути). Настроить
`UseSerilogRequestLogging` с собственным `MessageTemplate` и
`EnrichDiagnosticContext`, который пишет санитизированный путь: сегмент после
`/api/public/reservations/` заменяется на `***`.

**B10. Политика пароля (Medium).**
`RegisterRequestValidator` дополняется правилами, повторяющими политику
Identity (цифра, строчная, заглавная, непечатный символ; 8–128), чтобы
несоответствие возвращалось как `validation_failed` с полем `password`, а не
общим `registration_failed` из `UserManager`. Политику Identity в `Program.cs`
не ослабляем. Клиентская zod-схема и текст `auth.passwordHint` синхронизируются
(F10).

**B11. Reorder: уникальность и принадлежность id (Medium).**
`ReorderItemsRequestValidator`: `ItemIds` не пуст и без дубликатов.
`ReorderAsync`: id, не принадлежащие списку, → 400; позиции применяются,
остальные позиции перенумеровываются последовательно (запрошенные — по индексу,
остальные — в текущем порядке), чтобы не было коллизий `SortOrder` и порядок
был детерминированным.

**B12. Ограничение размера multipart (Medium).**
Настроить `FormOptions.MultipartBodyLengthLimit` (~5 МБ + оверхед) и лимит тела
запроса, чтобы слишком большой upload отклонялся до полной буферизации
(адресует замечание «размер проверяется после чтения тела»).

### 5.2 Frontend

**F1. Валидация схем URL в форме (High).** В `forms.ts`/`wishItemFormSchema`
ограничить `url` http(s), `imageUrl` — http(s) или `/...`.

**F2. Сохранить description/currency при редактировании (High).**
Добавить поле `description` в `WishItemForm`, `wishItemFormSchema`,
`itemToFormValues`, `toItemInput`. `toItemInput(values, currency)` больше не
хардкодит `'RUB'`: при редактировании пробрасывается валюта из элемента, при
создании — дефолт RUB. Также клиентская верхняя граница цены (B4).

**F3. `ReserveControl` показывает ошибку (Medium).** Убрать `setOpen(false)` из
`catch` (форма остаётся открытой и рендерит `error`), а также вывести ошибку вне
ветки `open`. Обернуть `updateReservation`/`deleteReservation` в try/catch.

**F4. `already_reserved` синхронизирует список (Medium).** В
`useCreateReservation` добавить `onError`, инвалидирующий `['public','wishlist']`.

**F5. Логин/логаут и кэш (Medium).** При logout и при входе другого
пользователя — `queryClient.clear()` затем выставить `['me']`; обработать ошибку
logout в `Layout`.

**F6. Защита localStorage (Medium).** `ThemeProvider`: обернуть чтение/запись
темы в try/catch.

**F7. Обработка ошибок мутаций (Medium).** `DashboardPage.handleDelete`,
`WishlistEditorPage.handleDeleteItem`/`regenerateSlug`/`move`,
`ManageReservationPage` — try/catch + сообщение об ошибке; убрать «висящие»
`void mutateAsync`.

**F8. Скрытие броней в owner-UI по флагу (High, часть B8).**
`DashboardPage` и `WishlistEditorPage` не показывают `reservedCount`/бейдж
`isReserved`, когда `hideReservationsFromOwner === true`. Бейдж «куплено» в
`ManageReservationPage` дизейблить при статусе `Purchased`.

**F9. Обработка ошибки загрузки списков (Medium).** `DashboardPage` показывает
`errors.generic` при `error`, а не «списков нет».

**F10. Ключи локалей (Medium).** Добавить в `en.json`/`ru.json` коды
`file_required`, `file_too_large`, `invalid_image`, `invalid_request`; обновить
`auth.passwordHint` под реальную политику пароля.

### 5.3 Тулинг

**T1. CI (Medium).** `.github/workflows/ci.yml`: `permissions: contents: read`,
workflow-level `concurrency` с `cancel-in-progress: true`, `timeout-minutes` у
job `e2e`, кэш NuGet по хэшу `*.csproj`/`MyWishes.slnx`.

**T2. e2e (Medium).** `reuseExistingServer: !process.env.CI`; добавить
`@types/node` в devDependencies e2e.

**T3. Тестовая фабрика (Medium).** `MyWishesApiFactory`: освобождать сначала хост
(`base.DisposeAsync()`), затем контейнер.

### 5.4 Тесты (2)

- Backend (xUnit + Testcontainers):
  - auth: успешный register→login→`/me`; неверный пароль → 401; дубликат email →
    `email_taken`; lockout → 423.
  - items: PUT/DELETE чужого item → 404 (IDOR); PUT возвращает корректный
    `isReserved`; описание и валюта сохраняются.
  - wishlists: `regenerate-slug` меняет slug и уникален; `GET /items`.
  - валидация: `javascript:` URL → 400; цена > лимита → 400 (а не 500).
  - uploads: скачанный по `url` файл отдаётся (200 + `nosniff`); >5 МБ → 400;
    сменный CSRF.
  - защита сюрприза: при `hide=true` владелец видит 0/`false`; при `hide=false` —
    количество, но никогда имя/заметку (проверка тела `/items` и `/wishlists`).
  - reorder: дубликаты/чужие id → 400; детерминированный порядок.
- Frontend (Vitest, минимально): сетап `vitest` + `@testing-library/react` +
  `jsdom`, скрипт `test`; тесты на чистые функции `forms.ts` (scheme/price/
  passthrough currency+description) и `apiClient` retry/parse.

## 6. Трассировка к находкам ревью

| Находка | Раздел |
|---|---|
| XSS `javascript:` URL | B1, F1 |
| Потеря description/currency | B2, F2 |
| `HideReservationsFromOwner` | B8, F8, DESIGN |
| `isReserved` в PUT-ответе | B3 |
| Цена → 500 | B4, F2 |
| Auth без rate limit | B5 |
| Manage-токен в логах | B9 |
| Cookie/HTTPS/forwarded | B6 |
| Rate limiter по IP | B5, B6 |
| `DbUpdateException` → 409 | B7 |
| Кэш после logout | F5 |
| Политика пароля | B10, F10 |
| localStorage темы | F6 |
| Upload size/CSRF/лимиты | B5, B12 |
| ReserveControl error hidden | F3 |
| already_reserved stale | F4 |
| Локальные ключи ошибок | F10 |
| Unhandled mutateAsync | F7 |
| Reorder дубликаты | B11 |
| Dashboard без error | F9 |
| Тест-фабрика host leak | T3 |
| CI permissions/concurrency/timeout/cache | T1 |
| e2e reuseExistingServer/@types/node | T2 |

## 7. Верификация

- `dotnet test MyWishes.slnx` — все зелёные; покрытие прикладного кода не ниже
  текущего (85% line / 85.5% branch). Это **ручной критерий ревью**, а не CI-гейт:
  отдельного enforcement в CI не добавляем (порог ветвлений на новом коде был бы
  хрупким). «Прикладной код» = весь отчёт метрик за вычетом
  `*.Migrations.*` и сгенерированного OpenAPI-кода.
- `cd web; npm run lint; npm run build; npm run test`.
- `cd e2e; npm run test:e2e` (нужны Docker Postgres + миграции).
- Ручная проверка XSS: сохранение `javascript:` URL отклоняется; обычный URL —
  ок.
- Затем — `requesting-code-review` для верификации итогового дифа.

## 8. Отложено (Low из ревью)

Modulo-bias в slug, `Guid.Empty` в `ClaimsPrincipalExtensions`, дубликаты
хелперов ошибок, мёртвые ключи локалей и `ToSummary`, EF без
`CancellationToken`, `daysUntil` для прошлых дат, `AntiforgeryEndpointFilter`
doc-mismatch, гонка reorder-кнопок, `ErrorBoundary` для ленивых чанков,
cross-tab синхронизация темы, вложенные тернарники, `ApiError.fields`.

## 9. Порядок работ (черновой)

1. Backend security/correctness: B1, B3, B4, B7, B9.
2. Backend surprise/rate/infra: B8, B5, B6.
3. Frontend: F1–F10.
4. Тултинг: T1–T3.
5. Тесты backend + Vitest.
6. Верификация и повторное ревью.

## 10. Решения, принятые builder'ом (проверить при чтении)

Ответы на вопросы независимого ревьюера, закрытые мной без обращения к автору
запроса:

1. **Rate limit и тесты.** Политика `auth` — только на `login`/`register`;
   `/csrf`/`me`/`logout` не лимитируются. Весь rate limiter выключен в
   `Development`, поэтому e2e и интеграционные тесты получают живой эндпоинт без
   429. Лимитер автотестом не покрывается.
2. **Покрытие.** «Не ниже текущего» — ручной критерий ревью, не CI-гейт; порог в
   CI не добавляется. Прикладной код = отчёт минус миграции и generated-OpenAPI.
3. **Forwarded headers.** Доверяем loopback-прокси по умолчанию; `KnownProxies`/
   `KnownNetworks` под прод-топологию не настраиваем (прод-деплой — не-цель),
   ограничение задокументировано.
4. **Политика пароля.** Выбран вариант «повторить политику Identity в
   валидаторе» (безопаснее, ошибка приходит как `validation_failed`), а не
   ослабление Identity. Затрагивает backend + hint-текст.
5. **`isReserved` в PUT.** Маскировка B8 управляет всеми owner-ответами, включая
   PUT: при `hide=true` → `false`, при `hide=false` → корректный `true`. B3 —
   только добавление `Include`.

