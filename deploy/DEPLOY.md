# Деплой MyWishes (production)

Пошаговое руководство по развёртыванию и сопровождению prod-стенда mywishes:
одна VM в Proxmox за общим edge-прокси. Архитектура и обоснования — в
[`docs/superpowers/specs/2026-12-06-proxmox-deploy-design.md`](../docs/superpowers/specs/2026-12-06-proxmox-deploy-design.md).

Схема:

```
Интернет ──80/8443──> роутер ──> edge LXC (Caddy :80, :443)
                                     └─ mywishes.<домен> ──> <mywishes-ip>:8080 (web nginx)
                                                                     ├─ /api/    → api:8080
                                                                     ├─ /uploads/ → api:8080
                                                                     └─ /health  → api:8080
```

- Наружу публикуется только `web:8080` на LAN — к нему ходит edge-прокси.
- `api` и `postgres` наружу не публикуются.
- Внешний HTTPS — только на порту **8443**; порт 443 занят другими сервисами.

> **Границы доверия (LAN).** Стек считает доверенной всю локальную сеть. `web:8080`
> слушает `0.0.0.0` внутри VM и **не должен быть доступен за пределами LAN**: на роутере
> наружу (80/8443) проброшен только edge, а `web:8080` остаётся в локалке. API доверяет
> `X-Forwarded-*` от любого источника (порт API наружу не публикуется), поэтому edge
> **обязан перезаписывать** `X-Forwarded-For`/`X-Forwarded-Proto`/`X-Forwarded-Host`
> (см. его Caddyfile: шаблоны `{remote_host}`/`{scheme}`/`{hostport}` перезаписывают
> входные заголовки). Если LAN-сосед сможет достучаться до
> `web:8080` и подделать `X-Forwarded-Proto`/`X-Forwarded-For`, он обойдёт per-IP rate
> limit; не выставляйте `web:8080` за пределы LAN.

## Фаервол

На VM `web:8080` должен быть достижим **только с edge-хоста**. Ограничьте входящие
на этот порт правилом ufw:

```bash
sudo ufw allow from <edge-ip> to any port 8080 proto tcp
```

Порт `8080` **не** пробрасывается на роутере: наружу идут только `80`/`8443` к edge.

## Требования

- **Edge-узел** (общий входной reverse-proxy): LXC/Debian с Caddy, слушающий `:80`
  (ACME HTTP-01 и редирект на `:8443`) и `:443` (HTTPS); внешний HTTPS-порт — `8443`.
  Установка и настройка — в [`deploy/edge/README.md`](edge/README.md).
- **Хост mywishes**: 2 vCPU / 2 ГБ RAM / 16 ГБ диск, статический LAN-IP. В эталонном
  стенде — **Debian 13 LXC** с Docker (`features: nesting=1,keyctl=1`); VM с Ubuntu
  Server 24.04 тоже подходит.
- **Docker Engine + compose plugin** на VM (без `docker` наружу; порт 22 не
  пробрасывается во внешнюю сеть — SSH только из LAN).
- **DNS**: A-запись `mywishes.<домен>` указывает на белый (публичный) IP домашней
  сети. DNS-API у провайдера нет, поэтому сертификаты Let's Encrypt выпускаются
  только по HTTP-01 — порт 80 обязателен.
- **Роутер**: внешние порты **80 → edge:80** и **8443 → edge:443** проброшены.

## Установка с нуля

### 1. Создать VM

Ubuntu Server 24.04 LTS, 2 vCPU / 2 ГБ RAM / 20 ГБ диск, статический LAN-IP
(`<mywishes-ip>`), swap 2 ГБ. Пользователь `deploy`, вход по SSH-ключу из LAN.

### 2. Установить Docker и клонировать проект

```bash
sudo apt update && sudo apt install -y git curl ca-certificates
# Docker Engine + compose plugin — по официальной инструкции (download.docker.com)
sudo usermod -aG docker deploy      # затем переподключиться по SSH
sudo mkdir -p /srv/mywishes && sudo chown deploy:deploy /srv/mywishes
git clone https://github.com/maksim-kuznetsov/mywishes.git /srv/mywishes
```

### 3. Завести секреты

```bash
cd /srv/mywishes
cp .env.example .env
chmod 600 .env
nano .env      # POSTGRES_PASSWORD=<openssl rand -hex 24>
```

`.env` в git не коммитится. Реальный пароль заменяет `change-me` из шаблона.

### 4. Первый запуск

```bash
cd /srv/mywishes
docker compose -f docker-compose.prod.yml up -d --build
```

Схема БД накатывается автоматически (`Database__MigrateOnStartup: "true"`).
Проверить готовность:

```bash
curl -fsS http://127.0.0.1:8080/health    # ожидается {"status":"ok"}
```

## Подключение к edge

На edge добавить site-блок mywishes в Caddyfile (переменные `MYWISHES_DOMAIN`,
`MYWISHES_UPSTREAM=<mywishes-ip>:8080` задаются в `edge.env` рядом):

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

Обновить конфиг на edge и перезагрузить Caddy без простоя:

```bash
sudo cp /path/to/deploy/edge/Caddyfile /etc/caddy/Caddyfile
sudo nano /etc/caddy/edge.env       # заполнить MYWISHES_DOMAIN, MYWISHES_UPSTREAM
sudo systemctl reload caddy
```

Проверка снаружи (или из LAN):

```bash
curl -I https://mywishes.<домен>:8443
curl -fsS https://mywishes.<домен>:8443/health
curl -I http://mywishes.<домен>     # редирект на https://mywishes.<домен>:8443
```

## Выпуск изменений

Деплой идёт из GitHub: VM тянет код и пересобирает образы. Сначала **запушить** в
`main` — VM увидит только то, что лежит в `origin`.

```powershell
# из корня репозитория, с заданным MYWISHES_PROD_SSH
$env:MYWISHES_PROD_SSH = 'deploy@<mywishes-ip>'
deploy/deploy.ps1
```

Скрипт проверяет, нет ли незапушенных коммитов, затем по SSH выполняет на VM
`bash deploy/release.sh`, который последовательно:

1. делает бэкап (`backup.sh`);
2. `git pull --ff-only`;
3. `docker compose -f docker-compose.prod.yml up -d --build`;
4. ждёт `/health` до 180 с;
5. при ошибке откатывается на предыдущую ревизию.

Черновой прогон без подключения — `deploy/deploy.ps1 -WhatIf`.

## Откат

Автоматический: `deploy/release.sh` сам возвращает предыдущую ревизию
(`git checkout <пред> …` + пересборка) и затем **возвращает рабочее дерево на ветку**,
если сборка или health-проверка не удались.

> **Откат возвращает только код.** Миграции БД автоматически **не** откатываются:
> если новая ревизия уже накатила миграцию, схема останется изменённой. Для отката
> данных используйте бэкап, сделанный перед выпуском, — `release.sh` печатает его путь
> и готовую команду восстановления:
>
> ```bash
> cd /srv/mywishes
> bash deploy/restore.sh backups/db-<ts>.sql.gz [backups/uploads-<ts>.tgz]
> ```

Рабочее дерево на ветке после автоматического отката остаётся на `$branch`, а образы
собраны из откаченной ревизии `$prev_rev` — до следующего выпуска.

Вручную на VM:

```bash
cd /srv/mywishes
git log --oneline -5                 # найти предыдущую ревизию
git checkout <предыдущий-коммит>
docker compose -f docker-compose.prod.yml up -d --build
git checkout main                    # вернуться на ветку
```

Пересборка обязательна: `git checkout` меняет `web/Dockerfile` и
`docker-compose.prod.yml`, а образы собраны из старого кода. Тома
`postgres-data`, `uploads-data`, `keys-data` откат не затрагивает — данные и
ключи входа сохраняются. Схема БД при этом не откатывается (см. врезку выше).

## Диагностика

```bash
# на VM
cd /srv/mywishes
docker compose -f docker-compose.prod.yml ps
docker compose -f docker-compose.prod.yml logs -f api      # ошибки старта, миграций
docker compose -f docker-compose.prod.yml logs -f web      # nginx: 502/404
curl -fsS http://127.0.0.1:8080/health                     # health через web → api

# на edge
sudo caddy validate --config /etc/caddy/Caddyfile
sudo journalctl -u caddy -f                                # выпуск сертификата/ACME
```

Частые причины:

- **Сертификат не выпускается.** A-запись не обновилась, порт 80 не доходит до
  edge или лимит Let's Encrypt. DNS-API нет — HTTP-01 единственный путь.
- **Миграция падает и блокирует старт.** Смотреть `logs api`; временно
  `Database:MigrateOnStartup=false` и накатить миграции вручную.
- **502 через edge.** `web` не поднят или `api` недоступен; nginx разрешает адрес
  `api` на каждый запрос (`resolver`), поэтому перезапуск `web` не нужен.

## Бэкапы

`deploy/backup.sh` делает дамп PostgreSQL и архив загрузок в `BACKUP_DIR`
(по умолчанию `<корень>/backups`), хранит копии `BACKUP_KEEP_DAYS` (по умолчанию
14) дней. `release.sh` вызывает бэкап перед каждым выпуском; первый выпуск,
когда стек ещё не поднят, — с `SKIP_BACKUP=1`.

```bash
bash deploy/backup.sh                                  # бэкап сейчас
BACKUP_DIR=/srv/backups bash deploy/backup.sh          # в свой каталог

# восстановление (ПЕРЕЗАПИСЫВАЕТ данные production, требует ввода 'yes')
bash deploy/restore.sh backups/db-<ts>.sql.gz [backups/uploads-<ts>.tgz]
```

Регулярные бэкапы вне деплоя стоит запланировать в cron/таймере и уносить копии
за пределы VM.
