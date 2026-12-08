# MyWishes — прод-деплой на VM в Proxmox (design)

Дата: 2026-12-06
Статус: черновик на утверждение

## 1. Зачем

Сейчас проект живёт только локально (dev: `docker compose up -d postgres` + `dotnet run` +
`npm run dev`). Есть CI (`ci.yml`), но деплоя нет. Нужно, чтобы приложение реально работало
на VM в Proxmox и было доступно извне по HTTPS: владелец открывает сайт и кидает гостям
публичные ссылки на вишлисты (`/w/{slug}`).

Контекст инфраструктуры:

- Домашний Proxmox, **один белый IP** на роутере. На том же хосте уже работает
  **doska2.0** — с Caddy и Let's Encrypt (см. §6.2).
- На роутере проброшены порты **80** и **8443**; **443 занят** другим сервисом.
- У домена **нет API** у DNS-провайдера → DNS-01 невозможен, сертификаты только HTTP-01
  (нужен порт 80).
- Машина разработчика (где запускается opencode) — в той же локалке, что и Proxmox.

## 2. Цели

- Поднять prod-стек mywishes на отдельной VM: web (SPA + прокси API), API, PostgreSQL.
- Один origin `https://mywishes.<домен>:8443`: SPA на корне, `/api/*` и `/uploads/*` → API.
- Общий **edge-прокси** (своя VM/LXC) владеет 80/8443, выпускает сертификаты для всех
  поддоменов и разводит по `Host`. Подключить к нему и mywishes, и doska2.0.
- Деплой — **вручную запускаемым скриптом** из сессии (как в doska2.0), без GitHub Actions:
  push в `main` → скрипт по SSH тянет код на VM и пересобирает.
- Приложение переживает передеплой без разлогина (persist DataProtection keys).
- Схема БД накатывается автоматически на проде.
- Не ломать локальный dev и e2e.

## 3. Не-цели

- Zero-downtime / blue-green: один инстанс, короткий простой допустим.
- GitHub Actions-деплой и self-hosted runner — сознательно отказались.
- Staging / второе окружение.
- Ограничение публичной регистрации — сознательно оставляем открытой (см. §4).
- Доступ извне без port forwarding (туннели).
- Изменение локального `docker-compose.yml`.

## 4. Анти-цели

- Не публиковать `api` и `postgres` наружу.
- Не коммитить секреты (пароли, SSH-ключи) в репозиторий.
- Не требовать TLS/HTTPS в локальном `Development` (e2e ходит по `http://localhost`).
- Не ломать `dotnet test`, `npm run test` и `e2e` в CI.
- Не усложнять деплой: одна команда в сессии.

## 5. Констрейнты

- Стек: ASP.NET Core (.NET 10) Minimal API + EF Core/Postgres; Vite + React SPA.
- Cookie-аутентификация (`HttpOnly`, `SameSite=Lax`) + antiforgery; SPA и API на одном origin.
- `POST /api/auth/register` без авторизации — **оставляем открытым**.
- `Program.cs` уже вызывает `UseForwardedHeaders`, но **не** конфигурирует доверенные прокси
  (§7.1).
- `Program.cs` не настраивает DataProtection (§7.2) и не применяет миграции (§7.3).
- `Dockerfile` API есть; **Dockerfile для web — нет**.
- `.dockerignore` исключает `**/dist/`, `docs/`, `.github/`, `*.md`.
- Runtime-образ ASP.NET **не содержит** SDK и `dotnet ef`.
- Один белый IP, порты 80 и 8443, порт 443 занят, DNS-API нет.
- Репозиторий: `github.com/maksim-kuznetsov/mywishes`.

## 6. Рассмотренные подходы

### 6.1. Способ доставки кода на VM

| Вариант | Trade-off |
|---|---|
| **A. VM тянет из GitHub (выбран)** | Как в doska2.0, проверено; нужен push в `origin` до деплоя |
| B. Пушить рабочую копию с машины (`tar \| ssh`) | Уезжают незапушенные коммиты, GitHub не нужен; больше своей обвязки |
| C. Локальная сборка образов + `docker save`/`load` | Самый тяжёлый и хрупкий |

Выбран **A** (решение пользователя): на VM git-клон, деплой-скрипт делает `git pull` +
`docker compose up -d --build`. GitHub остаётся транспортом кода, но **без Actions**.

### 6.2. TLS-терминация (вопрос «расширить или дублировать»)

Один белый IP и занятые 80/443 не дают двум Caddy сосуществовать на одних портах.

| Вариант | Trade-off |
|---|---|
| **A. Отдельный edge-прокси (выбран)** | Один Caddy владеет 80/8443, сертификаты и роутинг по Host для всех сервисов; проекты развязаны. Один раз перенастроить doska2.0 |
| B. Встроить mywishes в Caddy doska2.0 | Минимум работы; но проекты связаны намертво, трогаем чужой прод |
| C. Свой Caddy у mywishes на отдельном порту + DNS-01 | doska не трогаем; но нужен DNS-API (его нет) → нереализуемо |

Выбран **A**. Edge берёт на себя 80 (для ACME HTTP-01) и HTTPS-порт; doska2.0 переезжает
за него (её Caddy убирается, web отдаётся во внутреннюю сеть). DNS-01 отпадает — API нет.

### 6.3. Раздача SPA

| Вариант | Trade-off |
|---|---|
| **Отдельный web-образ (nginx) (выбран)** | Как в doska2.0; TLS и роутинг — на edge, web только статика + прокси |
| Встроить `web/dist` в API | Требует SPA-fallback в коде API |

Выбран отдельный web-образ: не трогаем API, отдельная сборка web, единый паттерн с doska2.0.

### 6.4. Миграции на проде

| Вариант | Trade-off |
|---|---|
| **Авто на старте API по флагу (выбран)** | Просто для одного инстанса; риск «миграция блокирует старт» |
| Одноразовый migrate-контейнер | Чище, но нужен SDK-образ |

Выбран авто-старт по флагу `Database:MigrateOnStartup` (по умолчанию `false`, на проде `true`).

### 6.5. Тип гостевой системы mywishes

| Вариант | Trade-off |
|---|---|
| **VM (Ubuntu 24.04) (рекомендую)** | Предсказуемый Docker, снапшоты Proxmox; дороже по RAM |
| LXC + Docker | Легче; нужны `nesting`/`keyctl`, возможны проблемы overlayfs на ZFS |

Рекомендую **VM** для mywishes (стек из четырёх контейнеров, важна предсказуемость Docker)
и **LXC** для edge (нагрузка копеечная, Docker не нужен — Caddy нативно).

## 7. Изменения в коде

### 7.1. Trusted proxies для forwarded headers

`Program.cs:161` создаёт `ForwardedHeadersOptions` только с флагом `ForwardedHeaders`,
не трогая `KnownProxies`/`KnownNetworks`. По умолчанию .NET доверяет только loopback; за
Caddy/nginx (это docker-сеть, не loopback) `X-Forwarded-Proto`/`X-Forwarded-For`
игнорируются → cookie без `Secure`, rate limiter считает по IP прокси, `UseHttpsRedirection`
может зациклиться.

**Решение:** очистить `KnownNetworks` и `KnownProxies` (доверяем любому, кто достучался
до API). Безопасно: порт API наружу не публикуется, достаёт его только web-контейнер.

### 7.2. Персистентность DataProtection keys

DataProtection не настроен — ключи пишутся внутрь контейнера и теряются при пересоздании,
инвалидируя cookie входа и antiforgery-токены после каждого деплоя.

**Решение:**

```csharp
var keysPath = Path.Combine(app.Environment.ContentRootPath, "storage", "keys");
Directory.CreateDirectory(keysPath);
builder.Services
    .AddDataProtection()
    .SetApplicationName("MyWishes")
    .PersistKeysToFileSystem(new DirectoryInfo(keysPath));
```

`storage/keys` монтируется в volume `keys-data`. Пакет не нужен —
`AddDataProtection` входит в shared framework.

### 7.3. Автоприменение миграций

В `Program.cs` после `builder.Build()`:

```csharp
if (app.Configuration.GetValue("Database:MigrateOnStartup", false))
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}
```

Готовность БД обеспечивается `depends_on: postgres: condition: service_healthy`.

### 7.4. Локальный dev не меняется

`MigrateOnStartup` по умолчанию `false`; HTTPS-редирекция уже под `if (!IsDevelopment())`.

## 8. Инфраструктура

### 8.1. Edge-прокси (новая LXC)

- LXC `edge`, Debian 12/13, 1 vCPU / 512 МБ, статический LAN-IP.
- Caddy нативно (официальный apt-репозиторий) + systemd; Docker не нужен.
- Слушает HTTP `:80` (ACME HTTP-01 и редирект на 443) и HTTPS на внутреннем
  порту `443`. Снаружи HTTPS и HTTP отдаёт **VPS-шлюз** (nginx, L4/SNI на 443 и
  8443 → home:8443, и :80 → home:80), см. репозиторий `fe-proxy`. Не задавать
  `https_port 8443`: тогда Caddy уходит в TLS-ALPN на нестандартном порту,
  который Let's Encrypt не проверяет, и сертификат не выпускается.
- Caddyfile: по `site`-блоку на поддомен, каждый `reverse_proxy` на LAN-адрес
  соответствующего web:
  - `doska.<домен>` → `http://<doska-ip>:8080`
  - `mywishes.<домен>` → `http://<mywishes-ip>:8080`
- Сертификаты Let's Encrypt автоматически (ACME-email из конфига).

### 8.2. VM mywishes (новая VM)

- Ubuntu Server 24.04 LTS, 2 vCPU / 2 ГБ RAM / 20 ГБ диск, статический LAN-IP, swap 2 ГБ.
- Docker Engine + compose plugin. Пользователь `deploy`, SSH по ключу (LAN).
- Проект в `/srv/mywishes` (git-клон), секреты в `/srv/mywishes/.env` (`chmod 600`).

### 8.3. doska2.0 (перенастройка, один раз)

- Убрать сервис `caddy` из `docker-compose.prod.yml`; web отдавать во внутреннюю сеть
  (publish на LAN-IP:8080, наружу не смотрит).
- Приём TLS и роутинг переходят к edge. Внешний URL doska сохраняется
  (`https://doska.<домен>:8443`).

### 8.4. Роутер

- Проброс **80 → edge:80** и **8443 → edge:443** (переводим оба с хоста doska на edge).
- 22 наружу не открываем (SSH деплоя — только из LAN).
- Порт 443 остаётся занятым другими сервисами — не трогаем.

## 9. Артефакты в репозитории (mywishes)

- `web/Dockerfile` — multi-stage: `node:22-alpine` собирает `web/dist`,
  затем `nginx:1.27-alpine` кладёт статику в `/usr/share/nginx/html` и `deploy/nginx.conf`.
- `deploy/nginx.conf` — статика SPA (`try_files ... /index.html`), `location /api/` и
  `location /uploads/` → `api:8080`, проброс `X-Forwarded-*` (как в doska2.0).
- `docker-compose.prod.yml` — сервисы `api`, `web`, `postgres` (без Caddy). Порты наружу
  не публикуются, кроме web на LAN-IP; volumes `postgres-data`, `uploads-data`, `keys-data`;
  healthcheck у postgres.
- `deploy/release.sh` — бэкап → `git pull --ff-only` → `docker compose up -d --build` →
  ожидание `/api/health` → откат на предыдущую ревизию при ошибке.
- `deploy/backup.sh`, `deploy/restore.sh`, `deploy/_common.sh` — как в doska2.0
  (дамп БД, архив загрузок, хранение N дней).
- `deploy/deploy.ps1` — локальная точка входа (PowerShell): проверка, что всё запушено,
  затем `ssh <vm> 'cd /srv/mywishes && bash deploy/release.sh'`.
- `deploy/edge/Caddyfile` — Caddyfile edge-узла (общий для mywishes и doska2.0) и
  `deploy/edge/README.md` с разовой установкой edge.
- `deploy/DEPLOY.md` — установка с нуля (edge, VM, секреты), выпуск изменений, откат.
- `.agents/skills/deploy/SKILL.md` — процедура деплоя для агента (как в doska2.0).
- `appsettings.json` прода не требуется: connection string, env и флаг миграции из compose.

## 10. Процесс деплоя (вручную, из сессии)

```
локально: git push в main            # код в origin
локально: deploy/deploy.ps1          # проверяет «всё запушено», затем:
           ssh <vm> 'cd /srv/mywishes && bash deploy/release.sh'
на VM (release.sh):
   1) backup.sh (pg_dump + uploads)
   2) git pull --ff-only             # ревизия старая → новая
   3) docker compose -f docker-compose.prod.yml up -d --build
   4) ждать api healthy (до 180 с), проверка https://mywishes.<домен>:8443/health
   5) при ошибке — git checkout <пред.ревизия> && up -d --build
```

Тома `postgres-data`, `uploads-data`, `keys-data` переживают деплой и откат.

## 11. Что остаётся строителю

- Точные размеры гостей (VM/LXC) и статические IP.
- Имена сервисов/сети и конкретные LAN-адреса в Caddyfile и `.env`.
- Заголовки безопасности на edge сверх того, что отдаёт приложение (HSTS уже есть в API
  при `Production`).
- Формат имён бэкапов и срок хранения (по умолчанию 14 дней, как в doska2.0).
- Порядок первого ручного старта: edge → перенастройка doska → mywishes.

## 12. Риски и их обработка

- **Сертификат не выпускается.** Причина обычно: A-запись не обновилась, порт 80 не доходит
  до edge, или лимиты Let's Encrypt. Диагностика: `journalctl -u caddy -f` (Caddy на edge
  работает нативно, не в docker). DNS-API нет, поэтому
  HTTP-01 — единственный путь; порт 80 обязателен.
- **Миграция падает и блокирует старт.** Смотреть `compose logs api`; временно
  `Database:MigrateOnStartup=false` и накатить вручную.
- **Единая точка отказа edge.** Если edge лежит — недоступны оба сервиса. Для дома приемлемо;
  конфиг edge минимален и версионируется.
- **Общий белый IP и занятый 443.** Внешний HTTPS — только на 8443; это осознанно.

## 13. Порядок работ (этапы)

1. **Edge-узел** (общая инфраструктура): LXC + Caddy + Caddyfile; проброс 80/8443.
2. **doska2.0** за edge: убрать её Caddy, отдать web внутрь; проверить, что старый URL жив.
3. **mywishes**: правки в коде (§7), web-образ, compose.prod, скрипты деплоя, первый запуск.
4. Проверка сквозного деплоя: правка → push → `deploy.ps1` → сайт обновился.

Этап 1–2 — общая инфраструктура, технически отдельная задача; этап 3 — сам деплой mywishes.
