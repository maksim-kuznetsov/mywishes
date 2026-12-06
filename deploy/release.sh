#!/usr/bin/env bash
# Выпуск production на VM: бэкап → git pull → пересборка → ожидание /health → откат.
# Подключается к _common.sh; параметры compose берутся из <корень>/.env.
# Параметры: HEALTH_TIMEOUT (по умолчанию 180) — секунд ожидания готовности,
#            WEB_PORT (по умолчанию 8080) — LAN-порт web-контейнера,
#            PUBLIC_BASE (необязательно) — внешний адрес для проверки /health,
#            SKIP_BACKUP=1 — пропустить бэкап.
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/_common.sh"

HEALTH_TIMEOUT="${HEALTH_TIMEOUT:-180}"
WEB_PORT="${WEB_PORT:-8080}"
health_internal="http://127.0.0.1:${WEB_PORT}/health"

prev_rev="$(git -C "$ROOT_DIR" rev-parse --short HEAD)"

wait_healthy() {
    local url="$1"
    local deadline=$((SECONDS + HEALTH_TIMEOUT))
    echo "Ожидание готовности: $url (до ${HEALTH_TIMEOUT}с)"
    while (( SECONDS < deadline )); do
        if curl -fsS -o /dev/null "$url"; then
            echo "Сервис готов: $url"
            return 0
        fi
        sleep 3
    done
    echo "Таймаут ожидания готовности: $url" >&2
    return 1
}

rollback() {
    local branch
    branch="$(git -C "$ROOT_DIR" symbolic-ref --short -q HEAD || true)"
    echo "Откат к $prev_rev …" >&2
    git -C "$ROOT_DIR" checkout "$prev_rev"
    # nginx кеширует IP upstream api при старте: после пересборки api нужно
    # перезапустить web, иначе health-проверка увидит устаревший адрес (502).
    compose up -d --build
    compose restart web
    echo "Откат завершён: $prev_rev" >&2
    if [[ -n "$branch" ]]; then
        echo "Для возврата на ветку: git -C \"$ROOT_DIR\" checkout $branch" >&2
    fi
}

if [[ "${SKIP_BACKUP:-0}" != "1" ]]; then
    echo "Бэкап перед выпуском"
    bash "$ROOT_DIR/deploy/backup.sh"
else
    echo "SKIP_BACKUP=1 — бэкап пропущен"
fi

echo "Обновление кода (git pull --ff-only)"
if ! git -C "$ROOT_DIR" pull --ff-only; then
    echo "git pull не удался — выпуск остановлен без отката." >&2
    exit 1
fi

echo "Пересборка и запуск сервисов"
if ! compose up -d --build; then
    echo "compose up не удался — откат." >&2
    rollback
    exit 1
fi

echo "Перезапуск web (nginx должен заново разрешить адрес api)"
if ! compose restart web; then
    echo "restart web не удался — откат." >&2
    rollback
    exit 1
fi

if ! wait_healthy "$health_internal"; then
    echo "Сервис не стал здоровым — откат." >&2
    rollback
    exit 1
fi

if [[ -n "${PUBLIC_BASE:-}" ]]; then
    echo "Внешняя проверка: $PUBLIC_BASE/health"
    if ! curl -fsS --max-time 10 -o /dev/null "$PUBLIC_BASE/health"; then
        echo "Предупреждение: внешняя проверка $PUBLIC_BASE/health не удалась." >&2
    fi
else
    echo "PUBLIC_BASE не задан — внешняя проверка пропущена." >&2
fi

echo "Очистка неиспользуемых образов"
docker image prune -f

new_rev="$(git -C "$ROOT_DIR" rev-parse --short HEAD)"
echo "Готово: $prev_rev → $new_rev"
