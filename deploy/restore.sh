#!/usr/bin/env bash
# ВНИМАНИЕ: ВОССТАНОВЛЕНИЕ ПЕРЕЗАПИСЫВАЕТ ДАННЫЕ PRODUCTION.
# Восстанавливает БД (и, если передан, загруженные файлы) из бэкапа backup.sh.
# Подключается к _common.sh; параметры compose берутся из <корень>/.env.
# Использование: deploy/restore.sh <db.sql.gz> [uploads.tgz]
# Требует интерактивного подтверждения: введите 'yes'.
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/_common.sh"

if [[ $# -lt 1 || $# -gt 2 ]]; then
    echo "Использование: $0 <db.sql.gz> [uploads.tgz]" >&2
    exit 2
fi

db_file="$1"
uploads_file="${2:-}"

if [[ ! -f "$db_file" ]]; then
    echo "Не найден дамп БД: $db_file" >&2
    exit 2
fi
if [[ -n "$uploads_file" && ! -f "$uploads_file" ]]; then
    echo "Не найден архив загрузок: $uploads_file" >&2
    exit 2
fi

echo "ВНИМАНИЕ: будут перезаписаны данные production."
echo "  БД:       $db_file"
if [[ -n "$uploads_file" ]]; then
    echo "  Загрузки: $uploads_file"
else
    echo "  Загрузки: не восстанавливаются"
fi
read -r -p "Введите 'yes' для продолжения: " confirm
if [[ "$confirm" != "yes" ]]; then
    echo "Отменено." >&2
    exit 1
fi

# Сервисы поднимаем в любом случае: и после успешного восстановления, и если
# скрипт прервался на середине (set -e / Ctrl-C), иначе api остался бы лежать.
restore_services() {
    echo "Запуск сервисов" >&2
    compose up -d
}
trap restore_services EXIT

echo "Остановка web и api"
compose stop web api

echo "Восстановление БД из $db_file"
# Переменные POSTGRES_* читаем внутри контейнера: в хостовой оболочке они не заданы.
# -1 выполняет весь дамп в одной транзакции: обрыв не оставит БД полувосстановленной.
gunzip -c "$db_file" | compose exec -T postgres sh -c 'psql -1 -U "$POSTGRES_USER" -d "$POSTGRES_DB"'

if [[ -n "$uploads_file" ]]; then
    echo "Запуск api для восстановления загрузок"
    compose up -d api

    # Распаковка поверх каталога: файлы перезаписываются на месте, каталог никогда
    # не остаётся пустым; удалённые после бэкапа файлы могут остаться (не страшно).
    echo "Восстановление загрузок из $uploads_file"
    gunzip -c "$uploads_file" | compose exec -T api tar -xf - -C /app/storage/uploads
fi

echo "Готово. Проверьте: curl -fsS http://127.0.0.1:8080/health"
