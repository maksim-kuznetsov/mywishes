# Home edge ingress (Caddy) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Один Caddy-узел на LXC терминирует HTTPS для doska2.0 и (позже) mywishes по одному белому IP, выпуская сертификаты Let's Encrypt автоматически.

**Architecture:** Edge — отдельный LXC с Caddy. Наружу открыты порты 80 (ACME HTTP-01 + редирект) и 8443 (HTTPS, `https_port 8443`). Caddy разводит сайты по `Host` и проксирует на LAN-адреса контейнеров `web` каждого проекта. Проекты перестают публиковать 80/443 и не держат свой Caddy.

**Tech Stack:** Caddy 2 (apt), LXC/Debian, Proxmox, NAT на роутере, Let's Encrypt (HTTP-01).

**Spec:** `docs/superpowers/specs/2026-12-06-proxmox-deploy-design.md`

## Global Constraints

- Внешний HTTPS — только `:8443` (порт 443 занят другим сервисом). ACME — только HTTP-01 через `:80`.
- DNS-01 недоступен: у домена нет API у провайдера.
- SSH наружу не открываем (деплой только из LAN).
- Порт 22 наружу не открывать; 443 не трогать.
- Адреса и секреты — в файле env на edge (`/etc/caddy/edge.env`), не в репозитории.
- Конфиг edge версионируется в репозитории mywishes, каталог `deploy/edge/`.
- Файлы — LF, если не сказано иное.

## Review Focus

- **Правильный HTTPS-порт в редиректах:** `http://<host>` (порт 80) должен редиректить на `https://<host>:8443`, а не на `:443`. Проверяется в Task A4 (внешняя проверка) и ассертом на `https_port 8443` в Caddyfile (Task A1, vitest в Plan B).
- **Развод по Host:** `doska.<домен>` идёт на doska-`web`, не перепутан с другим сайтом. Проверяется в Task A4 (curl обоих сайтов, уникальный ассерт на каждый).
- **doska сохраняет прежний URL:** после переезда `https://doska.<домен>:8443` отвечает 200 с валидным сертификатом. Task A3/A4.
- **Renewal после переноса `:80`:** сертификат doska не ломается, когда порт 80 уходит на edge. Task A4.
- **Выпуск нового поддомена:** после A-записи и site-блока cert выпускается, а не залипает. Task A4 (в Plan B добавляется mywishes).

## File Structure

- Create: `deploy/edge/Caddyfile` — конфиг edge (роутинг по Host, TLS).
- Create: `deploy/edge/edge.env.example` — шаблон адресов/почты ACME.
- Create: `deploy/edge/README.md` — разовая установка edge и переноса doska.
- Modify (repo `doska2.0`): `docker-compose.prod.yml` — убрать `caddy`, `web` публиковать на LAN.

---

### Task A1: Конфиг edge (Caddyfile, env, README)

**Files:**
- Create: `deploy/edge/Caddyfile`
- Create: `deploy/edge/edge.env.example`
- Create: `deploy/edge/README.md`

**Interfaces:**
- Produces: `/etc/caddy/Caddyfile` на edge (копия `deploy/edge/Caddyfile`); env-переменные `ACME_EMAIL`, `DOSKA_DOMAIN`, `DOSKA_UPSTREAM`.

- [ ] **Step 1: Создать `deploy/edge/Caddyfile`**

Содержимое (site-блок mywishes добавится в Plan B):

```
{
	email {$ACME_EMAIL}
	https_port 8443
}

{$DOSKA_DOMAIN} {
	encode gzip
	reverse_proxy {$DOSKA_UPSTREAM} {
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

- [ ] **Step 2: Создать `deploy/edge/edge.env.example`**

```
# Адрес для уведомлений Let's Encrypt.
ACME_EMAIL=admin@example.com
# Публичный домен doska и его внутренний upstream (LAN-адрес web-контейнера).
DOSKA_DOMAIN=doska.example.com
DOSKA_UPSTREAM=192.168.1.10:8080
# mywishes добавится на этапе его деплоя:
# MYWISHES_DOMAIN=mywishes.example.com
# MYWISHES_UPSTREAM=192.168.1.11:8080
```

- [ ] **Step 3: Создать `deploy/edge/README.md`**

Описать: назначение edge; что наружу идут 80/8443, `https_port 8443`; установку Caddy из apt-репозитория; размещение `Caddyfile`/`edge.env`; что на роутере 80 и 8443 переводятся на edge; что doska переводится за edge (Task A3); что поддомены указывают A-записью на белый IP.

- [ ] **Step 4: Проверить валидность Caddyfile локально в Docker**

Run (PowerShell, из корня mywishes):
```powershell
docker run --rm -e ACME_EMAIL=admin@example.com -e DOSKA_DOMAIN=doska.example.com -e DOSKA_UPSTREAM=192.168.1.10:8080 -v "${PWD}/deploy/edge:/edge:ro" caddy:2-alpine caddy validate --config /edge/Caddyfile
```
Expected: `Valid configuration` (последняя строка), код возврата 0.

- [ ] **Step 5: Commit**

```bash
git add deploy/edge/Caddyfile deploy/edge/edge.env.example deploy/edge/README.md
git commit -m "feat(deploy): edge Caddy config and docs"
```

---

### Task A2: Развернуть edge LXC (USER)

**Files:** нет (инфраструктура).

- [ ] **Step 1 (USER): Создать LXC в Proxmox**

Debian 12, 1 vCPU, 512 МБ RAM, статический LAN-IP (`<edge-ip>`), в той же сети, что и doska/mywishes.

- [ ] **Step 2 (USER): Установить Caddy и разместить конфиг**

На edge:
```bash
sudo apt update && sudo apt install -y debian-keyring debian-archive-keyring apt-transport-https curl
curl -1sLf 'https://dl.cloudsmith.io/public/caddy/stable/gpg.key' | sudo gpg --dearmor -o /usr/share/keyrings/caddy-stable-archive-keyring.gpg
curl -1sLf 'https://dl.cloudsmith.io/public/caddy/stable/debian.deb.txt' | sudo tee /etc/apt/sources.list.d/caddy-stable.list
sudo apt update && sudo apt install -y caddy
sudo cp /path/to/deploy/edge/Caddyfile /etc/caddy/Caddyfile
sudo cp /path/to/deploy/edge/edge.env.example /etc/caddy/edge.env
sudo nano /etc/caddy/edge.env          # реальные ACME_EMAIL, DOSKA_DOMAIN, DOSKA_UPSTREAM
```
Подключить env к сервису Caddy (например, через drop-in `/etc/systemd/system/caddy.service.d/override.conf` с `EnvironmentFile=/etc/caddy/edge.env`).

- [ ] **Step 3: Проверить, что Caddy принял конфиг**

Run (на edge): `sudo caddy validate --config /etc/caddy/Caddyfile` → `Valid configuration`; `systemctl status caddy` → активен.

---

### Task A3: Перевести doska2.0 за edge

**Files:**
- Modify (repo `doska2.0`): `docker-compose.prod.yml`

**Interfaces:**
- Consumes: edge из Task A2.
- Produces: doska-`web`, слушающий `http://<doska-ip>:8080` по LAN.

- [ ] **Step 1: В `doska2.0/docker-compose.prod.yml` удалить сервис `caddy`**

Убрать весь блок `caddy:` и тома `caddy-data`, `caddy-config` (сертификаты теперь у edge).

- [ ] **Step 2: Опубликовать `web` на LAN вместо `expose`**

В блоке сервиса `web` заменить
```
    expose:
      - "80"
```
на
```
    ports:
      - "8080:80"
```

- [ ] **Step 3: Выкатить на сервере doska**

```bash
cd /srv/doska && git pull --ff-only && docker compose -f docker-compose.prod.yml up -d --build
```
(или через существующий `bash deploy/release.sh`, если он не завязан на порт).

- [ ] **Step 4: Проверить, что web доступен изнутри, а Caddy doska больше нет**

Run (с edge или из LAN): `curl -fsS http://<doska-ip>:8080/api/health` → 200.
Run (на doska-хосте): `docker compose -f docker-compose.prod.yml ps` → нет сервиса `caddy`.

- [ ] **Step 5: Commit (в репозитории doska2.0)**

```bash
git add docker-compose.prod.yml
git commit -m "feat(deploy): move HTTPS to shared edge proxy"
```

---

### Task A4: Переключить роутер/DNS на edge и проверить

**Files:** нет.

- [ ] **Step 1 (USER): Проброс и DNS**

На роутере: **80 → `<edge-ip>:80`** и **8443 → `<edge-ip>:8443`** (перевести с doska-хоста).
DNS: A-запись `doska.<домен>` → белый IP (и, позже, `mywishes.<домен>`).

- [ ] **Step 2: Проверить HTTPS doska через edge**

Run (снаружи или из LAN):
```bash
curl -I https://doska.<домен>:8443
curl -I http://doska.<домен>
```
Expected: первая — `200` и заголовок `Strict-Transport-Security`; вторая — редирект `308/301` на `https://doska.<домен>:8443`.

- [ ] **Step 3: Проверить выпуск сертификата**

Run (на edge): `sudo journalctl -u caddy -n 50` → видно получение сертификата для `doska.<домен>` без ошибок.

---

## Self-Review

- **Coverage:** §6.2 (edge), §8.1, §8.3, §8.4 спеки покрыты A1–A4.
- **Зависимости:** A2 — предпосылка A3/A4; A3 — предпосылка переключения в A4 (doska должна уже отдаваться внутри).
- **Имена:** env-переменные `ACME_EMAIL`/`DOSKA_DOMAIN`/`DOSKA_UPSTREAM` согласованы между A1 и A4.
