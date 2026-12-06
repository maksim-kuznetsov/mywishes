---
name: deploy
description: Выпуск MyWishes на production-VM в Proxmox и откат. Использовать, когда пользователь просит задеплоить/выпустить изменения, обновить прод, откатить релиз или проверить, что прод здоров.
---

# Выпуск MyWishes на production

Прод — одна VM за общим edge-прокси. Код доставляется через GitHub: VM делает
`git pull` и пересобирает образы. Полное руководство — `deploy/DEPLOY.md`.

## Предусловия

- Задан адрес VM: переменная окружения `MYWISHES_PROD_SSH`
  (например, `deploy@192.168.1.11` или алиас из `~/.ssh/config`).
- **Код лежит в `origin/main`.** Проверить, что нет незапушенных коммитов:

  ```bash
  git log origin/main..HEAD
  ```

  Вывод непустой → сначала `git push origin main`; иначе VM этих коммитов не
  получит (скрипт предупредит, но не заблокирует).

## Выпуск

```powershell
$env:MYWISHES_PROD_SSH = 'deploy@<mywishes-ip>'   # если ещё не задан
deploy/deploy.ps1
```

Скрипт по SSH запускает на VM `bash deploy/release.sh`: бэкап → `git pull --ff-only`
→ `docker compose -f docker-compose.prod.yml up -d --build` (+ `restart web`) →
ожидание `/health` (до 180 с). При ошибке сборки или health-проверки откат
происходит автоматически.

Черновой прогон без подключения: `deploy/deploy.ps1 -WhatIf`.

## Проверка

```bash
curl -fsS https://<домен>:8443/health          # {"status":"ok"}
curl -I  https://<домен>:8443                  # 200 + HSTS
curl -I  http://<домен>                        # редирект на https://<домен>:8443
```

Локально на VM health через web: `curl -fsS http://127.0.0.1:8080/health`.

## Откат

Автоматический — `release.sh` сам возвращает предыдущую ревизию при неудаче.

Вручную, по SSH на VM:

```bash
ssh $MYWISHES_PROD_SSH 'cd /srv/mywishes && git log --oneline -5'
ssh $MYWISHES_PROD_SSH 'cd /srv/mywishes && git checkout <пред> && docker compose -f docker-compose.prod.yml up -d --build'
ssh $MYWISHES_PROD_SSH 'cd /srv/mywishes && docker compose -f docker-compose.prod.yml restart web'
```

После проверки вернуться на ветку: `git checkout main`.

## Предупреждения

- **Не выполнять `docker compose down -v`.** Флаг `-v` удаляет тома
  `postgres-data`, `uploads-data`, `keys-data` — это безвозвратная потеря данных
  и разлогин всех пользователей. Для остановки достаточно `down` без `-v`.
- **Не коммитить `.env`.** Реальные секреты (`POSTGRES_PASSWORD`) живут только в
  `/srv/mywishes/.env` с правами `chmod 600`;
  в репозитории — только `.env.example` с `change-me`.
- Деплой только из LAN; порт 22 наружу не открывать.
- Пересборка обязательна после `git checkout` в откате: меняются `web/Dockerfile`
  и `docker-compose.prod.yml`.
