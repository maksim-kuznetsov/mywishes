#!/usr/bin/env bash
# Выпуск production на VM: бэкап → git pull → пересборка → ожидание /health → откат.
# Откат возвращает только код: миграции БД не откатываются, для отката данных
# используйте deploy/restore.sh с бэкапом, сделанным перед выпуском.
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
backup_db=""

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
    echo "ВНИМАНИЕ: откат возвращает только код. Миграции БД не откатываются." >&2
    if [[ -n "$backup_db" ]]; then
        echo "Бэкап БД, сделанный перед выпуском: $backup_db" >&2
        echo "Ручной откат БД (ПЕРЕЗАПИШЕТ данные): bash deploy/restore.sh $backup_db" >&2
    fi
    git -C "$ROOT_DIR" checkout "$prev_rev"
    # Пересборка откаченной ревизии. Ошибку не считаем фатальной: главное —
    # вернуть рабочее дерево на ветку, иначе останется detached HEAD.
    if ! compose up -d --build; then
        echo "Предупреждение: пересборка откаченной ревизии не удалась." >&2
    fi
    # Возвращаем рабочее дерево на ветку: иначе останется detached HEAD и следующий
    # git pull --ff-only упадёт. Образы уже собраны из $prev_rev и остаются такими
    # до следующего выпуска.
    if [[ -n "$branch" ]]; then
        git -C "$ROOT_DIR" checkout "$branch" >&2
        echo "Рабочее дерево возвращено на ветку $branch; образы — из $prev_rev." >&2
    fi
    echo "Откат завершён: $prev_rev" >&2
}

if [[ "${SKIP_BACKUP:-0}" != "1" ]]; then
    # backup.sh ходит в контейнеры и упадёт, если стек ещё не поднят. Без api
    # бэкапить нечего — предупреждаем и продолжаем выпуск, а не срываем его.
    if [[ -z "$(compose ps -q api)" ]]; then
        echo "Предупреждение: контейнер api не запущен — бэкап невозможен, пропускаю." >&2
    else
        echo "Бэкап перед выпуском"
        backup_output="$(bash "$ROOT_DIR/deploy/backup.sh")"
        echo "$backup_output"
        backup_db="$(grep -Eo '[^[:space:]]*db-[0-9]{8}-[0-9]{6}\.sql\.gz' <<<"$backup_output" | tail -n1 || true)"
        if [[ -n "$backup_db" ]]; then
            echo "Бэкап БД: $backup_db"
            echo "Ручной откат БД: bash deploy/restore.sh $backup_db"
        fi
    fi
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
