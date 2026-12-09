# MyWishes — проектирование

Веб-приложение, где пользователи ведут списки желаний и делятся ими перед днём рождения.
Ключевая особенность — **защита сюрприза**: даритель отмечает подарок как «я беру», но владелец
списка этого не видит.

## 1. Зафиксированные решения

| Решение | Выбор |
|---|---|
| UI | React + TypeScript SPA (Vite) |
| Backend | ASP.NET Core Web API (.NET 10) |
| БД | PostgreSQL (EF Core + Npgsql) |
| Доступ гостей | Публичная ссылка, без регистрации |
| Аутентификация владельца | Cookie (HttpOnly) + antiforgery |
| Резервации | Полностью скрыты от владельца |
| Картинки | Загрузка файлов на диск сервера |
| Уведомления | Пока не делаем |
| Денежный пул | Не нужен (1 позиция = 1 даритель) |
| Локализация | ru + en сразу (i18n с первого дня) |
| Темы | Светлая/тёмная + пресеты оформления сразу |

## 2. Домен

### User
| Поле | Тип | Заметки |
|---|---|---|
| Id | Guid | PK |
| Email | string | уникальный, логин |
| DisplayName | string | отображаемое имя |
| PasswordHash | string | ASP.NET Core Identity |
| CreatedAt | DateTimeOffset | |

### Wishlist
| Поле | Тип | Заметки |
|---|---|---|
| Id | Guid | PK |
| OwnerId | Guid | FK → User |
| Title | string | «Мой день рождения 2027» |
| Description | string? | |
| OccasionType | enum | Birthday, NewYear, Wedding, Custom |
| BirthdayDate | DateOnly? | для обратного отсчёта |
| Slug | string | уникальный, публичная ссылка `/w/{slug}` |
| Visibility | enum | Unlisted (по умолчанию), Public |
| ThemePreset | string | пресет оформления публичной страницы |
| HideReservationsFromOwner | bool | по умолчанию `true` |
| CreatedAt / UpdatedAt | DateTimeOffset | |

### WishItem
| Поле | Тип | Заметки |
|---|---|---|
| Id | Guid | PK |
| WishlistId | Guid | FK |
| Title | string | |
| Description | string? | |
| Url | string? | ссылка на товар |
| ImageUrl | string? | |
| Price | decimal? | |
| Currency | string | по умолчанию RUB |
| Priority | enum | Low, Medium, High, MustHave |
| SortOrder | int | ручная сортировка |
| CreatedAt | DateTimeOffset | |

### Reservation («я дарю»)
| Поле | Тип | Заметки |
|---|---|---|
| Id | Guid | PK |
| WishItemId | Guid | FK, уникальность: 1 активная резервация на item |
| ReserverName | string | гость вводит сам |
| ReserverEmail | string? | опционально |
| Note | string? | видно только дарителю |
| Status | enum | Reserved, Purchased |
| ManageToken | string | секрет для отмены/изменения резерва гостем |
| CreatedAt | DateTimeOffset | |

> Идентичности гостя как сущности нет: гость подтверждается через `ManageToken`,
> который сохраняется в `localStorage` его браузера. Этого достаточно для MVP.

## 3. Правила сюрприза (важно для API)

1. Владелец **никогда** не получает в API данные о том, кто зарезервировал позицию.
2. При `HideReservationsFromOwner = true` (значение по умолчанию) владелец **не видит броней вообще**:
   ни `reservedCount`, ни `isReserved`. При `false` владелец видит только агрегатное число
   (`reservedCount` по списку и `isReserved` по желанию). Имя и заметку дарителя не отдаём никогда.
3. Гость по публичной ссылке видит, какие позиции уже заняты, но не видит **кто** их занял.
   Гость видит по каждой позиции ссылку в магазин (с favicon), может скрыть
   занятые позиции фильтром и поделиться списком; в шапке — счётчик свободных
   позиций. *(уточнено 2026-12-07, коммит 4213116)*
4. Резервация на уже занятую позицию отклоняется (`409 Conflict`).
5. Владелец **может** зарезервировать желание в своём списке, но такая бронь не подсвечивается
   и не отличается от гостевой: она хранится обезличенно (владелец тоже не видит, что это он).

## 4. Архитектура

```
mywishes/
├─ src/
│  ├─ MyWishes.Api/            # Minimal API, feature-folders (vertical slice)
│  │  ├─ Features/
│  │  │  ├─ Auth/              # register, login, logout, me
│  │  │  ├─ Wishlists/         # CRUD списков (owner)
│  │  │  ├─ WishItems/         # CRUD желаний (owner)
│  │  │  └─ Public/            # просмотр и резервация по slug (guest)
│  │  ├─ Domain/               # сущности, enum'ы
│  │  ├─ Data/                 # AppDbContext, конфигурации EF, миграции
│  │  ├─ Common/               # Result, ошибки, валидация
│  │  └─ Program.cs
│  └─ MyWishes.Api.Tests/      # xUnit + WebApplicationFactory + Testcontainers
├─ web/                        # React + TS SPA (Vite)
│  ├─ src/
│  │  ├─ app/                  # роутинг, провайдеры (query, theme, i18n)
│  │  ├─ features/             # auth, wishlists, public, reservations
│  │  ├─ lib/                  # apiClient (fetch), queryClient
│  │  ├─ locales/              # ru.json, en.json
│  │  └─ components/ui/        # shadcn/ui
│  └─ vite.config.ts           # dev-proxy /api → localhost:5000
├─ docker-compose.yml          # api + postgres
├─ MyWishes.sln
└─ docs/DESIGN.md
```

Слоёность намеренно лёгкая: один API-проект с feature-folder'ами. Если вырастет — вынесем
`Domain`/`Infrastructure` в отдельные сборки.

## 5. Стек

**Backend**
- .NET 10, Minimal API + endpoint groups
- EF Core 10 + Npgsql
- ASP.NET Core Identity (Guid-ключи) для аккаунтов
- FluentValidation для входных DTO
- Serilog для логов
- Встроенный OpenAPI (.NET 10) для Swagger/скаляра

**Frontend**
- Vite + React 19 + TypeScript
- TanStack Query (данные) + React Router (роутинг)
- TailwindCSS + shadcn/ui
- react-hook-form + zod (формы)
- i18next + react-i18next (ru/en), `Intl.*` для форматирования
- next-themes (light/dark/system) + пресеты оформления вишлиста
- qrcode.react (QR публичной ссылки)
- PWA: установка на домашний экран, офлайн-оболочка, управляемое обновление,
  безопасные зоны *(2026-12-09, см. `docs/superpowers/specs/2026-12-09-pwa-design.md`)*

**Инфра / тесты**
- Docker multi-stage; SPA-статика раздаётся nginx (или из `wwwroot` API)
- docker-compose: `api` + `postgres`
- xUnit + Testcontainers (Postgres) + `WebApplicationFactory`

## 6. Аутентификация

- Владелец: ASP.NET Core Identity.
- SPA и API на одном origin → **cookie-аутентификация** (HttpOnly, SameSite=Lax) + antiforgery.
  В dev — Vite-прокси `/api` на backend, тогда cookie «первосторонние».
- Альтернатива (если понадобится мобильный клиент): JWT access + refresh. Заложить позже.
- Гость: ничего не хранит, кроме `ManageToken` резерваций в `localStorage`.

## 7. API-поверхность (черновик)

### Auth (owner)
```
POST   /api/auth/register        {email, displayName, password}
POST   /api/auth/login           {email, password}
POST   /api/auth/logout
GET    /api/auth/me
```

### Wishlists (owner, auth required)
```
GET    /api/wishlists
POST   /api/wishlists
GET    /api/wishlists/{id}
PUT    /api/wishlists/{id}
DELETE /api/wishlists/{id}
POST   /api/wishlists/{id}/regenerate-slug
```

### WishItems (owner, auth required)
```
GET    /api/wishlists/{id}/items
POST   /api/wishlists/{id}/items
PUT    /api/items/{itemId}
DELETE /api/items/{itemId}
PUT    /api/wishlists/{id}/items/order   {itemIds: [...]}
```

### Загрузка картинок (owner, auth required)
```
POST   /api/uploads/images   multipart/form-data (file) → { url }
```
- Файл валидируется по сигнатуре (магическим байтам: JPEG/PNG/WebP/GIF) и размеру (≤ 5 МБ),
  пересохраняется с сгенерированным именем. Не-картинки отклоняются (`invalid_image`).
- Физически кладётся в `storage/uploads/{yyyy}/{MM}/{guid}.{ext}`.
- Раздаётся статикой по `/uploads/...` с `X-Content-Type-Options: nosniff` и долгим кэшем;
  путь пишется в `WishItem.ImageUrl`.
- `storage/` исключается из git; в docker — монтируемый volume.
- **Почему без ресайза**: ImageSharp 3.x требует платную лицензию для Release, а 2.x имеет
  открытые CVE. Поэтому серверная обработка не тянет стороннюю библиотеку. Если понадобится
  ресайз/авто-ориентация — добавим `SkiaSharp` (MIT) или `PhotoSauce.MagicScaler` (MIT).

### Public (guest, no auth)
```
GET    /api/public/wishlists/{slug}                    → список + isReserved (без имён дарителей)
POST   /api/public/items/{itemId}/reservations         {name, email?, note?} → {manageToken}
GET    /api/public/reservations/{manageToken}          → детали своей резервации
PATCH  /api/public/reservations/{manageToken}          {status}  (Reserved → Purchased)
DELETE /api/public/reservations/{manageToken}          (отмена)
```

Owner-ответы намеренно **не содержат** `ReserverName`/`Note` — только `reservedCount`.

## 8. Ключевые сценарии

**Владелец**
1. Регистрируется → создаёт вишлист, ставит дату ДР.
2. Добавляет желания (название, ссылка, цена, приоритет).
3. Копирует публичную ссылку / QR → рассылает друзьям.
4. Видит только «занято N из M» — без деталей.

**Гость (без входа)**
1. Открывает `/w/{slug}` → видит список, занятые позиции помечены.
   Ссылка на товар вынесена в заметную кнопку с favicon магазина; есть фильтр
   «Скрыть занятое», счётчик свободного и кнопка «Поделиться»
   *(2026-12-07, коммит 4213116)*.
2. Жмёт «Я подарю» → вводит имя → получает `manageToken` в браузер.
3. Может позже отметить «куплено» или отменить резервацию (по токену).

## 9. Безопасность и приватность

- Slug — короткий случайный (например 10 символов base62), неперебираемый.
- Rate-limiting на публичные endpoint'ы (`/public/*`) против спама резервациями.
- `ManageToken` — криптостойкий (32 байта), сравнение без утечки по времени.
- Никакие PII дарителей не отдаются владельцу и другим гостям.
- Публичные страницы — `noindex` для поисковиков (по умолчанию).

## 10. Roadmap

| Этап | Содержание |
|---|---|
| 0 | Solution, React-SPA, docker-compose с Postgres, EF-миграции, CI, каркас i18n и тем |
| 1 | Auth: регистрация/вход/выход/me |
| 2 | Wishlists + WishItems CRUD (owner) |
| 3 | Публичная страница по slug + шаринг (ссылка, QR) |
| 4 | Резервации: create/manage/cancel + правила сюрприза |
| 5 | Полировка: обратный отсчёт, загрузка картинок, темы оформления |

## 11. Резервации — принятые правила

- **Один подарок — один даритель.** Уникальный индекс на активную резервацию по `WishItemId`;
  повторная попытка — `409 Conflict`.
- **Владелец может бронировать своё**, но бронь обезличена и не подсвечивается (см. п.5 разд. 3).
- **Удаление желания с активной бронью.** UI предупреждает: «занято N позиций, кто — неизвестно»;
  удаление необратимо, канала уведомить дарителей нет.
- **Потеря `ManageToken`.** Восстановления нет (MVP): позиция остаётся занятой, отменить её
  сможет только тот, у кого сохранён токен. E-mail-восстановление — возможная фича на будущее.
- **Повторный визит гостя.** Фронт хранит свои токены в `localStorage` и помечает такие позиции
  как «вы взяли», показывая кнопки «Куплено» / «Отменить».
- **Дубли в списке.** Два одинаковых желания — две независимые позиции.

## 12. Модель доступа

- **Unlisted** — только по ссылке, не индексируется. **По умолчанию** для новых списков.
- **Public** — то же, но явно разрешена индексация и попадание в каталог (если появится).
- **Private (с приглашениями)** — в MVP не реализуем; значение enum закладываем, но в UI
  не показываем до отдельного этапа.

## 13. Локализация и темы (закладываем сразу)

**i18n**
- Frontend: `i18next` + `react-i18next`; переводы в `web/src/locales/{ru,en}.json`.
- Язык по умолчанию — из `navigator.language`, переключатель в UI, выбор в `localStorage`.
- Даты/числа/валюты — через `Intl.*` (без сторонних date-либ).
- Backend: сообщения об ошибках — *коды* (`error.code`), а не готовый текст; локализует фронт.

**Темы**
- TailwindCSS + CSS-переменные; `next-themes` для переключения light/dark/system.
- Пресеты оформления вишлиста (цвет/шрифт/фон) — поле `Wishlist.ThemePreset` (string/enum),
  рендерится на публичной странице. Владелец выбирает из набора пресетов.

## 14. Принятые уточнения

- **Срок жизни публичной ссылки** — бессрочно (до отзыва/удаления списка владельцем).
- **Пресеты оформления** — 3 базовых: `Minimalism`, `Festive`, `Warm`.
- **Public-видимость** — это только разрешение на индексацию (`noindex` снимается); общего
  каталога публичных списков не делаем.

