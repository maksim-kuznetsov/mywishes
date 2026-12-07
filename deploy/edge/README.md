# Edge (входной reverse-proxy)

Edge — общий входной reverse-proxy для домашних сервисов (doska2.0 и, позже,
mywishes). Он принимает внешние HTTPS-соединения, сам получает и обновляет
сертификаты Let's Encrypt и проксирует запросы на внутренние upstream'ы в LAN.

## Порты и схема

- Наружу публикуются порты **80** (HTTP: ACME HTTP-01 и редирект на HTTPS) и
  **8443** (HTTPS).
- На edge Caddy слушает стандартные внутренние **80** и **443**; внешний
  HTTPS-порт — `8443`. Поэтому роутер пробрасывает внешний 8443 на **edge:443**,
  а внешний 80 — на **edge:80**.
- Порт 80 отдаёт ACME HTTP-01 и редиректит всё остальное на
  `https://{host}:8443{uri}` (порт в редиректе задан в `Caddyfile` явно). Важно
  не задавать глобальный `https_port 8443`: тогда Caddy переключился бы на
  TLS-ALPN на нестандартном порту, который Let's Encrypt не проверяет, и
  сертификат не выпустился бы.
- doska переведена за edge: внешний домен указывает на edge, edge проксирует на
  web-контейнер doska по LAN-адресу (`DOSKA_UPSTREAM`).
- Поддомены (`doska.<домен>`, `wish.<домен>`) указывают A-записью на белый IP.

```
Интернет ──80/8443──> роутер ──> edge LXC (Caddy :80, :443)
                                     │
                                     ├─ DOSKA_DOMAIN    ──> DOSKA_UPSTREAM (web-контейнер)
                                     └─ MYWISHES_DOMAIN ──> MYWISHES_UPSTREAM
```

## Установка Caddy

Caddy ставится на edge-LXC из официального apt-репозитория:

```bash
sudo apt install -y debian-keyring debian-archive-keyring apt-transport-https curl
curl -1sLf 'https://dl.cloudsmith.io/public/caddy/stable/gpg.key' \
  | sudo gpg --dearmor -o /usr/share/keyrings/caddy-stable-archive-keyring.gpg
curl -1sLf 'https://dl.cloudsmith.io/public/caddy/stable/debian.deb.txt' \
  | sudo tee /etc/apt/sources.list.d/caddy-stable.list
sudo apt update
sudo apt install -y caddy
```

## Размещение конфигурации

- `deploy/edge/Caddyfile` копируется на edge в `/etc/caddy/Caddyfile`.
- `deploy/edge/edge.env.example` — образец env-файла. Реальный `edge.env`
  создаётся рядом (например, `/etc/caddy/edge.env`) и заполняется фактическими
  значениями (пароль/почта ACME, домены, LAN-upstream'ы). В git он не попадает.

Переменные окружения, которые использует `Caddyfile`:

| Переменная         | Назначение                                          |
| ------------------ | --------------------------------------------------- |
| `ACME_EMAIL`       | Адрес для уведомлений Let's Encrypt.                |
| `DOSKA_DOMAIN`     | Публичный домен doska.                              |
| `DOSKA_UPSTREAM`   | LAN-адрес web-контейнера doska (`host:port`).       |
| `MYWISHES_DOMAIN`  | Публичный домен mywishes.                           |
| `MYWISHES_UPSTREAM`| LAN-адрес web-контейнера mywishes (`host:port`).    |

`edge.env` передаётся сервису Caddy через `EnvironmentFile` (systemd unit) или
через контейнерную обвязку — так, чтобы переменные были видны процессу Caddy.

## Проверка конфигурации

Проверить `Caddyfile` без запуска можно локально в Docker (из корня репозитория):

```bash
docker run --rm \
  -e ACME_EMAIL=admin@example.com \
  -e DOSKA_DOMAIN=doska.example.com \
  -e DOSKA_UPSTREAM=192.168.1.10:8080 \
  -v "${PWD}/deploy/edge:/edge:ro" \
  caddy:2-alpine caddy validate --config /edge/Caddyfile
```

Ожидаемая последняя строка вывода — `Valid configuration`.

## Обновление конфигурации

После правки `Caddyfile` на edge перезагрузите Caddy без простоя:

```bash
sudo systemctl reload caddy
```
