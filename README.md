# MyWishes

Веб-приложение для обмена списками желаний перед днём рождения.
Главная особенность — **защита сюрприза**: даритель отмечает подарок как «я беру», но владелец
списка этого не видит.

Полное описание — в [`docs/DESIGN.md`](docs/DESIGN.md).

## Стек

- **Backend:** ASP.NET Core (.NET 10) Minimal API, EF Core + PostgreSQL, ASP.NET Core Identity, Serilog
- **Frontend:** Vite + React 19 + TypeScript, TanStack Query, React Router, TailwindCSS v4, i18next (ru/en)
- **Инфра:** Docker Compose (api + postgres), GitHub Actions CI

## Структура

```
src/MyWishes.Api/      Web API (Domain, Data, Features, Common)
tests/MyWishes.Api.Tests/  xUnit + WebApplicationFactory + Testcontainers
web/                   React SPA
docs/DESIGN.md         Проектная документация
docker-compose.yml     Локальный запуск api + postgres
```

## Запуск локально

### 1. База данных

```powershell
docker compose up -d postgres
```

### 2. Backend

```powershell
dotnet tool restore                       # ставит dotnet-ef из манифеста
dotnet ef database update --project src/MyWishes.Api --startup-project src/MyWishes.Api
dotnet run --project src/MyWishes.Api     # http://localhost:5000
```

- Health: `GET http://localhost:5000/health`
- OpenAPI (dev): `http://localhost:5000/openapi/v1.json`

### 3. Frontend

```powershell
cd web
npm install
npm run dev                                # http://localhost:5173 (прокси /api → :5000)
```

## Полезные команды

```powershell
# Backend
dotnet build MyWishes.slnx
dotnet test  MyWishes.slnx
dotnet ef migrations add <Name> --project src/MyWishes.Api --startup-project src/MyWishes.Api --output-dir Data/Migrations

# Frontend
cd web; npm run lint; npm run build
```

## E2E (Playwright)

Требуется запущенный PostgreSQL (`docker compose up -d postgres`) и применённые миграции.
Конфиг сам поднимает API и Vite dev-сервер.

```powershell
cd e2e
npm ci
npx playwright install chromium
npm run test:e2e
```

## PWA

Приложение устанавливается на домашний экран и после первой загрузки открывается
без сети: кешируется только оболочка и статические файлы сборки, данные и картинки
всегда запрашиваются у сервера.

- Требует HTTPS (или `localhost`): в проде сайт открыт по `https://<домен>:8443`.
- Локальная проверка: `cd web; npm run build; npm run preview` — в DevTools →
  Application видны Manifest и Service Workers; включите офлайн и перезагрузите.
- Проверка состава сборки: `cd web; npm run check:pwa`.
- Иконки PWA: `cd web; npm run pwa:assets` (исходник — `web/public/pwa/logo.svg`).
- Откат обычный: вернуть предыдущую ревизию и пересобрать. Установленный service
  worker не мешает онлайн-работе; для полного удаления PWA выпускается сборка с
  самоудалением service worker.

## Этапы

| Этап | Содержание | Статус |
|---|---|---|
| 0 | Каркас: solution, API, SPA, docker, миграции, CI | ✅ |
| 1 | Auth: регистрация / вход / выход / me | ✅ |
| 2 | Вишлисты и желания (CRUD владельца) | ✅ |
| 3 | Публичная страница по ссылке + шаринг (QR) | ✅ |
| 4 | Резервации: create / manage / cancel + правила сюрприза | ✅ |
| 5 | Полировка: загрузка картинок, код-сплиттинг | ✅ |
