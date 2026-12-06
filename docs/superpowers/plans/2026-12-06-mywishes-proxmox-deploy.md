# MyWishes Proxmox deploy Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Развернуть mywishes на отдельной VM в Proxmox за общим edge-прокси, с ручным деплоем одной командой из сессии.

**Architecture:** VM mywishes поднимает `docker compose` из трёх сервисов: `web` (nginx: SPA + `/api`, `/uploads`, `/health` → `api`), `api` (.NET 10, авто-миграции на старте, persistent DataProtection keys), `postgres`. Наружу ничего не публикуется, кроме `web:8080` на LAN — к нему ходит edge-узел (Plan `2026-12-06-home-edge-ingress.md`). Код на VM тянется из GitHub; деплой запускается локальным скриптом по SSH.

**Tech Stack:** ASP.NET Core (.NET 10) Minimal API, EF Core/Postgres, Vite + React SPA, nginx 1.27-alpine, Node 22, Docker Compose, Caddy (edge).

**Spec:** `docs/superpowers/specs/2026-12-06-proxmox-deploy-design.md`

**Depends on:** Plan `2026-12-06-home-edge-ingress.md` (edge-узел должен существовать к Task B10).

## Global Constraints

- Стек фиксирован: `.NET 10`, `Node 22`, `nginx:1.27-alpine`, `postgres:17-alpine`.
- Внешний HTTPS — только `:8443`; ACME HTTP-01 через `:80`; DNS-01 недоступен.
- Один origin на сайт: SPA на корне, `/api/*`, `/uploads/*`, `/health` → API.
- Секретов в репозитории нет; прод-секреты — в `/srv/mywishes/.env` (`chmod 600`).
- Локальный dev не меняется: HTTPS-редирект только при `!Development`; `Database:MigrateOnStartup` по умолчанию `false`.
- Публичная регистрация остаётся открытой (правок в auth нет).
- DataProtection application name — `MyWishes`.
- SSH-деплой только из LAN; порт 22 наружу не открывать.
- Команды PowerShell — если не сказано «bash».

## Review Focus

- **Deep-link рефреш:** прямой заход/перезагрузка на `/w/{slug}` отдаёт `index.html` (SPA-роутинг), а не 404. Ассерт на `try_files $uri $uri/ /index.html` в `deployment.test.ts` (B8); сквозная проверка в B10.
- **`/health` через web:** путь `/health` должен проксироваться на API (иначе деплой-скрипт проверяет здоровье по `index.html`). Ассерт `location = /health` (B8) + проверка `curl http://127.0.0.1:8080/health` (B10).
- **Миграции на пустой БД:** первый деплой создаёт схему на свежем томе. Тест `StartupMigrationTests` (B3).
- **Cookie/antiforgery под HTTPS:** forwarded headers доверяют прокси, иначе логин на проде ломается. Тест `ForwardedHeadersTests` (B1) + сквозная проверка (B10).
- **Редирект HTTP→HTTPS на `:8443`:** `https_port 8443` в edge (проверено в Plan A) + сквозная проверка (B10).

## File Structure

- Modify: `src/MyWishes.Api/Program.cs` — forwarded headers через DI, DataProtection keys, миграции на старте.
- Create: `tests/MyWishes.Api.Tests/ForwardedHeadersTests.cs`
- Create: `tests/MyWishes.Api.Tests/DataProtectionTests.cs`
- Create: `tests/MyWishes.Api.Tests/StartupMigrationTests.cs`
- Create: `deploy/nginx.conf` — SPA + прокси `/api`, `/uploads`, `/health`.
- Create: `web/Dockerfile` — сборка SPA → nginx.
- Create: `docker-compose.prod.yml` — `api`, `web`, `postgres`.
- Create: `.env.example` — прод-переменные (шаблон).
- Create: `deploy/_common.sh`, `deploy/backup.sh`, `deploy/restore.sh`, `deploy/release.sh`.
- Create: `deploy/deploy.ps1` — локальная точка входа.
- Create: `deploy/DEPLOY.md`, `.agents/skills/deploy/SKILL.md`.
- Create: `web/src/test/repo.ts`, `web/src/deploy/deployment.test.ts` — vitest-проверки конфига деплоя.
- Modify: `deploy/edge/Caddyfile`, `deploy/edge/edge.env.example` (добавить mywishes, Task B10).

---

### Task B1: Доверять forwarded headers за прокси

**Files:**
- Modify: `src/MyWishes.Api/Program.cs:157-164`
- Test: `tests/MyWishes.Api.Tests/ForwardedHeadersTests.cs`

**Interfaces:**
- Produces: `ForwardedHeadersOptions` зарегистрированы в DI; `app.UseForwardedHeaders()` без аргументов.

- [ ] **Step 1: Написать падающий тест**

`tests/MyWishes.Api.Tests/ForwardedHeadersTests.cs`:
```csharp
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MyWishes.Api.Tests.Infrastructure;

namespace MyWishes.Api.Tests;

public class ForwardedHeadersTests(MyWishesApiFactory factory) : IClassFixture<MyWishesApiFactory>
{
    [Fact]
    public void Forwarded_headers_trust_all_proxies()
    {
        var options = factory.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;

        Assert.True(options.ForwardedHeaders.HasFlag(ForwardedHeaders.XForwardedProto));
        Assert.True(options.ForwardedHeaders.HasFlag(ForwardedHeaders.XForwardedFor));
        Assert.Empty(options.KnownProxies);
        Assert.Empty(options.KnownNetworks);
    }
}
```

- [ ] **Step 2: Запустить тест — убедиться, что падает**

Run: `dotnet test tests/MyWishes.Api.Tests --filter ForwardedHeadersTests`
Expected: FAIL — `IOptions<ForwardedHeadersOptions>` не зарегистрирован (или `KnownProxies` не пуст).

- [ ] **Step 3: Реализовать**

В `Program.cs` заменить блок `app.UseForwardedHeaders(new ForwardedHeadersOptions { ... })` на конфигурацию через DI и вызвать middleware без аргументов.

Найти (около строки 159):
```csharp
// За TLS-терминирующим прокси берём реальный proto/IP из X-Forwarded-*,
// чтобы cookie получала флаг Secure, а rate limiter считал по клиентскому IP.
app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
});
```
Заменить на:
```csharp
// За TLS-терминирующим прокси (edge Caddy + nginx) берём реальный proto/IP из
// X-Forwarded-*, чтобы cookie получала флаг Secure, а rate limiter считал по клиентскому IP.
// Порт API наружу не публикуется — его достаёт только web из сети compose,
// поэтому доверяем любому прокси.
app.UseForwardedHeaders();
```
А рядом с регистрацией сервисов (до `builder.Build()`) добавить:
```csharp
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});
```

- [ ] **Step 4: Запустить тест — убедиться, что проходит**

Run: `dotnet test tests/MyWishes.Api.Tests --filter ForwardedHeadersTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/MyWishes.Api/Program.cs tests/MyWishes.Api.Tests/ForwardedHeadersTests.cs
git commit -m "feat(api): trust forwarded headers behind reverse proxy"
```

---

### Task B2: Персистентные DataProtection keys

**Files:**
- Modify: `src/MyWishes.Api/Program.cs` (регистрация сервисов, до `builder.Build()`)
- Test: `tests/MyWishes.Api.Tests/DataProtectionTests.cs`

**Interfaces:**
- Consumes: ключ конфигурации `DataProtection:KeysPath`.
- Produces: `AddDataProtection().SetApplicationName("MyWishes").PersistKeysToFileSystem(...)`.

- [ ] **Step 1: Написать падающий тест**

`tests/MyWishes.Api.Tests/DataProtectionTests.cs`:
```csharp
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace MyWishes.Api.Tests;

public class DataProtectionTests
{
    [Fact]
    public void Keys_are_persisted_to_configured_path()
    {
        var keysDir = Directory.CreateTempSubdirectory("mywishes-keys").FullName;

        using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(b => b
                .UseEnvironment("Development")
                .UseSetting("ConnectionStrings:Default",
                    "Host=localhost;Port=5432;Database=x;Username=x;Password=x")
                .UseSetting("DataProtection:KeysPath", keysDir));

        var provider = factory.Services.GetRequiredService<IDataProtectionProvider>();
        provider.CreateProtector("test").Protect("payload");

        Assert.NotEmpty(Directory.GetFiles(keysDir, "*.xml"));
    }
}
```

- [ ] **Step 2: Запустить тест — убедиться, что падает**

Run: `dotnet test tests/MyWishes.Api.Tests --filter DataProtectionTests`
Expected: FAIL — в `keysDir` нет файлов (ключи пишутся в дефолтное расположение).

- [ ] **Step 3: Реализовать**

В `Program.cs` рядом с другими регистрациями (до `var app = builder.Build();`) добавить:
```csharp
// Ключи DataProtection (шифрование cookie входа и antiforgery) пишем на диск,
// иначе при пересоздании контейнера они теряются и всех разлогинит.
var keysPath = builder.Configuration.GetValue<string>("DataProtection:KeysPath")
    ?? Path.Combine(builder.Environment.ContentRootPath, "storage", "keys");
Directory.CreateDirectory(keysPath);
builder.Services
    .AddDataProtection()
    .SetApplicationName("MyWishes")
    .PersistKeysToFileSystem(new DirectoryInfo(keysPath));
```

- [ ] **Step 4: Запустить тест — убедиться, что проходит**

Run: `dotnet test tests/MyWishes.Api.Tests --filter DataProtectionTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/MyWishes.Api/Program.cs tests/MyWishes.Api.Tests/DataProtectionTests.cs
git commit -m "feat(api): persist data protection keys to disk"
```

---

### Task B3: Применять миграции на старте по флагу

**Files:**
- Modify: `src/MyWishes.Api/Program.cs` (после `var app = builder.Build();`)
- Test: `tests/MyWishes.Api.Tests/StartupMigrationTests.cs`

**Interfaces:**
- Consumes: ключ конфигурации `Database:MigrateOnStartup` (по умолчанию `false`).
- Produces: применение миграций на старте при `true`.

- [ ] **Step 1: Написать падающий тест**

`tests/MyWishes.Api.Tests/StartupMigrationTests.cs`:
```csharp
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWishes.Api.Data;
using Testcontainers.PostgreSql;

namespace MyWishes.Api.Tests;

public class StartupMigrationTests
{
    [Fact]
    public async Task Migrations_apply_on_startup_when_enabled()
    {
        await using var postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
        await postgres.StartAsync();

        using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(b => b
                .UseEnvironment("Development")
                .UseSetting("ConnectionStrings:Default", postgres.GetConnectionString())
                .UseSetting("Database:MigrateOnStartup", "true"));

        using var client = factory.CreateClient();   // старт приложения → миграции
        await client.GetAsync("/health");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.NotEmpty(db.Database.GetAppliedMigrations());
    }
}
```

- [ ] **Step 2: Запустить тест — убедиться, что падает**

Run: `dotnet test tests/MyWishes.Api.Tests --filter StartupMigrationTests`
Expected: FAIL — миграции не применены (`GetAppliedMigrations()` пуст).

- [ ] **Step 3: Реализовать**

В `Program.cs` сразу после `var app = builder.Build();` добавить:
```csharp
if (app.Configuration.GetValue("Database:MigrateOnStartup", false))
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}
```

- [ ] **Step 4: Запустить тест — убедиться, что проходит**

Run: `dotnet test tests/MyWishes.Api.Tests --filter StartupMigrationTests`
Expected: PASS.

- [ ] **Step 5: Прогнать весь backend-набор (регрессия)**

Run: `dotnet test MyWishes.slnx`
Expected: PASS (существующие тесты не сломаны).

- [ ] **Step 6: Commit**

```bash
git add src/MyWishes.Api/Program.cs tests/MyWishes.Api.Tests/StartupMigrationTests.cs
git commit -m "feat(api): apply migrations on startup when enabled"
```

---

### Task B4: Web-образ (nginx + SPA)

**Files:**
- Create: `deploy/nginx.conf`
- Create: `web/Dockerfile`

**Interfaces:**
- Produces: образ, слушающий `:80`, отдающий SPA и проксирующий `/api`, `/uploads`, `/health` на `api:8080`.

- [ ] **Step 1: Создать `deploy/nginx.conf`**

```nginx
# Веб-сервер production: HTML-оболочка SPA, прокси API, аплоадов и health.
# Перед nginx стоит edge Caddy, который завершает HTTPS и задаёт X-Forwarded-*.

map $http_x_forwarded_proto $mw_forwarded_proto {
    default $http_x_forwarded_proto;
    ""      $scheme;
}
map $http_x_forwarded_for $mw_forwarded_for {
    default $http_x_forwarded_for;
    ""      $remote_addr;
}
map $http_x_forwarded_host $mw_forwarded_host {
    default $http_x_forwarded_host;
    ""      $host;
}

server {
    listen 80;
    server_name _;

    root /usr/share/nginx/html;
    index index.html;

    gzip on;
    gzip_types text/plain text/css application/javascript application/json image/svg+xml;

    # API. Лимит тела покрывает загрузку картинок.
    location /api/ {
        client_max_body_size 32m;
        proxy_pass http://api:8080;
        proxy_set_header Host $mw_forwarded_host;
        proxy_set_header X-Real-IP $mw_forwarded_for;
        proxy_set_header X-Forwarded-For $mw_forwarded_for;
        proxy_set_header X-Forwarded-Proto $mw_forwarded_proto;
        proxy_set_header X-Forwarded-Host $mw_forwarded_host;
    }

    # Загруженные картинки отдаёт API.
    location /uploads/ {
        proxy_pass http://api:8080;
        proxy_set_header Host $mw_forwarded_host;
        proxy_set_header X-Forwarded-Proto $mw_forwarded_proto;
    }

    # Health-эндпоинт API (по нему проверяет деплой-скрипт).
    location = /health {
        proxy_pass http://api:8080/health;
        proxy_set_header Host $mw_forwarded_host;
    }

    # Оболочка SPA не кешируется.
    location = /index.html {
        add_header Cache-Control "no-cache" always;
    }

    # Хешированные ассеты кешируются надолго.
    location /assets/ {
        add_header Cache-Control "public, max-age=31536000, immutable" always;
    }

    # Клиентская маршрутизация SPA.
    location / {
        try_files $uri $uri/ /index.html;
    }
}
```

- [ ] **Step 2: Создать `web/Dockerfile`**

```dockerfile
# Сборка SPA и отдача через nginx.
FROM node:22-alpine AS build
WORKDIR /app
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

FROM nginx:1.27-alpine AS runtime
COPY deploy/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 80
```

- [ ] **Step 3: Собрать образ и проверить раздачу SPA**

Run (PowerShell, из корня mywishes):
```powershell
docker build -f web/Dockerfile -t mywishes-web:local .
docker run --rm -d --name mw-web-test -p 8081:80 mywishes-web:local
Start-Sleep -Seconds 2
curl.exe -s -o NUL -w "%{http_code}" http://localhost:8081/
docker rm -f mw-web-test
```
Expected: сборка без ошибок, код `200`.

- [ ] **Step 4: Commit**

```bash
git add deploy/nginx.conf web/Dockerfile
git commit -m "feat(deploy): web image serving SPA via nginx"
```

---

### Task B5: Prod compose и шаблон секретов

**Files:**
- Create: `docker-compose.prod.yml`
- Create: `.env.example`

**Interfaces:**
- Consumes: образы из B4, `Database:MigrateOnStartup` и `DataProtection:KeysPath` из B2/B3.
- Produces: сервисы `api`, `web` (`8080:80`), `postgres`; тома `postgres-data`, `uploads-data`, `keys-data`.

- [ ] **Step 1: Создать `docker-compose.prod.yml`**

```yaml
# Production на одной VM: PostgreSQL, API и nginx (SPA + прокси API).
# TLS завершает внешний edge-прокси; наружу публикуется только web на LAN.
# Запуск:  docker compose -f docker-compose.prod.yml up -d --build
# Откат:   вернуть предыдущую ревизию кода и повторить; тома сохраняются.

services:
  postgres:
    image: postgres:17-alpine
    restart: unless-stopped
    environment:
      POSTGRES_DB: ${POSTGRES_DB:-mywishes}
      POSTGRES_USER: ${POSTGRES_USER:-mywishes}
      POSTGRES_PASSWORD: ${POSTGRES_PASSWORD:?задайте POSTGRES_PASSWORD в .env}
    volumes:
      - postgres-data:/var/lib/postgresql/data
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U ${POSTGRES_USER:-mywishes} -d ${POSTGRES_DB:-mywishes}"]
      interval: 5s
      timeout: 5s
      retries: 10
      start_period: 5s

  api:
    build:
      context: .
      dockerfile: src/MyWishes.Api/Dockerfile
    restart: unless-stopped
    environment:
      ASPNETCORE_ENVIRONMENT: Production
      Database__MigrateOnStartup: "true"
      ConnectionStrings__Default: "Host=postgres;Port=5432;Database=${POSTGRES_DB:-mywishes};Username=${POSTGRES_USER:-mywishes};Password=${POSTGRES_PASSWORD:?задайте POSTGRES_PASSWORD в .env}"
    volumes:
      - uploads-data:/app/storage/uploads
      - keys-data:/app/storage/keys
    depends_on:
      postgres:
        condition: service_healthy

  web:
    build:
      context: .
      dockerfile: web/Dockerfile
    restart: unless-stopped
    # Публикуется только в LAN: к этому порту ходит edge-прокси.
    ports:
      - "8080:80"
    depends_on:
      - api

volumes:
  postgres-data:
  uploads-data:
  keys-data:
```

- [ ] **Step 2: Создать `.env.example`**

```
POSTGRES_DB=mywishes
POSTGRES_USER=mywishes
# Замените на длинный случайный пароль: openssl rand -hex 24
POSTGRES_PASSWORD=change-me
```

- [ ] **Step 3: Проверить, что compose валиден**

Run (PowerShell, из корня):
```powershell
docker compose --env-file .env.example -f docker-compose.prod.yml config
```
Expected: выводится развёрнутая конфигурация без ошибок.

- [ ] **Step 4: Commit**

```bash
git add docker-compose.prod.yml .env.example
git commit -m "feat(deploy): production compose and env template"
```

---

### Task B6: Серверные скрипты деплоя

**Files:**
- Create: `deploy/_common.sh`
- Create: `deploy/backup.sh`
- Create: `deploy/restore.sh`
- Create: `deploy/release.sh`

**Interfaces:**
- Consumes: `docker-compose.prod.yml` (B5), `/srv/mywishes/.env`.
- Produces: `release.sh` — бэкап → `git pull` → пересборка → ожидание `/health` → откат.

- [ ] **Step 1: Создать `deploy/_common.sh`**

```bash
#!/usr/bin/env bash
# Общая преамбула скриптов деплоя. Подключается через source.
# Переменные: COMPOSE_FILE (по умолчанию <корень>/docker-compose.prod.yml),
#             COMPOSE_DIR (по умолчанию <корень>).
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
COMPOSE_FILE="${COMPOSE_FILE:-$ROOT_DIR/docker-compose.prod.yml}"
COMPOSE_DIR="${COMPOSE_DIR:-$ROOT_DIR}"

if [[ ! -f "$COMPOSE_FILE" ]]; then
    echo "Не найден compose-файл: $COMPOSE_FILE" >&2
    exit 1
fi
if [[ ! -f "$ROOT_DIR/.env" ]]; then
    echo "Не найден $ROOT_DIR/.env: параметры берутся из окружения compose." >&2
    exit 1
fi

compose() {
    docker compose -f "$COMPOSE_FILE" --project-directory "$COMPOSE_DIR" "$@"
}
```

- [ ] **Step 2: Создать `deploy/backup.sh`**

Логика: `set -euo pipefail`, `source _common.sh`; `BACKUP_DIR` (по умолчанию `<корень>/backups`), `BACKUP_KEEP_DAYS` (по умолчанию 14); дамп БД
`compose exec -T postgres sh -c 'pg_dump --clean --if-exists --no-owner -U "$POSTGRES_USER" -d "$POSTGRES_DB"' | gzip > db-<ts>.sql.gz`;
архив загрузок `compose exec -T api tar -czf - -C /app/storage/uploads . > uploads-<ts>.tgz`;
удаление копий старше N дней; печать путей. Заголовок-комментарий с параметрами, как в `_common.sh`.

- [ ] **Step 3: Создать `deploy/restore.sh`**

Логика: принимает `<db.sql.gz> [uploads.tgz]`; требует явного подтверждения (шаг `read`); останавливает `web api`, восстанавливает дамп
`gunzip -c <db> | compose exec -T postgres psql -U "$POSTGRES_USER" -d "$POSTGRES_DB"`, восстанавливает загрузки в `/app/storage/uploads`, поднимает сервисы. Заголовок-комментарий с предупреждением о перезаписи данных.

- [ ] **Step 4: Создать `deploy/release.sh`**

Логика (`set -euo pipefail`, `source _common.sh`):
```
HEALTH_TIMEOUT=${HEALTH_TIMEOUT:-180}
WEB_PORT=${WEB_PORT:-8080}
health_internal="http://127.0.0.1:${WEB_PORT}/health"
# PUBLIC_BASE — необязательный внешний адрес для проверки (из env), иначе проверку пропускаем
prev_rev=$(git -C "$ROOT_DIR" rev-parse --short HEAD)
# 1) backup.sh (если SKIP_BACKUP != 1)
# 2) git -C "$ROOT_DIR" pull --ff-only  (при ошибке — выход без reset)
# 3) compose up -d --build            (при ошибке → rollback)
# 4) ждать curl -fsS "$health_internal" до HEALTH_TIMEOUT (при ошибке → rollback)
# 5) если PUBLIC_BASE задан — curl -fsS "$PUBLIC_BASE/health" (иначе предупреждение)
# 6) docker image prune -f
# печать «Готово: <prev> → <new>»
rollback(): git checkout "$prev_rev" && compose up -d --build
```
Функции `wait_healthy` и `rollback` — как в doska2.0.

- [ ] **Step 5: Проверить синтаксис**

Run (Git Bash / WSL, из корня): `bash -n deploy/_common.sh deploy/backup.sh deploy/restore.sh deploy/release.sh`
Expected: без вывода, код 0.

- [ ] **Step 6: Commit**

```bash
git add deploy/_common.sh deploy/backup.sh deploy/restore.sh deploy/release.sh
git commit -m "feat(deploy): server backup/restore/release scripts"
```

---

### Task B7: Локальная точка входа `deploy.ps1`

**Files:**
- Create: `deploy/deploy.ps1`

**Interfaces:**
- Consumes: `MYWISHES_PROD_SSH`; серверный `deploy/release.sh` (B6).
- Produces: команду `ssh <vm> 'cd /srv/mywishes && bash deploy/release.sh'`.

- [ ] **Step 1: Создать `deploy/deploy.ps1`**

```powershell
# Запуск выпуска на prod-VM из локальной сессии.
# Требует переменную окружения MYWISHES_PROD_SSH (адрес вида deploy@<IP> или алиас ~/.ssh/config).
param(
    [switch]$WhatIf,
    [string]$Ssh = $env:MYWISHES_PROD_SSH,
    [string]$Branch = 'main'
)

if (-not $Ssh) {
    Write-Error 'Задайте MYWISHES_PROD_SSH (например, deploy@192.168.1.11).'
    exit 1
}

git fetch origin $Branch

$ahead = git log "origin/$Branch..HEAD" --oneline
if ($ahead) {
    Write-Warning "Есть незапушенные коммиты — VM их не получит:"
    Write-Output $ahead
}

$remote = 'cd /srv/mywishes && bash deploy/release.sh'

if ($WhatIf) {
    Write-Output "ssh $Ssh `"$remote`""
    exit 0
}

ssh $Ssh $remote
```

- [ ] **Step 2: Проверить dry-run**

Run (PowerShell, из корня, с заведомо заданным значением):
```powershell
$env:MYWISHES_PROD_SSH='deploy@192.168.1.11'
deploy/deploy.ps1 -WhatIf
```
Expected: печатает `ssh deploy@192.168.1.11 "cd /srv/mywishes && bash deploy/release.sh"`, код 0 (без реального подключения).

- [ ] **Step 3: Commit**

```bash
git add deploy/deploy.ps1
git commit -m "feat(deploy): local deploy entry point"
```

---

### Task B8: Документация, скилл и test конфига деплоя

**Files:**
- Create: `deploy/DEPLOY.md`
- Create: `.agents/skills/deploy/SKILL.md`
- Create: `web/src/test/repo.ts`
- Create: `web/src/deploy/deployment.test.ts`

**Interfaces:**
- Consumes: файлы из B4–B7.
- Produces: хелпер `read(relativePath)` и тест `deployment.test.ts`.

- [ ] **Step 1: Создать `web/src/test/repo.ts`**

```ts
import { readFileSync } from 'node:fs'
import { dirname, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'

/** Корень репозитория, вычисленный от расположения хелпера (web/src/test → корень). */
export const repoRoot = resolve(dirname(fileURLToPath(import.meta.url)), '../../..')

/** Читает текстовый файл репозитория по пути относительно корня. */
export function read(relativePath: string): string {
  return readFileSync(resolve(repoRoot, relativePath), 'utf8')
}
```

- [ ] **Step 2: Написать `web/src/deploy/deployment.test.ts`**

```ts
import { describe, expect, it } from 'vitest'
import { read } from '../test/repo'

describe('Конфигурация деплоя', () => {
  it('описывает api, web и postgres, без caddy и без публикации api', () => {
    const compose = read('docker-compose.prod.yml')
    const apiBlock = / {2}api:\r?\n([\s\S]*?)\r?\n {2}web:/.exec(compose)?.[1] ?? ''

    expect(compose).toContain('postgres:')
    expect(compose).toContain('api:')
    expect(compose).toContain('web:')
    expect(compose).not.toContain('caddy:')
    expect(compose).toContain('ConnectionStrings__Default')
    expect(compose).toContain('Database__MigrateOnStartup: "true"')
    expect(apiBlock).not.toMatch(/^ {4}ports:/m)
  })

  it('публикует web только на LAN-порт и монтирует keys-volume', () => {
    const compose = read('docker-compose.prod.yml')

    expect(compose).toContain('"8080:80"')
    expect(compose).toContain('keys-data:/app/storage/keys')
    expect(compose).toContain('uploads-data:/app/storage/uploads')
  })

  it('nginx проксирует api, аплоады и health и отдаёт SPA-роутинг', () => {
    const nginx = read('deploy/nginx.conf')

    expect(nginx).toContain('try_files $uri $uri/ /index.html')
    expect(nginx).toContain('proxy_pass http://api:8080')
    expect(nginx).toContain('location /api/')
    expect(nginx).toContain('location /uploads/')
    expect(nginx).toContain('location = /health')
  })

  it('edge терминирует HTTPS на порту 8443', () => {
    expect(read('deploy/edge/Caddyfile')).toContain('https_port 8443')
  })

  it('не хранит реальный пароль и описывает откат', () => {
    expect(read('.env.example')).toContain('POSTGRES_PASSWORD=change-me')
    expect(read('deploy/DEPLOY.md')).toContain('Откат')
    expect(read('deploy/release.sh')).toContain('git')
  })
})
```

- [ ] **Step 3: Создать `deploy/DEPLOY.md`**

Разделы: требования (edge из `deploy/edge/README.md`, VM Ubuntu 24.04, Docker, DNS, порты 80/8443 на edge); установка с нуля (создать VM, `git clone` в `/srv/mywishes`, `cp .env.example .env` + `chmod 600`, первый `up -d --build`); подключение к edge (site-блок mywishes + `systemctl reload caddy`); выпуск изменений (`deploy/deploy.ps1`); **Откат**; диагностика (логи compose/caddy, `curl http://127.0.0.1:8080/health`); бэкапы.

- [ ] **Step 4: Создать `.agents/skills/deploy/SKILL.md`**

Скилл по образцу doska2.0: параметр `MYWISHES_PROD_SSH`; предусловие «код в `origin/main`» (`git log origin/main..HEAD`); выпуск — `deploy/deploy.ps1`; проверка `curl -fsS https://<домен>:8443/health`; откат — `ssh ... 'git checkout <пред> && docker compose -f docker-compose.prod.yml up -d --build'`; предупреждения (не `down -v`, не коммитить `.env`).

- [ ] **Step 5: Прогнать фронтенд-тесты**

Run (PowerShell): `cd web; npm run test`
Expected: PASS, включая `src/deploy/deployment.test.ts`.

- [ ] **Step 6: Commit**

```bash
git add deploy/DEPLOY.md .agents/skills/deploy/SKILL.md web/src/test/repo.ts web/src/deploy/deployment.test.ts
git commit -m "docs(deploy): deploy guide, skill and config tests"
```

---

### Task B9: Развернуть VM mywishes (USER)

**Files:** нет.

- [ ] **Step 1 (USER): Создать VM**

Ubuntu Server 24.04 LTS, 2 vCPU, 2 ГБ RAM, 20 ГБ диск, статический LAN-IP (`<mywishes-ip>`), swap 2 ГБ.

- [ ] **Step 2 (USER): Установить Docker и клонировать проект**

```bash
sudo apt update && sudo apt install -y git curl ca-certificates
# Docker Engine + compose plugin по официальной инструкции (download.docker.com)
sudo usermod -aG docker deploy   # затем переподключиться по SSH
sudo mkdir -p /srv/mywishes && sudo chown deploy:deploy /srv/mywishes
git clone https://github.com/maksim-kuznetsov/mywishes.git /srv/mywishes
```

- [ ] **Step 3 (USER): Секреты**

```bash
cd /srv/mywishes && cp .env.example .env && chmod 600 .env
nano .env   # POSTGRES_PASSWORD=<openssl rand -hex 24>
```

---

### Task B10: Первый выпуск и подключение к edge

**Files:**
- Modify: `deploy/edge/Caddyfile`, `deploy/edge/edge.env.example`

**Interfaces:**
- Consumes: edge из Plan `2026-12-06-home-edge-ingress.md`; VM из B9.

- [ ] **Step 1: Добавить site-блок mywishes в `deploy/edge/Caddyfile`**

```caddy
{$MYWISHES_DOMAIN} {
	encode gzip
	reverse_proxy {$MYWISHES_UPSTREAM} {
		header_up X-Forwarded-For {remote_host}
		header_up X-Forwarded-Proto {scheme}
		header_up X-Forwarded-Host {hostport}
	}
	header {
		Strict-Transport-Security "max-age=31536000; includeSubDomains"
		X-Content-Type-Options "nosniff"
	}
}
```
Добавить в `deploy/edge/edge.env.example` строки `MYWISHES_DOMAIN=...` и `MYWISHES_UPSTREAM=<mywishes-ip>:8080` (снять комментарий). Commit.

- [ ] **Step 2: На edge обновить конфиг и перезагрузить (USER/agent по SSH)**

```bash
sudo cp /path/to/deploy/edge/Caddyfile /etc/caddy/Caddyfile
sudo nano /etc/caddy/edge.env      # заполнить MYWISHES_DOMAIN, MYWISHES_UPSTREAM
sudo systemctl restart caddy
```

- [ ] **Step 3: Первый выпуск на VM**

```bash
ssh deploy@<mywishes-ip> 'cd /srv/mywishes && docker compose -f docker-compose.prod.yml up -d --build'
```
Дождаться, пока сервисы поднимутся; затем на VM:
```bash
curl -fsS http://127.0.0.1:8080/health
```
Expected: `{"status":"ok"}`.

- [ ] **Step 4: Сквозная проверка через edge**

Run (снаружи/из LAN):
```bash
curl -I https://mywishes.<домен>:8443
curl -fsS https://mywishes.<домен>:8443/health
curl -I http://mywishes.<домен>
```
Expected: `200` + HSTS; `/health` → `ok`; HTTP редиректит на `https://mywishes.<домен>:8443`.

- [ ] **Step 5: Проверить ключевые сценарии в браузере (USER)**

Открыть сайт: зарегистрироваться, создать вишлист, добавить желание, открыть публичную ссылку `/w/{slug}`, перезагрузить страницу (deep-link не 404), войти заново. Кнопки «импорт по ссылке» и загрузка картинки — работают.

- [ ] **Step 6: Проверить ручной деплой из сессии**

Run (PowerShell, из корня):
```powershell
deploy/deploy.ps1
```
Expected: скрипт берёт ревизии «старая → новая», печатает `API здоров.` и `Готово`.

---

## Self-Review

- **Coverage:** §7.1→B1, §7.2→B2, §7.3→B3, §6.3/§9 (web)→B4, §9 (compose)→B5, §10→B6/B7, §9 (docs/скилл)→B8, §8.2→B9, §8.1/§8.4 (подключение mywishes к edge)→B10.
- **Step scan:** шаги с тестами — B1, B2, B3, B8; остальные — проверки командой. Полные тела даны там, где контент и есть решение (nginx.conf, Caddyfile, compose); скрипты заданы логикой.
- **Type consistency:** `Database:MigrateOnStartup` / `Database__MigrateOnStartup`, `DataProtection:KeysPath`, `keys-data:/app/storage/keys`, `web:8080`, `/health` — согласованы между B2/B3/B4/B5/B6/B10.
- **Review Focus:** deep-link (B4/B8/B10), `/health` через web (B4/B8/B10), миграции на пустой БД (B3), forwarded headers (B1/B10), редирект на :8443 (Plan A + B10).
